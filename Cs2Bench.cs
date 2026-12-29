// Teste de FPS automático no CS2: abre o jogo pela Steam com o console de rede (-netconport), entra no Mirage com bots,
// prende a câmera num ponto fixo e grava 3 trechos de 25 s com o REI_FrameCap. Sem F10 e sem clique.
// É o mesmo método usado nos testes A/B do Otimizador (cena fixa, ruído de ~1,6% no FPS médio).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Cs2Bench
    {
        const int PORTA = 2121;
        const string POS = "setpos -1776 -1800 -202", ANG = "setang 0 90 0";

        // trajeto do voo no Mirage: x, y, z, olhar para cima/baixo, direção e segundos em cada trecho
        public static double[][] Rota = {
            new[] { 1100, -400, -40, 5, 200, 4.0 }, new[] { 350, -1500, -20, 5, 215, 4.0 }, new[] { -300, -2000, -20, 5, 170, 4.0 },
            new[] { 350, -650, -40, 3, 180, 5.0 }, new[] { -2100, -500, -40, 3, 85, 4.0 }, new[] { -1000, 650, 60, 5, 185, 4.0 } };

        public static bool EhCs2(string exe) { return string.Equals(Path.GetFileName(exe ?? ""), "cs2.exe", StringComparison.OrdinalIgnoreCase); }

        // caminho do cs2.exe a partir das bibliotecas da Steam (null se não tiver o jogo)
        public static string Exe()
        {
            foreach (var cfg in Otim.CS2CfgDirs())
            {
                string e = Path.GetFullPath(Path.Combine(cfg, @"..\..\bin\win64\cs2.exe"));
                if (File.Exists(e)) return e;
            }
            return null;
        }

        static string Steam()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) { var s = k == null ? null : k.GetValue("SteamExe") as string; return s != null && File.Exists(s.Replace('/', '\\')) ? s.Replace('/', '\\') : null; } }
            catch { return null; }
        }

        class Console2 : IDisposable
        {
            TcpClient c; NetworkStream s; readonly StringBuilder buf = new StringBuilder(); Thread t; volatile bool vivo = true;
            public bool Conectar(int seg)
            {
                var fim = DateTime.Now.AddSeconds(seg);
                while (DateTime.Now < fim && !Testes.Cancelado)
                {
                    try { c = new TcpClient(); c.Connect("127.0.0.1", PORTA); s = c.GetStream(); t = new Thread(Ler) { IsBackground = true }; t.Start(); return true; }
                    catch { Thread.Sleep(1000); }
                }
                return false;
            }
            void Ler() { var b = new byte[65536]; try { while (vivo) { int n = s.Read(b, 0, b.Length); if (n <= 0) break; lock (buf) buf.Append(Encoding.UTF8.GetString(b, 0, n)); } } catch { } }
            public void Rapido(string cmd) { try { var d = Encoding.UTF8.GetBytes(cmd + "\n"); s.Write(d, 0, d.Length); s.Flush(); } catch { } }
            public void Enviar(string cmd) { try { var d = Encoding.UTF8.GetBytes(cmd + "\n"); s.Write(d, 0, d.Length); s.Flush(); } catch { } Thread.Sleep(250); }
            public string Texto() { lock (buf) return buf.ToString(); }
            public void Dispose() { vivo = false; try { c.Close(); } catch { } }
        }

        // fecha o jogo que o app abriu; se o console nunca respondeu, espera um pouco porque a Steam pode abrir o jogo atrasada
        static void Fechar(Console2 nc, bool conectou, DateTime inicio)
        {
            if (nc != null && conectou) nc.Enviar("quit");
            if (nc != null) nc.Dispose();
            for (int i = 0; i < (conectou ? (Testes.Cancelado ? 5 : 60) : 30); i++) // fechando, o CS2 grava as configs: matar no meio pode cortar o arquivo
            {
                Thread.Sleep(1000);
                if (conectou && Process.GetProcessesByName("cs2").Length == 0) return;
            }
            foreach (var p in Process.GetProcessesByName("cs2"))
                try { if (conectou || p.StartTime >= inicio) p.Kill(); } catch { }
        }

        // valor atual de uma variável do console ("fps_max" responde algo como  fps_max = 400)
        static string Valor(Console2 nc, string nome)
        {
            for (int v = 0; v < 8 && !Testes.Cancelado; v++) // PC fraco: logo depois do mapa o console demora a responder
            {
                int ini = nc.Texto().Length; nc.Enviar(nome); Thread.Sleep(700 + 300 * v);
                string t = nc.Texto(); t = t.Length > ini ? t.Substring(ini) : "";
                var m = System.Text.RegularExpressions.Regex.Match(t, System.Text.RegularExpressions.Regex.Escape(nome) + @"\s*=\s*(-?[\d.]+)");
                if (m.Success) return m.Groups[1].Value;
            }
            return null;
        }

        // limite de FPS e V-Sync forçados no driver NVIDIA (ex.: item G-SYNC) prendem o FPS do teste: saem durante a medição e voltam no fim
        static readonly string[] DRS_LIMITE = { "0x10835002", "0x00A879CF" };
        static Dictionary<string, string> TirarLimitesNvidia()
        {
            var antes = new Dictionary<string, string>();
            if (!Core.TemTool("REI_NvDrs.exe") || (Otim.An != null && !Otim.An.Nvidia)) return antes; // sem análise (modo --cs2bench) pergunta direto ao driver
            string o = Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + string.Join(" ", DRS_LIMITE), 20000);
            foreach (var id in DRS_LIMITE)
            {
                var m = System.Text.RegularExpressions.Regex.Match(o, id + @"=(\S+)");
                if (!m.Success || m.Groups[1].Value.StartsWith("PADRAO") || m.Groups[1].Value == "0x0") continue;
                antes[id] = m.Groups[1].Value;
            }
            if (antes.Count == 0) return antes;
            if (!Core.GravarSeguro(ArqLimites, Core.Json.Serialize(antes))) return new Dictionary<string, string>(); // sem anotar, não mexe: PC desligado no meio perderia a escolha da pessoa
            Core.Log("teste do CS2: tirando por enquanto o limite de FPS/V-Sync do driver NVIDIA (" + string.Join(", ", antes.Select(x => x.Key + "=" + x.Value)) + ")");
            Core.Run(Core.Tool("REI_NvDrs.exe"), "reset " + string.Join(" ", antes.Keys), 20000);
            Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure 0x10835002=0x0", 20000); // sem limite, mas escrito: com as duas opções sumidas o ajustador acharia que o perfil foi apagado e poria o limite de volta no meio do teste
            return antes;
        }
        static string ArqLimites { get { return System.IO.Path.Combine(Core.Base, "cs2_limites.json"); } }
        // o mesmo na Radeon: Chill, limite de FPS, V-Sync e Enhanced Sync. Sem isto o ANTES sairia preso e o DEPOIS solto, um ganho que não existe
        static string ArqLimitesAmd { get { return System.IO.Path.Combine(Core.Base, "cs2_limites_amd.json"); } }
        // linhas da ferramenta: placa|nome|opção|valor. Devolve o que precisa sair, na ordem em que tem que voltar
        internal static List<string[]> LimitesRadeon(string saida)
        {
            var l = (saida ?? "").Split('\n').Select(x => x.Trim().Split('|')).Where(x => x.Length == 4).ToList(); var r = new List<string[]>(); int v;
            foreach (var k in new[] { "esync", "chill", "teto" }) foreach (var x in l.Where(x => x[2] == k && int.TryParse(x[3], out v) && v != 0)) r.Add(new[] { x[0], k, x[3] });
            foreach (var x in l.Where(x => x[2] == "vsync" && int.TryParse(x[3], out v) && (v >= 2 || r.Any(y => y[0] == x[0] && y[1] == "esync")))) r.Add(new[] { x[0], "vsync", x[3] }); // sem o Enhanced Sync, o driver religa o V-Sync guardado
            return r;
        }
        static List<string[]> TirarLimitesRadeon()
        {
            var nada = new List<string[]>(); if (Core.Simular || Otim.An == null || !Otim.An.Amd || !Core.TemTool("REI_Radeon.exe")) return nada;
            var antes = LimitesRadeon(Core.Run(Core.Tool("REI_Radeon.exe"), "ler", 20000)); if (Core.Codigo != 0 || antes.Count == 0) return nada;
            if (!Core.GravarSeguro(ArqLimitesAmd, Core.Json.Serialize(antes))) return nada;
            Core.Log("teste do CS2: tirando por enquanto o limite de FPS/V-Sync do driver da Radeon (" + string.Join(", ", antes.Select(x => x[1] + "=" + x[2])) + ")");
            foreach (var x in antes) Core.Run(Core.Tool("REI_Radeon.exe"), "por \"" + x[0] + "\" " + x[1] + " " + (x[1] == "vsync" ? "1" : "0"), 20000);
            return antes;
        }
        static void VoltarLimitesRadeon(List<string[]> antes)
        {
            if (antes == null || antes.Count == 0) return; int falhou = 0;
            foreach (var x in antes) { Core.Run(Core.Tool("REI_Radeon.exe"), "por \"" + x[0] + "\" " + x[1] + " " + x[2], 20000); if (Core.Codigo != 0) falhou++; }
            if (falhou > 0) { Core.Log("teste do CS2: o driver da Radeon não respondeu; o seu limite de FPS/V-Sync volta na próxima vez que o app abrir"); return; }
            try { System.IO.File.Delete(ArqLimitesAmd); } catch { } Core.Log("teste do CS2: limite do driver da Radeon de volta");
        }

        // fps_max e engine_no_focus_sleep ficam salvos na config do jogo. CS2 fechado no meio do teste: o valor da pessoa volta direto no arquivo
        static string ArqConsole { get { return System.IO.Path.Combine(Core.Base, "cs2_console.json"); } }
        internal static string PorNoArquivo(string texto, string nome, string valor) { return System.Text.RegularExpressions.Regex.Replace(texto, "(?m)(^\\s*\"" + nome + "\"\\s+\")0(\")", m => m.Groups[1].Value + valor + m.Groups[2].Value); }
        internal static int VoltarNosArquivos(IEnumerable<string> arquivos, Dictionary<string, string> v)
        {
            DateTime q; string s; int n = 0; if (!v.TryGetValue("quando", out s) || !DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out q)) return 0;
            foreach (var f in arquivos)
            {
                if (System.IO.File.GetLastWriteTime(f) < q) continue; // conta que não abriu o jogo durante o teste: o 0 dela é escolha dela
                byte[] b = System.IO.File.ReadAllBytes(f); string t = Encoding.UTF8.GetString(b), novo = t;
                foreach (var k in new[] { "fps_max", "engine_no_focus_sleep" }) if (v.TryGetValue(k, out s) && s != null && s != "0" && System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d+(\.\d+)?$")) novo = PorNoArquivo(novo, k, s);
                if (novo != t && Encoding.UTF8.GetBytes(t).SequenceEqual(b)) { Core.Trocar(f, Encoding.UTF8.GetBytes(novo)); n++; }
            }
            return n;
        }
        static void DevolverConsole()
        {
            if (Core.Simular || !System.IO.File.Exists(ArqConsole) || Process.GetProcessesByName("cs2").Length > 0) return;
            var v = Core.LerJson<Dictionary<string, string>>(ArqConsole); string steam = Steam(), u = steam == null ? null : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(steam), "userdata");
            if (v != null && u != null && System.IO.Directory.Exists(u) && VoltarNosArquivos(System.IO.Directory.GetDirectories(u).Select(x => System.IO.Path.Combine(x, @"730\local\cfg\cs2_machine_convars.vcfg")).Where(System.IO.File.Exists), v) > 0) Core.Log("teste do CS2: o jogo fechou antes da hora; o seu limite de FPS voltou na config dele");
            System.IO.File.Delete(ArqConsole);
        }
        // teste interrompido por queda de luz ou app fechado à força: o limite da pessoa volta na próxima abertura (ou no logon)
        public static void DevolverPendente()
        {
            try
            {
                if (Core.Simular) return; DevolverConsole();
                if (System.IO.File.Exists(ArqLimitesAmd) && Core.TemTool("REI_Radeon.exe")) { var la = Core.LerJson<List<string[]>>(ArqLimitesAmd); if (la == null || la.Count == 0) System.IO.File.Delete(ArqLimitesAmd); else VoltarLimitesRadeon(la); }
                if (!System.IO.File.Exists(ArqLimites)) return;
                if (!Core.TemTool("REI_NvDrs.exe")) return;
                var antes = Core.LerJson<Dictionary<string, string>>(ArqLimites);
                if (antes == null || antes.Count == 0) System.IO.File.Delete(ArqLimites); else VoltarLimitesNvidia(antes);
            }
            catch (Exception e) { Core.Log("aviso: limite de FPS da pessoa: " + e.Message); }
        }
        static void VoltarLimitesNvidia(Dictionary<string, string> antes)
        {
            if (antes == null || antes.Count == 0) return;
            string r = Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure " + string.Join(" ", antes.Select(x => x.Key + "=" + x.Value)), 20000);
            if (Core.Codigo != 0 || r.Trim().Length == 0) { Core.Log("teste do CS2: o driver da NVIDIA não respondeu; o seu limite de FPS/V-Sync volta na próxima vez que o app abrir"); return; }
            if (!antes.ContainsKey("0x10835002")) Core.Run(Core.Tool("REI_NvDrs.exe"), "reset 0x10835002", 20000);
            try { System.IO.File.Delete(ArqLimites); } catch { }
            Core.Log("teste do CS2: limite do driver NVIDIA de volta (" + r.Trim().Replace("\r\n", " ") + ")");
        }

        // Steam fechada: abre pelo Explorer, sem herdar o administrador do app (senão a Steam e o jogo ficam como administrador)
        static bool GarantirSteam(string steam)
        {
            if (Process.GetProcessesByName("steam").Length > 0) return true;
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + steam + "\"") { UseShellExecute = false });
            for (int i = 0; i < 90 && !Testes.Cancelado; i++) { Thread.Sleep(1000); if (Process.GetProcessesByName("steam").Length > 0) { Thread.Sleep(15000); return true; } }
            return false;
        }

        // clock (MHz) e temperatura (graus) da placa do jogo: mediana de 5 leituras. null = este driver não informa
        internal static double[] LerPlaca()
        {
            if (!Core.TemTool("REI_Queda.exe")) return null;
            var c = new List<double>(); var t = new List<double>();
            for (int i = 0; i < 5; i++)
            {
                double[] l = MaiorPlaca(Core.Run(Core.Tool("REI_Queda.exe"), "--placa", 10000)); if (l == null) return null;
                c.Add(l[0]); t.Add(l[1]); Thread.Sleep(700);
            }
            c.Sort(); t.Sort(); return new[] { c[2], t[2] };
        }
        // com duas placas, a do jogo é a que está com o clock mais alto
        internal static double[] MaiorPlaca(string saida)
        {
            double[] m = null;
            foreach (System.Text.RegularExpressions.Match x in System.Text.RegularExpressions.Regex.Matches(saida ?? "", @"clock=(-?\d+) .*?temp=(-?[\d.]+)"))
            {
                double c = double.Parse(x.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), t = double.Parse(x.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (c > 0 && t > 0 && (m == null || c > m[0])) m = new[] { c, t };
            }
            return m;
        }
        // a placa esquentou e baixou o clock durante o teste? Devolve a frase, ou null. Abaixo de 80 graus ou de 5% é o normal de qualquer placa
        public static string Calor(Dictionary<string, double> d)
        {
            double cf, cq, t; if (d == null || !d.TryGetValue("clock_frio", out cf) || !d.TryGetValue("clock_quente", out cq) || !d.TryGetValue("temp_quente", out t)) return null;
            return cf > 0 && t >= 80 && cq < cf * 0.95 ? "depois de 5 minutos de jogo a placa de vídeo chegou a " + t.ToString("F0") + " graus e baixou a velocidade de " + cf.ToString("F0") + " para " + cq.ToString("F0") + " MHz" : null;
        }
        public static bool ComCalor; // o teste DEPOIS deixa o jogo rodando até completar 5 minutos, para ver a placa já quente

        // uma abertura do CS2 na cena do teste. Dispose fecha o jogo e devolve o fps_max e o limite do driver da pessoa
        public sealed class Sessao : IDisposable
        {
            Console2 nc; bool conectou; DateTime inicio = DateTime.Now.AddSeconds(-2); Dictionary<string, string> limites; List<string[]> limitesAmd; string fpsAntes, sonoAntes; Action<string> etapa = s => { }, aviso = s => { };
            // false = não deu (o motivo vai para o registro) ou cancelou; mesmo assim chame Dispose
            public bool Abrir(string fase, string texto, Action<string> et, Action<string> av)
            {
                etapa = et; aviso = av; string steam = Steam(); Queda.Soltar(); try { DevolverConsole(); } catch (Exception e) { Core.Log("aviso: config do CS2: " + e.Message); }
                if (steam == null) { Core.Log("teste automático do CS2: Steam não encontrada; usando o modo F10"); return false; }
                if (Process.GetProcessesByName("cs2").Length > 0) { aviso("Feche o CS2 para o app abrir e medir do jeito certo (ele já está aberto)."); Thread.Sleep(6000); Core.Log("teste automático do CS2: o jogo já estava aberto"); return false; }
                aviso(texto);
                etapa("Abrindo o CS2 pela Steam (" + fase + ")…");
                if (Process.GetProcessesByName("steam").Length == 0) Trava.Pausar(); // ela pode pedir a senha
                if (!GarantirSteam(steam)) { Core.Log("teste automático do CS2: a Steam não abriu"); return false; }
                limites = TirarLimitesNvidia(); limitesAmd = TirarLimitesRadeon();
                inicio = DateTime.Now.AddSeconds(-2);
                Process.Start(new ProcessStartInfo(steam, "-applaunch 730 -insecure -novid -netconport " + PORTA + " +map de_mirage") { UseShellExecute = false });
                nc = new Console2();
                var pergunta = new System.Threading.Timer(x => { if (!conectou && Trava.Ligada) { Trava.Pausar(); aviso("O CS2 está demorando a abrir. Se a Steam mostrou uma pergunta, responda nela. O teste continua sozinho."); } }, null, 60000, -1);
                bool ligou; using (pergunta) ligou = nc.Conectar(180); if (ligou) { conectou = true; Trava.Retomar(); aviso(texto); }
                if (!ligou) { Core.Log("teste automático do CS2: o console do jogo não respondeu"); return false; }
                etapa("Carregando o mapa…");
                var fim = DateTime.Now.AddSeconds(240);
                while (!nc.Texto().Contains("CSGO_GAME_UI_STATE_INGAME"))
                {
                    if (Testes.Cancelado || DateTime.Now > fim) { Core.Log("teste automático do CS2: o mapa não carregou a tempo"); return false; }
                    Thread.Sleep(2000);
                }
                Thread.Sleep(5000);
                // fps_max e engine_no_focus_sleep ficam salvos na config do jogo: guarda o valor da pessoa e devolve no fim
                fpsAntes = Valor(nc, "fps_max"); sonoAntes = Valor(nc, "engine_no_focus_sleep"); Core.Log("CS2: fps_max da pessoa = " + (fpsAntes ?? "?") + ", engine_no_focus_sleep = " + (sonoAntes ?? "?") + " (voltam no fim)");
                if (fpsAntes == null || sonoAntes == null) { Core.Log("teste automático do CS2: o console não disse o limite de FPS da pessoa; sem isso não dá para devolver, então não mexi"); return false; }
                if (!Core.GravarSeguro(ArqConsole, Core.Json.Serialize(new Dictionary<string, string> { { "fps_max", fpsAntes }, { "engine_no_focus_sleep", sonoAntes }, { "quando", inicio.ToString("o") } }))) { Core.Log("teste automático do CS2: não deu para anotar o limite de FPS da pessoa, então não mexi"); return false; }
                foreach (var c in new[] { "fps_max 0", "engine_no_focus_sleep 0", "sv_cheats 1", "mp_warmup_end", "mp_ignore_round_win_conditions 1", "mp_roundtime 60", "mp_freezetime 0",
                                          "mp_autoteambalance 0", "mp_limitteams 0", "bot_quota_mode normal", "bot_quota 10", "bot_difficulty 2",
                                          "mp_respawn_on_death_ct 1", "mp_respawn_on_death_t 1", "mp_respawn_immunitytime 0", "jointeam 3 1" }) nc.Enviar(c);
                Thread.Sleep(3000);
                foreach (var c in new[] { "god", "bot_ignore_players 1", POS, ANG }) nc.Enviar(c);
                etapa("Aquecendo a cena (45 s)…");
                for (int i = 0; i < 45 && !Testes.Cancelado; i++) Thread.Sleep(1000);
                return !Testes.Cancelado;
            }
            // Bots parados no nascimento: a cena que melhor se repete. Medido em 22/12/2026 abrindo o jogo 4 vezes sem mudar nada no PC: com eles lutando, o FPS médio
            // variou 5,7% de uma abertura para outra; congelados onde estavam, 3,3%; congelados no nascimento, 1,4%. As quedas continuam medidas com eles lutando.
            // false = o jogo não obedeceu
            public bool Congelar()
            {
                nc.Enviar("bot_stop 1"); nc.Enviar("mp_restartgame 1"); for (int i = 0; i < 8 && !Testes.Cancelado; i++) Thread.Sleep(1000); nc.Enviar("god"); string v = Valor(nc, "bot_stop");
                bool ok = v == "1" || "true".Equals(v, StringComparison.OrdinalIgnoreCase); if (!ok) { Core.Log("teste do CS2: os bots não pararam (" + (v ?? "sem resposta") + "); medindo com eles andando"); nc.Enviar("bot_stop 0"); } return ok;
            }
            public void Descongelar() { nc.Enviar("bot_stop 0"); }
            // o voo de benchmark: a câmera atravessa o mapa em noclip, sempre pelo mesmo caminho e com os bots parados. null = não gravou
            public Dictionary<string, object> Voar(string nome)
            {
                double total = Rota.Sum(x => x[5]); int seg = (int)Math.Floor(total) - 2; string jf = Path.Combine(Core.Base, "cs2_" + nome + ".json"); try { if (File.Exists(jf)) File.Delete(jf); } catch { }
                nc.Enviar("noclip 1"); nc.Rapido(Ponto(Rota[0])); Thread.Sleep(2500); // o primeiro quadro já com o lugar carregado
                var grava = new Thread(() => { try { Testes.Gravador("REI_FrameCap.exe", "--process cs2.exe --duration " + seg + " --warmup 0 --wait 10 --json \"" + jf + "\"", (seg + 95) * 1000); } catch (Exception e) { Core.Log("voo do CS2: " + e.Message); } }) { IsBackground = true }; grava.Start();
                var w = Stopwatch.StartNew(); double fim = 0; nc.Rapido("+forward");
                foreach (var x in Rota) { if (Testes.Cancelado) break; nc.Rapido(Ponto(x)); fim += x[5]; while (w.Elapsed.TotalSeconds < fim && !Testes.Cancelado) Thread.Sleep(10); }
                nc.Rapido("-forward"); grava.Join((seg + 100) * 1000); nc.Enviar("noclip 0"); nc.Enviar(POS); nc.Enviar(ANG);
                if (!File.Exists(jf)) return null; try { return Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(jf)); } catch { return null; }
            }
            static string Ponto(double[] x) { var c = System.Globalization.CultureInfo.InvariantCulture; return string.Format(c, "setpos_exact {0} {1} {2};setang_exact {3} {4} 0", x[0], x[1], x[2], x[3], x[4]); }
            // um comando no console do jogo e o que ele respondeu
            public string Dizer(string cmd, int ms = 700) { int ini = nc.Texto().Length; nc.Enviar(cmd); Thread.Sleep(ms); string t = nc.Texto(); return t.Length > ini ? t.Substring(ini) : ""; }
            // um trecho com a câmera no ponto fixo. null = não gravou
            public Dictionary<string, object> Trecho(string nome, int seg)
            {
                nc.Enviar(POS); nc.Enviar(ANG); Thread.Sleep(2000);
                string jf = Path.Combine(Core.Base, "cs2_" + nome + ".json");
                try { if (File.Exists(jf)) File.Delete(jf); } catch { }
                Testes.Gravador("REI_FrameCap.exe", "--process cs2.exe --duration " + seg + " --warmup 0 --wait 10 --json \"" + jf + "\"", (seg + 95) * 1000);
                if (!File.Exists(jf)) return null;
                try { return Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(jf)); } catch { return null; }
            }
            public void Dispose()
            {
                etapa("Fechando o CS2…");
                if (conectou && fpsAntes != null) nc.Enviar("fps_max " + fpsAntes);
                if (conectou && sonoAntes != null) nc.Enviar("engine_no_focus_sleep " + sonoAntes);
                if (nc != null) Fechar(nc, conectou, inicio);
                VoltarLimitesNvidia(limites); VoltarLimitesRadeon(limitesAmd); try { DevolverConsole(); } catch (Exception e) { Core.Log("aviso: config do CS2: " + e.Message); }
                aviso("");
            }
        }

        // devolve as métricas no mesmo formato do teste manual (com "auto_cs2" = 1); null = não deu (aí o app cai no modo F10)
        // cena_cs2 = 3: o FPS médio é o do voo pelo mapa; 2 (até a 7.0, ou se o voo não gravar): o da câmera parada. Nos dois os bots ficam parados, e o FPS com eles lutando fica em fps_lutando.
        // Um teste de versão antiga só tem a cena da luta: aí os dois lados são comparados nela
        static int Cena(Dictionary<string, double> d) { double v; return d != null && d.TryGetValue("cena_cs2", out v) ? (int)v : 0; }
        internal static bool CenaParada(Dictionary<string, double> d) { return Cena(d) >= 2; }
        internal static void MesmaCena(ref Dictionary<string, double> a, ref Dictionary<string, double> d)
        {
            if (a == null || d == null || a.Count == 0 || d.Count == 0 || Cena(a) == Cena(d)) return;
            if (CenaParada(a)) a = Lutando(a); if (CenaParada(d)) d = Lutando(d);
        }
        static Dictionary<string, double> Lutando(Dictionary<string, double> x)
        {
            var c = new Dictionary<string, double>(x); double v; c.Remove("cena_cs2"); c.Remove("avg_fps"); c.Remove("avg_fps__r");
            if (x.TryGetValue("fps_lutando", out v)) c["avg_fps"] = v; if (x.TryGetValue("fps_lutando__r", out v)) c["avg_fps__r"] = v; return c;
        }
        public static Dictionary<string, double> Medir(string fase, Action<string> etapa, Action<string> aviso)
        {
            var s = new Sessao(); UsoGpu gpu = null;
            try
            {
                if (!s.Abrir(fase, "TESTE DO CS2 (" + fase + "): o app vai abrir o CS2 sozinho num mapa com bots e medir 3 trechos de 25 s com eles lutando e 3 de 12 s com eles parados. Se a Steam perguntar sobre as opções de inicialização, confirme. Depois não mexa no PC até ele fechar o jogo (uns " + (ComCalor ? 6 : 5) + " minutos).", etapa, aviso)) return null;
                var acc = new Dictionary<string, List<double>>(); var relogio = Stopwatch.StartNew(); double[] frio = null, quente = null;
                gpu = new UsoGpu(); bool gpuOk = gpu.Iniciar();
                for (int rod = 1; rod <= 3 && !Testes.Cancelado; rod++)
                {
                    etapa(string.Format("Medindo o CS2 ({0}, trecho {1}/3)…", fase, rod));
                    var d = s.Trecho(fase + "_" + rod, 25); if (d == null) { Core.Log("trecho " + rod + " sem quadros"); continue; }
                    foreach (var k in new[] { "avg_fps", "one_pct_low_fps", "point_one_pct_low_fps", "p99_frametime_ms", "max_frametime_ms" })
                    {
                        double v = Core.D(d, k); if (double.IsNaN(v)) continue;
                        if (!acc.ContainsKey(k)) acc[k] = new List<double>(); acc[k].Add(v);
                    }
                    Core.Log(string.Format("CS2 trecho {0}: {1:F1} FPS médio, 1% low {2:F1}", rod, Core.D(d, "avg_fps"), Core.D(d, "one_pct_low_fps")));
                    if (rod == 1 && ComCalor && !Testes.Cancelado) frio = LerPlaca();
                }
                double usoGpu = gpuOk ? gpu.Parar() : double.NaN;
                if (Testes.Cancelado || acc.Count == 0) return null; // cancelado no meio: resultado parcial não vale
                var res = new Dictionary<string, double>();
                foreach (var kv in acc) { res[kv.Key] = kv.Value.Average(); res[kv.Key + "__r"] = kv.Value.Max() - kv.Value.Min(); }
                if (res.ContainsKey("avg_fps") && s.Congelar())
                {
                    var fps = new List<double>(); int cena = 3;
                    for (int i = 0; i <= 3 && !Testes.Cancelado; i++) // o primeiro voo só carrega o mapa inteiro na memória e não conta
                    {
                        etapa(i == 0 ? string.Format("Voando pelo mapa ({0}, aquecendo)…", fase) : string.Format("Voando pelo mapa ({0}, volta {1}/3)…", fase, i)); var d = s.Voar(fase + "_voo_" + i);
                        double v = d == null ? double.NaN : Core.D(d, "avg_fps"); if (i > 0 && !double.IsNaN(v) && v > 0) fps.Add(v);
                    }
                    if (fps.Count < 3 && !Testes.Cancelado)
                    {
                        Core.Log("CS2: o voo não gravou; medindo com a câmera parada"); fps.Clear(); cena = 2;
                        for (int i = 1; i <= 3 && !Testes.Cancelado; i++) { etapa(string.Format("Medindo o CS2 ({0}, bots parados {1}/3)…", fase, i)); var d = s.Trecho(fase + "_parado_" + i, 12); double v = d == null ? double.NaN : Core.D(d, "avg_fps"); if (!double.IsNaN(v) && v > 0) fps.Add(v); }
                    }
                    if (fps.Count == 3) { res["fps_lutando"] = res["avg_fps"]; res["fps_lutando__r"] = res["avg_fps__r"]; res["avg_fps"] = fps.Average(); res["avg_fps__r"] = fps.Max() - fps.Min(); res["cena_cs2"] = cena; Core.Log("CS2 " + (cena == 3 ? "no voo pelo mapa: " : "com os bots parados: ") + string.Join(" / ", fps.Select(x => x.ToString("F1"))) + " FPS"); }
                }
                if (Testes.Cancelado) return null; s.Descongelar(); // a placa quente é lida com os bots lutando, como a fria
                if (!double.IsNaN(usoGpu)) { res["gpu_uso_pct"] = usoGpu; Core.Log(string.Format("CS2: placa de vídeo em {0:F0}% de uso durante a medição", usoGpu)); }
                res["auto_cs2"] = 1;
                if (frio != null)
                {
                    while (relogio.Elapsed.TotalSeconds < 255 && !Testes.Cancelado) { etapa("Deixando a placa de vídeo esquentar (" + (int)(255 - relogio.Elapsed.TotalSeconds) + " s)…"); Thread.Sleep(1000); }
                    if (!Testes.Cancelado) quente = LerPlaca();
                    if (quente != null) { res["clock_frio"] = frio[0]; res["temp_frio"] = frio[1]; res["clock_quente"] = quente[0]; res["temp_quente"] = quente[1]; Core.Log("CS2: placa de " + frio[1].ToString("F0") + " para " + quente[1].ToString("F0") + " graus, clock de " + frio[0].ToString("F0") + " para " + quente[0].ToString("F0") + " MHz em 5 minutos"); }
                    if (Testes.Cancelado) return null;
                }
                return res;
            }
            catch (Exception e) { Core.Log("teste automático do CS2 falhou: " + e.Message); return null; }
            finally { if (gpu != null) { gpu.Parar(); gpu.Dispose(); } s.Dispose(); }
        }
    }
}
