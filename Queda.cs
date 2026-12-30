// "Meu FPS cai do nada": lê a gravação de uma partida (tools\REI_Queda.exe, um sinal por segundo) e diz o que estava acontecendo em cada queda.
// A conta não sabe o que é um jogo: ela compara o segundo da queda com os 30 segundos de antes. Sem sinal claro, diz que não deu para saber.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace REIOtimizador
{
    public static class Queda
    {
        public class Seg
        {
            public int S, Fps; public bool Frente;
            public double Pior, UsoJogo = -1, UsoTotal = -1, Clock = -1, ClockMax = -1, Mem = -1, Temp = -1, Energia = -1, Cpu = -1, Perf = -1, CpuJogo = -1, LivreMB = -1, Paginas = -1, Disco = -1, DiscoMs = -1, Dpc = -1, QuemCpuPct, QuemDiscoMB;
            public string QuemCpu = "", QuemDisco = "";
        }
        public class Gravacao { public string Jogo = ""; public DateTime Inicio; public int Cpus = 1; public List<Seg> Segs = new List<Seg>(); }

        public enum Causa { Driver, PlacaQuente, PlacaEnergia, PlacaClock, ProcessadorClock, Memoria, Programa, Disco, Processador, Interrupcoes, PlacaCheia, NaoSei }
        public class Evento { public int De, Ate; public double Antes, Na, Temp = -1, Livre = -1; public Causa Por; public string Quem = ""; public int Dura { get { return Ate - De + 1; } } }
        public class Laudo { public string Jogo = ""; public int Minutos; public List<Evento> Eventos = new List<Evento>(); public string Texto = "", Desligar, Porque; public bool SemPlaca; }

        // ---------------------------------------------------------------- leitura
        public static Gravacao Ler(IEnumerable<string> linhas)
        {
            var g = new Gravacao(); var c = CultureInfo.InvariantCulture; string[] nomes = null;
            foreach (var l in linhas)
            {
                if (l.StartsWith("#"))
                {
                    foreach (var p in l.Substring(1).Split(';'))
                    {
                        int i = p.IndexOf('='); if (i < 0) continue; string k = p.Substring(0, i), v = p.Substring(i + 1); int n; DateTime d;
                        if (k == "jogo") g.Jogo = v; else if (k == "cpus" && int.TryParse(v, out n) && n > 0) g.Cpus = n; else if (k == "inicio" && DateTime.TryParseExact(v, "s", c, DateTimeStyles.None, out d)) g.Inicio = d;
                    }
                    continue;
                }
                var x = l.Split(','); if (nomes == null) { nomes = x; continue; }
                if (x.Length < nomes.Length) continue; // linha cortada: o PC desligou no meio
                if (x.Length > nomes.Length) continue; // nome de programa com vírgula: um segundo a menos não muda nada
                Func<string, double> d2 = k => { int i = Array.IndexOf(nomes, k); double v; return i >= 0 && double.TryParse(x[i], NumberStyles.Float, c, out v) ? v : -1; };
                Func<string, string> t = k => { int i = Array.IndexOf(nomes, k); return i < 0 ? "" : x[i]; };
                g.Segs.Add(new Seg { S = (int)d2("s"), Fps = (int)d2("fps"), Pior = d2("pior_ms"), Frente = d2("frente") == 1, UsoJogo = d2("gpu_jogo"), UsoTotal = d2("gpu_total"), Clock = d2("clock"), ClockMax = d2("clock_max"), Mem = d2("mem_clock"), Temp = d2("temp"), Energia = d2("energia"),
                    Cpu = d2("cpu"), Perf = d2("cpu_perf"), CpuJogo = d2("cpu_jogo"), LivreMB = d2("ram_livre_mb"), Paginas = d2("paginas_s"), Disco = d2("disco_ocupado"), DiscoMs = d2("disco_ms"), Dpc = d2("dpc"), QuemCpu = t("quem_cpu"), QuemCpuPct = d2("quem_cpu_pct"), QuemDisco = t("quem_disco"), QuemDiscoMB = d2("quem_disco_mb") });
            }
            return g;
        }

        // ---------------------------------------------------------------- achar as quedas
        const int ABRINDO = 45, ANTES = 30;
        static double Mediana(IEnumerable<double> v) { var l = v.Where(x => x >= 0).OrderBy(x => x).ToList(); return l.Count == 0 ? -1 : l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
        static double Media(IEnumerable<double> v) { var l = v.Where(x => x >= 0).ToList(); return l.Count == 0 ? -1 : l.Average(); }
        static double Maior(IEnumerable<double> v) { var l = v.Where(x => x >= 0).ToList(); return l.Count == 0 ? -1 : l.Max(); }
        static double Menor(IEnumerable<double> v) { var l = v.Where(x => x >= 0).ToList(); return l.Count == 0 ? -1 : l.Min(); }

        // Segundo em que os quadros não chegaram inteiros: 100 quadros de no máximo 5 ms cobrem meio segundo, então faltou metade. Com o PC no limite o Windows atrasa ou perde a entrega.
        // Sem quadro nenhum só é travada de verdade se o quadro seguinte mostrar o buraco, ou se o Windows registrou queda do driver de vídeo ali perto (o jogo pode nem voltar).
        // o gravador se prenderia ao jogo do próprio teste: pesaria só num dos lados, e o teste com bots viraria "partida sua". Espera ele fechar o arquivo e sair
        internal static void Parar() { System.Threading.EventWaitHandle h; try { if (System.Threading.EventWaitHandle.TryOpenExisting(@"Global\REI_Queda_Sair", out h)) using (h) h.Set(); } catch (Exception e) { Core.Log("gravação: " + e.Message); } }
        internal static bool Calada; // o app parou a gravação por conta própria
        internal static void Soltar()
        {
            if (Core.Simular) return; var l = System.Diagnostics.Process.GetProcessesByName("REI_Queda"); if (l.Length == 0) return;
            Core.Log("a gravação de quedas para enquanto o app mede o jogo; clique de novo em \"Meu FPS cai do nada\" depois"); Calada = true; Parar();
            foreach (var p in l) using (p) try { if (!p.WaitForExit(20000)) { p.Kill(); p.WaitForExit(3000); } } catch { }
        }
        internal static bool[] Incompletos(Gravacao g, List<DateTime> driver)
        {
            var s = g.Segs; var r = new bool[s.Count]; var caiu = (driver ?? new List<DateTime>()).Select(x => (x - g.Inicio).TotalSeconds).ToList();
            for (int i = 0; i < s.Count; i++)
            {
                if (!s[i].Frente) continue; if (s[i].Fps > 0) { r[i] = s[i].Pior > 0 && s[i].Fps * s[i].Pior < 700; continue; }
                int k = i + 1; while (k < s.Count && s[k].Fps == 0) k++; r[i] = (k >= s.Count || s[k].Pior < 900) && !caiu.Any(c => s[i].S >= c - 15 && s[i].S <= c + 15);
            }
            return r;
        }
        public static List<Evento> Achar(Gravacao g, List<DateTime> driver)
        {
            var r = new List<Evento>(); var s = g.Segs; if (s.Count == 0) return r;
            // Alt+Tab, e os 3 s de cada lado dele, não contam
            var vale = new bool[s.Count]; for (int i = 0; i < s.Count; i++) { vale[i] = s[i].S >= ABRINDO && (i == 0 || s[i].S - s[i - 1].S <= 10); for (int k = Math.Max(0, i - 3); k <= Math.Min(s.Count - 1, i + 3); k++) if (!s[k].Frente) vale[i] = false; }
            var falta = Incompletos(g, driver); var bons = new List<int>(); // os segundos normais mais novos: é com eles que cada um é comparado
            for (int i = 0; i < s.Count; i++)
            {
                if (!vale[i]) { if (!s[i].Frente) bons.Clear(); continue; } if (falta[i]) continue;
                double b = bons.Count >= 10 ? Mediana(bons.Skip(Math.Max(0, bons.Count - ANTES)).Select(k => (double)s[k].Fps)) : -1;
                bool caiu = b > 0 && s[i].Fps < b * 0.65 && b - s[i].Fps >= 15, travou = b > 0 && s[i].Pior >= 150 && s[i].Pior > 8 * 1000 / b;
                if (!caiu && !travou) { bons.Add(i); continue; }
                int f = i, bom = 0;
                for (int k = i + 1; k < s.Count && vale[k] && bom < 2; k++) { if (falta[k]) continue; if (s[k].Fps >= b * 0.85 && s[k].Pior < 150) bom++; else { bom = 0; f = k; } if (k - i > 180) { f = k; break; } }
                var de = bons.Skip(Math.Max(0, bons.Count - ANTES)).Select(k => s[k]).ToList(); var na = s.Skip(i).Take(f - i + 1).Where((x, k) => !falta[i + k]).ToList();
                var e = Explicar(g, de, na, driver); if (e != null && !(f - i > 180 && (e.Por == Causa.PlacaCheia || e.Por == Causa.Processador || e.Por == Causa.NaoSei))) r.Add(e); // 3 minutos sem voltar e sem culpado de fora: é a partida, que pesa mais que o menu
                if (f - i > 60) bons.Clear(); // outra cena (menu, mapa novo): recomeça a conta dali
                i = f;
            }
            return r;
        }

        // null = não é queda: a pessoa foi para o menu ou o mapa está carregando
        static Evento Explicar(Gravacao g, List<Seg> de, List<Seg> na, List<DateTime> driver)
        {
            var e = new Evento { De = na[0].S, Ate = na[na.Count - 1].S, Antes = Mediana(de.Select(x => (double)x.Fps)), Na = na.Average(x => x.Fps), Temp = Maior(na.Select(x => x.Temp)), Livre = Menor(na.Select(x => x.LivreMB)), Por = Causa.NaoSei };
            Func<Func<Seg, double>, double> A = f => Mediana(de.Select(f)), N = f => Media(na.Select(f));
            DateTime ini = g.Inicio.AddSeconds(e.De - 5), fim = g.Inicio.AddSeconds(e.Ate + 15);
            if (driver != null && driver.Any(d => d >= ini && d <= fim)) { e.Por = Causa.Driver; return e; }

            bool quente = N(x => x.Temp) >= 85; double usoA = A(x => x.UsoJogo), usoN = N(x => x.UsoJogo), clkA = A(x => x.Clock), clkN = N(x => x.Clock), perfA = A(x => x.Perf), perfN = N(x => x.Perf), cpuA = A(x => x.Cpu), cpuN = N(x => x.Cpu), jgA = A(x => x.CpuJogo), jgN = N(x => x.CpuJogo);
            double pagA = Math.Max(0, A(x => x.Paginas)), pagN = Maior(na.Select(x => x.Paginas)), discoN = N(x => x.Disco), discoA = Math.Max(0, A(x => x.Disco)), dpcA = Math.Max(0, A(x => x.Dpc)), dpcN = N(x => x.Dpc);
            // o programa que mais gastou processador e disco durante a queda. A comparação é com o gasto de quem era o primeiro antes: o mesmo programa pode só ter trocado de lugar na lista
            var qc = na.Where(x => x.QuemCpu != "").OrderByDescending(x => x.QuemCpuPct).FirstOrDefault(); var qd = na.Where(x => x.QuemDisco != "").OrderByDescending(x => x.QuemDiscoMB).FirstOrDefault();
            double qcA = qc == null ? 0 : Math.Max(0, Mediana(de.Select(x => x.QuemCpuPct))), qdA = qd == null ? 0 : Math.Max(0, Mediana(de.Select(x => x.QuemDiscoMB)));

            // memória no fim: o Windows busca no disco o que não coube
            if (e.Livre >= 0 && e.Livre < 700 && pagN >= Math.Max(200, pagA * 4)) { e.Por = Causa.Memoria; return e; }
            // a placa trabalhando e mesmo assim mais devagar. Placa folgada também baixa o clock, e isso é normal
            if (clkA > 0 && clkN > 0 && clkN < clkA * 0.88 && (usoN >= (quente ? 70 : Math.Max(70, usoA * 0.95)) || (usoN < 0 && quente && N(x => x.Temp) >= A(x => x.Temp) + 3))) // a 85 graus ou mais, o clock baixo tem dono mesmo com a placa um pouco folgada
            {
                e.Por = e.Temp >= 80 ? Causa.PlacaQuente : Maior(na.Select(x => x.Energia)) >= 97 ? Causa.PlacaEnergia : Causa.PlacaClock; return e;
            }
            // outro programa acordou: só atrapalha se tomou um núcleo quase inteiro e sobrava pouco processador
            if (qc != null && qc.QuemCpuPct >= 50 && qc.QuemCpuPct >= qcA + 35 && (cpuN >= 80 || g.Cpus <= 4)) { e.Por = Causa.Programa; e.Quem = qc.QuemCpu; return e; }
            if (perfA > 0 && perfN > 0 && perfN < perfA * 0.85 && cpuN >= 60 && cpuN >= cpuA * 0.9) { e.Por = Causa.ProcessadorClock; return e; } // com todos os núcleos ocupados o turbo baixa sozinho: só é calor se ninguém acordou
            if (dpcN >= 12 && dpcN >= dpcA * 3) { e.Por = Causa.Interrupcoes; return e; }
            bool discoSubiu = discoN >= 80 && discoA < 80 && discoN >= discoA + 15; // um segundo disco ocupado a partida toda (gravando, baixando) não derrubou nada agora
            if (discoSubiu && qd != null && qd.QuemDiscoMB >= 15 && qd.QuemDiscoMB >= qdA * 3) { e.Por = Causa.Programa; e.Quem = qd.QuemDisco; return e; }
            if (discoSubiu || pagN >= Math.Max(1500, pagA * 8)) { if (e.Na < 8 && e.Dura > 4) return null; e.Por = Causa.Disco; return e; } // parado e lendo o disco por vários segundos: é tela de carregamento
            // menu, tela de carregamento ou fim de partida: o jogo todo trabalha menos
            if (e.Dura >= 8 && (usoN < 0 || usoN * Math.Max(1, clkN) < usoA * Math.Max(1, clkA) * 0.6) && jgN < jgA * 0.75) return null; // 74% de uso com a placa a meia velocidade é pouco trabalho
            if (e.Na < 8 && e.Dura > 4) return null;
            if (cpuN >= 92 || (g.Cpus <= 4 && cpuN >= 88)) { e.Por = Causa.Processador; return e; }
            if (usoN >= 78 && usoN >= usoA * 0.95) { e.Por = Causa.PlacaCheia; return e; }
            return e;
        }

        // ---------------------------------------------------------------- o que dizer
        // programa que acorda sozinho: "feche ele" não serve, porque a pessoa não abriu. Nome em português e o que resolve de verdade
        static readonly string[] ANTICHEAT = { "o anti-cheat do jogo", "Não feche: sem ele o jogo não abre. Se repetir, verifique os arquivos do jogo na loja em que você comprou." }; // antes da lista, que usa ele
        static readonly Dictionary<string, string[]> DO_WINDOWS = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) {
            { "msmpeng.exe", new[] { "o antivírus do Windows", "Rode uma verificação rápida do antivírus fora do jogo: com ela em dia, ele acorda menos. Não desligue o antivírus." } },
            { "mpcmdrun.exe", new[] { "o antivírus do Windows", "Rode uma verificação rápida do antivírus fora do jogo: com ela em dia, ele acorda menos. Não desligue o antivírus." } },
            { "tiworker.exe", new[] { "o Windows Update", "Deixe o Windows terminar as atualizações e reinicie antes de jogar." } },
            { "trustedinstaller.exe", new[] { "o Windows Update", "Deixe o Windows terminar as atualizações e reinicie antes de jogar." } },
            { "searchindexer.exe", new[] { "a busca do Windows", "Deixe o PC ligado e parado por meia hora para ela terminar." } },
            { "searchprotocolhost.exe", new[] { "a busca do Windows", "Deixe o PC ligado e parado por meia hora para ela terminar." } },
            { "compattelrunner.exe", new[] { "a coleta de dados do Windows", "Ligue a opção de privacidade que desliga essa coleta." } },
            { "steam.exe", new[] { "a Steam", "Nas opções da Steam, em Downloads, deixe desligado baixar enquanto joga." } },
            { "steamwebhelper.exe", new[] { "a janela da Steam", "Feche a janela da Steam depois de abrir o jogo: ela continua funcionando." } },
            { "system", new[] { "o próprio Windows", "Se repetir, atualize os drivers de rede, som e vídeo." } },
            { "registry", new[] { "o próprio Windows", "Se repetir, atualize os drivers de rede, som e vídeo." } },
            { "svchost.exe", new[] { "um serviço do Windows", "Deixe o Windows terminar as atualizações e reinicie antes de jogar." } },
            { "beservice.exe", ANTICHEAT }, { "beservice_x64.exe", ANTICHEAT }, { "easyanticheat.exe", ANTICHEAT }, { "easyanticheat_eos.exe", ANTICHEAT }, { "vgc.exe", ANTICHEAT }, { "faceitservice.exe", ANTICHEAT }, { "gameguard.des", ANTICHEAT }, { "equ8.exe", ANTICHEAT },
            { "audiodg.exe", new[] { "o som do Windows", "Desligue os efeitos de som (equalizador, som 3D) do seu fone ou caixa nas configurações de som do Windows." } },
            { "memory compression", new[] { "a compressão de memória do Windows", "É sinal de memória quase cheia: feche o navegador e os launchers antes de jogar." } },
            { "memcompression", new[] { "a compressão de memória do Windows", "É sinal de memória quase cheia: feche o navegador e os launchers antes de jogar." } },
            { "wmiprvse.exe", new[] { "um serviço do Windows", "Algum programa está consultando o Windows sem parar: feche programas de monitoramento e de RGB antes de jogar." } },
            { "csrss.exe", new[] { "o próprio Windows", "Se repetir, atualize os drivers de rede, som e vídeo." } }, { "lsass.exe", new[] { "o próprio Windows", "Se repetir, atualize os drivers de rede, som e vídeo." } },
            { "services.exe", new[] { "o próprio Windows", "Se repetir, atualize os drivers de rede, som e vídeo." } }, { "explorer.exe", new[] { "a barra e as pastas do Windows", "Feche as janelas de pasta antes de jogar." } },
            { "dwm.exe", new[] { "a área de trabalho do Windows", "Jogue em tela cheia e feche vídeos abertos no outro monitor." } },
            { "msiafterburner.exe", new[] { "o MSI Afterburner", "Feche o MSI Afterburner antes de jogar e grave de novo." } },
            { "rtss.exe", new[] { "o RivaTuner (os números na tela)", "Feche o RivaTuner antes de jogar e grave de novo." } } };
        internal static bool DoWindows(string exe) { string[] w; return DO_WINDOWS.TryGetValue(exe ?? "", out w) && !System.Text.RegularExpressions.Regex.IsMatch(exe, "(?i)^(steam|msiafter|rtss)"); } // a pessoa não abriu: não adianta mandar fechar
        internal static string Nome(string exe) { string[] w; if ((exe ?? "").StartsWith("FiveM_ChromeBrowser", StringComparison.OrdinalIgnoreCase)) return "o navegador de dentro do FiveM"; return DO_WINDOWS.TryGetValue(exe ?? "", out w) ? w[0] : Partidas.Nome(exe ?? ""); }
        static string Frase(Evento e, bool oc)
        {
            string c = e.Livre >= 0 ? " (sobravam " + (int)e.Livre + " MB)" : "", t = e.Temp > 0 ? " (" + e.Temp.ToString("0") + " graus)" : "";
            switch (e.Por)
            {
                case Causa.Driver: return "o driver de vídeo caiu e voltou";
                case Causa.PlacaQuente: return "a placa de vídeo esquentou" + t + " e baixou a velocidade";
                case Causa.PlacaEnergia: return "a placa de vídeo bateu no limite de energia e baixou a velocidade";
                case Causa.PlacaClock: return "a placa de vídeo baixou a velocidade no meio do jogo" + t;
                case Causa.ProcessadorClock: return "o processador baixou a velocidade (quase sempre é calor)";
                case Causa.Memoria: return "a memória RAM acabou" + c + " e o PC foi buscar no disco";
                case Causa.Programa: return Nome(e.Quem) + " acordou no meio do jogo";
                case Causa.Disco: return "o jogo ficou esperando o disco";
                case Causa.Processador: return "o processador chegou ao limite (briga, fumaça, muita gente na tela)";
                case Causa.Interrupcoes: return "um driver do Windows segurou o processador";
                case Causa.PlacaCheia: return "a placa de vídeo chegou ao limite nessa cena";
                default: return "não deu para saber";
            }
        }
        static string OQueFazer(Causa c, string quem, bool oc)
        {
            switch (c)
            {
                case Causa.Driver: return oc ? "Se continuar sem o overclock, reinstale o driver de vídeo." : "Se você fez overclock na placa, desfaça. Se não fez, reinstale o driver de vídeo.";
                case Causa.PlacaQuente: return "Limpe a poeira da placa e do gabinete e confira se as ventoinhas giram.";
                case Causa.PlacaEnergia: case Causa.PlacaClock: return oc ? "Grave de novo com a placa na velocidade de fábrica para comparar." : "Se você fez overclock na placa, desfaça. Se não fez, confira os cabos de energia dela e a poeira.";
                case Causa.ProcessadorClock: return "Limpe o cooler do processador e troque a pasta térmica.";
                case Causa.Memoria: return "Feche o navegador e os launchers antes de jogar e baixe a qualidade das texturas.";
                case Causa.Programa: string[] w; if ((quem ?? "").StartsWith("FiveM_", StringComparison.OrdinalIgnoreCase)) return "É parte do FiveM, não feche: servidor com muita coisa na tela gasta mais. Feche o celular e os menus do servidor quando não estiver usando."; return DO_WINDOWS.TryGetValue(quem ?? "", out w) ? w[1] : "Feche " + Nome(quem) + " antes de jogar.";
                case Causa.Disco: return "Se for só nas primeiras partidas depois de atualizar o jogo ou o driver, passa sozinho.";
                case Causa.Processador: return "Baixe sombras e efeitos no jogo e feche o que estiver aberto junto.";
                case Causa.Interrupcoes: return "Atualize os drivers de rede, som e vídeo.";
                case Causa.PlacaCheia: return "Baixe a resolução ou a qualidade da imagem no jogo.";
                default: return "Grave mais uma partida: com mais quedas gravadas, fica mais fácil achar o motivo.";
            }
        }

        // o que o próprio app ligou e pode ser o culpado. null = não é coisa do app
        static string DoApp(Evento e, ICollection<string> ativos)
        {
            string q = (e.Quem ?? "").ToLowerInvariant();
            if ((e.Por == Causa.Driver || e.Por == Causa.PlacaQuente || e.Por == Causa.PlacaEnergia || e.Por == Causa.PlacaClock) && ativos.Contains("afterburneroc")) return "afterburneroc";
            if (e.Por == Causa.Programa && (q == "msiafterburner.exe" || q.StartsWith("rtss")) ) return ativos.Contains("afterburneroc") ? "afterburneroc" : ativos.Contains("afterburner") ? "afterburner" : null;
            if (e.Por == Causa.Programa && q == "rei_gametuner.exe" && ativos.Contains("medirjogo")) return "medirjogo";
            return null;
        }

        public static Laudo Analisar(Gravacao g, List<DateTime> driver, ICollection<string> ativos, string nomeDoJogo)
        {
            var l = new Laudo { Jogo = nomeDoJogo, Minutos = Math.Max(1, (int)Math.Round(g.Segs.Count(x => x.Frente) / 60.0)), Eventos = Achar(g, driver) };
            l.SemPlaca = g.Segs.Count > 0 && g.Segs.All(x => x.Clock < 0 && x.Temp < 0);
            string semLer = l.SemPlaca ? " O driver deste PC não informa velocidade nem temperatura da placa, então não dá para descartar calor na placa." : "";
            int semQuadro = Incompletos(g, driver).Count(x => x), visto = g.Segs.Count(x => x.Frente); if (visto > 0 && semQuadro * 10 > visto) semLer += " Em " + semQuadro + " dos " + visto + " segundos o Windows não entregou todos os quadros, e esse trecho ficou fora da conta.";
            if (l.Eventos.Count == 0) { l.Texto = "Gravei " + l.Minutos + " min de " + nomeDoJogo + " e o FPS não caiu do nada nenhuma vez. Grave de novo num dia em que ele cair." + semLer; return l; }
            var grupos = l.Eventos.GroupBy(e => e.Por + "|" + (e.Por == Causa.Programa ? (e.Quem ?? "").ToLowerInvariant() : "")).OrderByDescending(x => x.Key.StartsWith("NaoSei") ? 0 : x.Count()).ThenByDescending(x => x.Sum(e => e.Dura)).ToList();
            var pior = l.Eventos.OrderByDescending(e => (e.Antes - e.Na) * Math.Min(e.Dura, 30)).First(); bool oc = ativos.Contains("afterburneroc");
            string t = "Gravei " + l.Minutos + " min de " + nomeDoJogo + ". O FPS caiu do nada " + (l.Eventos.Count == 1 ? "1 vez" : l.Eventos.Count + " vezes") + ". " + (l.Eventos.Count == 1 ? "Foi" : "A pior foi") + " às " + g.Inicio.AddSeconds(pior.De).ToString("HH:mm") + ": de " + pior.Antes.ToString("0") + " para " + pior.Na.ToString("0") + " FPS por " + pior.Dura + " s" + (pior.Por == Causa.NaoSei ? ", e não deu para saber o motivo." : ", porque " + Frase(pior, oc) + ".");
            if (grupos.Count == 1 && l.Eventos.Count > 1) t += pior.Por == Causa.NaoSei ? "" : " Foi o mesmo motivo nas " + l.Eventos.Count + ".";
            else if (l.Eventos.Count > 1)
                t += " No total: " + string.Join("; ", grupos.Take(3).Select(x => x.Count() + "x " + Frase(x.OrderByDescending(e => e.Dura).First(), oc))) + ".";
            var principal = grupos[0].OrderByDescending(e => e.Dura).First();
            // só mexe no que o app ligou, e só quando ele explica pelo menos metade das quedas (ou derrubou o driver)
            foreach (var x in l.Eventos.Select(e => new { e, id = DoApp(e, ativos) }).Where(x => x.id != null).GroupBy(x => x.id).OrderByDescending(x => x.Count()))
                if (x.Any(y => y.e.Por == Causa.Driver) || (x.Count() * 2 >= l.Eventos.Count && (x.Count() >= 2 || x.Any(y => y.e.Dura >= 5)))) { l.Desligar = x.Key; l.Porque = Frase(x.First().e, oc); break; }
            l.Texto = t + " " + OQueFazer(principal.Por, principal.Quem, oc) + semLer;
            return l;
        }
    }
}
