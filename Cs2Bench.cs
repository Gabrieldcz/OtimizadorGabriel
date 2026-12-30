// Teste de FPS automático no CS2: abre o jogo pela Steam com o console de rede (-netconport) e roda o mapa de benchmark da oficina, em que a câmera
// voa sozinha pela Dust 2 com smoke, molotov, tiro e bomba. O resultado é o que o próprio jogo escreve no fim (FPS: Avg, P1). Sem F10 e sem clique.
// "Testar neste PC" compara opção por opção com o jogo aberto, e para isso usa uma cena curta: Mirage com bots e a câmera parada.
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

        // CS2 FPS BENCHMARK DUST2, da FPSHEAVEN: o mapa que o pessoal usa para comparar FPS no CS2. O voo dura 111 s e é sempre igual
        const string MAPA = "3240880604"; internal static int Voos = 2;
        // o que o mapa muda e o CS2 deixa salvo na config da pessoa: opção e o valor que o mapa põe
        static readonly string[][] DO_MAPA = { new[] { "cl_hud_telemetry_frametime_show", "0" } };
        static bool mapaVelho; // o roteiro não carregou: pede o mapa de novo à Steam, que traz a versão nova se tiver
        static string PastaMapa() { string e = Exe(); return e == null ? null : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(e), @"..\..\..\..\..\workshop\content\730\" + MAPA)); }
        static bool TemMapa() { try { string p = PastaMapa(); return p != null && Directory.Exists(p) && Directory.GetFiles(p, "*_dir.vpk").Length + Directory.GetFiles(p, MAPA + ".vpk").Length > 0; } catch { return false; } }
        // a Steam baixa sozinha (27 MB), sem inscrição e sem abrir janela. Sem o mapa no disco, o CS2 abre a Dust 2 normal, em partida, e não avisa nada
        static bool BaixarMapa(string steam, Action<string> etapa)
        {
            bool tinha = TemMapa(); if (tinha && !mapaVelho) return true; if (PastaMapa() == null) return false;
            for (int s = 0; s < (tinha ? 20 : 300) && !Testes.Cancelado; s++)
            {
                if (s % 40 == 0) Process.Start(new ProcessStartInfo(steam, "+workshop_download_item 730 " + MAPA) { UseShellExecute = false }); // Steam recém-aberta pode ignorar o primeiro pedido
                etapa("Baixando o mapa de benchmark (27 MB, só na primeira vez)…"); Thread.Sleep(1000); if (!tinha && TemMapa()) { Core.Log("CS2: mapa de benchmark baixado em " + (s + 1) + " s"); Thread.Sleep(2000); mapaVelho = false; return true; }
            }
            mapaVelho = false; if (!TemMapa()) Core.Log("teste automático do CS2: a Steam não baixou o mapa de benchmark (sem internet?)"); return TemMapa();
        }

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
        static string Valor(Console2 nc, string nome, int vezes = 8)
        {
            for (int v = 0; v < vezes && !Testes.Cancelado; v++) // PC fraco: logo depois do mapa o console demora a responder
            {
                int ini = nc.Texto().Length; nc.Enviar(nome); Thread.Sleep(700 + 300 * v);
                string t = nc.Texto(); t = t.Length > ini ? t.Substring(ini) : "";
                var m = System.Text.RegularExpressions.Regex.Match(t, System.Text.RegularExpressions.Regex.Escape(nome) + @"\s*=\s*(-?[\d.]+|true|false)");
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

        // fps_max, engine_no_focus_sleep e o que o mapa muda ficam salvos na config do jogo. CS2 fechado no meio do teste: o valor da pessoa volta direto no arquivo
        static string ArqConsole { get { return System.IO.Path.Combine(Core.Base, "cs2_console.json"); } }
        internal static string PorNoArquivo(string texto, string nome, string valor, string doTeste = "0") { return System.Text.RegularExpressions.Regex.Replace(texto, "(?m)(^\\s*\"" + nome + "\"\\s+\")" + doTeste + "(\")", m => m.Groups[1].Value + valor + m.Groups[2].Value); }
        internal static int VoltarNosArquivos(IEnumerable<string> arquivos, Dictionary<string, string> v)
        {
            DateTime q; string s; int n = 0; if (!v.TryGetValue("quando", out s) || !DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out q)) return 0;
            foreach (var f in arquivos)
            {
                if (System.IO.File.GetLastWriteTime(f) < q) continue; // conta que não abriu o jogo durante o teste: o 0 dela é escolha dela
                byte[] b = System.IO.File.ReadAllBytes(f); string t = Encoding.UTF8.GetString(b), novo = t;
                foreach (var k in new[] { "fps_max", "engine_no_focus_sleep" }) if (v.TryGetValue(k, out s) && s != null && s != "0" && System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d+(\.\d+)?$")) novo = PorNoArquivo(novo, k, s);
                foreach (var x in DO_MAPA) if (v.TryGetValue(x[0], out s) && s != null && s != x[1] && System.Text.RegularExpressions.Regex.IsMatch(s, @"^(\d+(\.\d+)?|true|false)$")) novo = PorNoArquivo(novo, x[0], s, x[1]);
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
            return cf > 0 && t >= 80 && cq < cf * 0.95 ? "depois de 5 minutos de jogo, a placa de vídeo chegou a " + t.ToString("F0") + " graus e baixou a velocidade de " + cf.ToString("F0") + " para " + cq.ToString("F0") + " MHz" : null;
        }
        internal static Action AoAbrir, AoFechar; // antes de o jogo abrir e depois que ele sai da tela: o app fica na frente, sem mostrar a área de trabalho
        public static bool ComCalor; // o teste DEPOIS deixa o jogo rodando até completar 5 minutos, para ver a placa já quente

        // uma abertura do CS2 na cena do teste. Dispose fecha o jogo e devolve o fps_max e o limite do driver da pessoa
        public sealed class Sessao : IDisposable
        {
            Console2 nc; bool conectou; DateTime inicio = DateTime.Now.AddSeconds(-2); Dictionary<string, string> limites; List<string[]> limitesAmd; string fpsAntes, sonoAntes; readonly Dictionary<string, string> doMapa = new Dictionary<string, string>(); Action<string> etapa = s => { }, aviso = s => { };
            // false = não deu (o motivo vai para o registro) ou cancelou; mesmo assim chame Dispose
            public bool Abrir(string fase, string texto, Action<string> et, Action<string> av, bool voo = false)
            {
                etapa = et; aviso = av; string steam = Steam(); Queda.Soltar(); try { DevolverConsole(); } catch (Exception e) { Core.Log("aviso: config do CS2: " + e.Message); }
                if (steam == null) { Core.Log("teste automático do CS2: Steam não encontrada; usando o modo F10"); return false; }
                if (Process.GetProcessesByName("cs2").Length > 0) { aviso("O CS2 já está aberto. Feche o jogo para o app abrir de novo e medir do jeito certo."); Thread.Sleep(6000); Core.Log("teste automático do CS2: o jogo já estava aberto"); return false; }
                aviso(texto);
                etapa("Abrindo o CS2 pela Steam (" + fase + ")…");
                if (Process.GetProcessesByName("steam").Length == 0) Trava.Pausar(); // ela pode pedir a senha
                if (!GarantirSteam(steam)) { Core.Log("teste automático do CS2: a Steam não abriu"); return false; }
                if (voo && !BaixarMapa(steam, etapa)) return false; Fundo.Recolher(); if (AoAbrir != null) AoAbrir(); etapa("Abrindo o CS2 pela Steam (" + fase + ")…");
                limites = TirarLimitesNvidia(); limitesAmd = TirarLimitesRadeon();
                inicio = DateTime.Now.AddSeconds(-2);
                Process.Start(new ProcessStartInfo(steam, "-applaunch 730 -insecure -novid -netconport " + PORTA + (voo ? "" : " +map de_mirage")) { UseShellExecute = false });
                nc = new Console2();
                var pergunta = new System.Threading.Timer(x => { if (!conectou && Trava.Ligada) { Trava.Pausar(); aviso("O CS2 está demorando a abrir. Se a Steam mostrou uma pergunta, responda nela. O teste continua sozinho."); } }, null, 60000, -1);
                bool ligou; using (pergunta) ligou = nc.Conectar(180); if (ligou) { conectou = true; Trava.Retomar(); aviso(texto); }
                if (!ligou) { Core.Log("teste automático do CS2: o console do jogo não respondeu"); return false; }
                etapa(voo ? "Esperando o CS2 carregar…" : "Carregando o mapa…");
                var fim = DateTime.Now.AddSeconds(240);
                while (!nc.Texto().Contains(voo ? "CSGO_GAME_UI_STATE_MAINMENU" : "CSGO_GAME_UI_STATE_INGAME"))
                {
                    if (Testes.Cancelado || DateTime.Now > fim) { Core.Log("teste automático do CS2: o " + (voo ? "menu" : "mapa") + " não carregou a tempo"); return false; }
                    Thread.Sleep(2000);
                }
                Thread.Sleep(5000);
                // fps_max e engine_no_focus_sleep ficam salvos na config do jogo: guarda o valor da pessoa e devolve no fim
                fpsAntes = Valor(nc, "fps_max"); sonoAntes = Valor(nc, "engine_no_focus_sleep"); Core.Log("CS2: fps_max da pessoa = " + (fpsAntes ?? "?") + ", engine_no_focus_sleep = " + (sonoAntes ?? "?") + " (voltam no fim)");
                if (fpsAntes == null || sonoAntes == null) { Core.Log("teste automático do CS2: o console não disse o limite de FPS da pessoa; sem isso não dá para devolver, então não mexi"); return false; }
                if (voo) foreach (var x in DO_MAPA) { string v = Valor(nc, x[0], 2); if (v != null) doMapa[x[0]] = v; }
                if (!Core.GravarSeguro(ArqConsole, Core.Json.Serialize(new Dictionary<string, string> { { "fps_max", fpsAntes }, { "engine_no_focus_sleep", sonoAntes }, { "quando", inicio.ToString("o") } }.Concat(doMapa).ToDictionary(x => x.Key, x => x.Value)))) { Core.Log("teste automático do CS2: não deu para anotar o limite de FPS da pessoa, então não mexi"); return false; }
                if (voo) { nc.Enviar("fps_max 0"); nc.Enviar("engine_no_focus_sleep 0"); NaFrente(); return !Testes.Cancelado; }
                foreach (var c in new[] { "fps_max 0", "engine_no_focus_sleep 0", "sv_cheats 1", "mp_warmup_end", "mp_ignore_round_win_conditions 1", "mp_roundtime 60", "mp_freezetime 0",
                                          "mp_autoteambalance 0", "mp_limitteams 0", "bot_quota_mode normal", "bot_quota 10", "bot_difficulty 2",
                                          "mp_respawn_on_death_ct 1", "mp_respawn_on_death_t 1", "mp_respawn_immunitytime 0", "jointeam 3 1" }) nc.Enviar(c);
                Thread.Sleep(3000);
                foreach (var c in new[] { "god", "bot_ignore_players 1", POS, ANG }) nc.Enviar(c);
                etapa("Aquecendo a cena (45 s)…"); NaFrente();
                for (int i = 0; i < 45 && !Testes.Cancelado; i++) Thread.Sleep(1000);
                return !Testes.Cancelado;
            }
            // Outra janela por cima (a da Steam, por exemplo) minimiza o jogo em tela cheia: medido em 29/12/2026, ele cai de 475 para 9 FPS
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool junta);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int n);
            [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
            struct Entrada { public uint tam, quando; } [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Entrada e);
            static uint UltimaEntrada() { var e = new Entrada { tam = 8 }; GetLastInputInfo(ref e); return e.quando; }
            uint idJogo; IntPtr jogo; int refeitos; bool provado; public bool Atrapalhado { get; private set; } // mexeram no PC mais vezes do que dava para repetir
            static string Dono(IntPtr h) { uint id; GetWindowThreadProcessId(h, out id); try { using (var p = Process.GetProcessById((int)id)) return p.ProcessName; } catch { return "nenhuma janela"; } }
            // na frente e minimizado ao mesmo tempo acontece, e ele roda a uns 9 FPS: só vale com a janela aberta
            bool Focado() { uint id; GetWindowThreadProcessId(GetForegroundWindow(), out id); return id != 0 && id == idJogo && !IsIconic(jogo); }
            bool NaFrente()
            {
                IntPtr h = IntPtr.Zero; foreach (var p in Process.GetProcessesByName("cs2")) { idJogo = (uint)p.Id; h = p.MainWindowHandle; p.Dispose(); } if (h == IntPtr.Zero) return false; jogo = h; if (Focado()) return true; string era = Dono(GetForegroundWindow());
                for (int i = 0; i < 6 && !Testes.Cancelado; i++)
                {
                    // o Windows só deixa trazer uma janela quem está na frente. Não bastou pedir: minimizar e abrir o jogo o ativa; por último, o app vem para a frente e passa a vez
                    if (i == 2 || i == 3) { ShowWindowAsync(h, 6); Thread.Sleep(700); }
                    if (i >= 4) { IntPtr app; using (var p = Process.GetCurrentProcess()) app = p.MainWindowHandle; if (app != IntPtr.Zero) { ShowWindowAsync(app, 6); Thread.Sleep(400); ShowWindowAsync(app, 9); Thread.Sleep(500); } }
                    if (IsIconic(h)) { ShowWindowAsync(h, 9); Thread.Sleep(300); }
                    uint x, dela = GetWindowThreadProcessId(GetForegroundWindow(), out x), eu = GetCurrentThreadId();
                    bool junto = dela != 0 && dela != eu && AttachThreadInput(eu, dela, true); SetForegroundWindow(h); if (junto) AttachThreadInput(eu, dela, false); Thread.Sleep(1500);
                    if (Focado()) { Core.Log("CS2: estava atrás de " + era + "; o app trouxe o jogo para a frente"); Thread.Sleep(3000); return true; }
                }
                Core.Log("aviso: o CS2 não veio para a frente (está atrás de " + Dono(GetForegroundWindow()) + ")"); return false;
            }
            string Desde(int ini) { string t = nc.Texto(); return t.Length > ini ? t.Substring(ini) : ""; }
            bool Disse(int ini, string o, int seg) { for (int i = 0; i < seg * 4 && !Testes.Cancelado; i++) { if (System.Text.RegularExpressions.Regex.IsMatch(Desde(ini), o)) return true; Thread.Sleep(250); } return false; }
            // um voo inteiro do mapa de benchmark: ele voa, conta 3, 2, 1, sai, e o CS2 escreve o resultado no console. null = não valeu (o motivo vai para o registro)
            public Dictionary<string, object> Voar(string nome)
            {
                for (int vez = 1; vez <= 3 && !Testes.Cancelado; vez++)
                {
                    int ini = nc.Texto().Length; NaFrente(); nc.Enviar("map_workshop " + MAPA + " de_dust2");
                    // sem o roteiro, o que abriu foi a Dust 2 normal, em partida: sai na hora. Saindo dela o CS2 também escreve um FPS, que não vale
                    // (o roteiro cala o console: o nome dele só aparece no primeiro voo; nos seguintes, a prova é ele mexer no canal Console)
                    if (!Disse(ini, "Using spawn points", 150) || !Disse(ini, provado ? "fpsheavenbenchmark|on channel 'Console'" : "fpsheavenbenchmark", 5) || !Disse(ini, "VProfLite started", 60)) { if (!Testes.Cancelado) { Core.Log("teste do CS2: o mapa de benchmark não carregou o roteiro dele. O app não mede em partida normal"); mapaVelho = true; try { File.WriteAllText(Path.Combine(Core.Base, "cs2_console.txt"), Desde(ini)); } catch { } } nc.Enviar("disconnect"); return null; }
                    provado = true;
                    var w = Stopwatch.StartNew(); NaFrente(); string jf = Path.Combine(Core.Base, "cs2_" + nome + ".json"); try { if (File.Exists(jf)) File.Delete(jf); } catch { }
                    // a câmera sai 7 s depois de o medidor do jogo ligar e voa por 111 s: grava só o voo
                    var grava = new Thread(() => { Thread.Sleep(Math.Max(0, 8000 - (int)w.ElapsedMilliseconds)); if (Testes.Cancelado) return; try { Testes.Gravador("REI_FrameCap.exe", "--process cs2.exe --duration 106 --warmup 0 --wait 10 --json \"" + jf + "\"", 200000); } catch (Exception e) { Core.Log("voo do CS2: " + e.Message); } }) { IsBackground = true }; grava.Start();
                    int m = Trava.Mexeu, fora = 0; bool saiu = false, abriu = false; System.Text.RegularExpressions.Match r = null;
                    while (w.Elapsed.TotalSeconds < 280 && !Testes.Cancelado)
                    {
                        Thread.Sleep(250); fora = Focado() ? 0 : fora + 1; if (fora >= 3) { saiu = true; fora = 0; NaFrente(); }
                        string t = Desde(ini); if (!abriu && t.Contains("Disconnecting in order")) { abriu = true; nc.Rapido("showconsole"); } // o mapa manda abrir o console para ver o resultado, e o CS2 não deixa o mapa fazer isso
                        r = System.Text.RegularExpressions.Regex.Match(t, @"FPS: Avg=([\d.]+), P1=([\d.]+)"); if (r.Success) break;
                    }
                    grava.Join(60000); if (Testes.Cancelado) return null; if (r == null || !r.Success || !abriu) { Core.Log("teste do CS2: o voo não chegou ao fim"); return null; } // abriu = o mapa chegou na contagem final
                    Thread.Sleep(5000); nc.Enviar("hideconsole"); // dá tempo de ver o resultado no jogo
                    if (saiu) { Core.Log("CS2: outra janela passou na frente do jogo; " + (vez < 3 ? "repetindo o voo" : "este voo não vale")); etapa("Outra janela passou na frente do jogo. Repetindo o voo…"); continue; }
                    if (Trava.Mexeu - m > 60) Atrapalhado = true; Dictionary<string, object> d = null; try { if (File.Exists(jf)) d = Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(jf)); } catch { } d = d ?? new Dictionary<string, object>();
                    var c = System.Globalization.CultureInfo.InvariantCulture; d["voo_avg"] = Core.D(d, "avg_fps"); d["voo_low"] = Core.D(d, "one_pct_low_fps"); d["avg_fps"] = double.Parse(r.Groups[1].Value, c); d["one_pct_low_fps"] = double.Parse(r.Groups[2].Value, c); return d;
                }
                return null;
            }
            // mede e confere: se outra janela passou na frente ou se mexeram no mouse, o trecho não vale e é repetido (no máximo 5 vezes por teste)
            Dictionary<string, object> Limpo(Func<Dictionary<string, object>> medir)
            {
                while (true)
                {
                    NaFrente(); int m = Trava.Mexeu, visto = m; uint ent = UltimaEntrada(); bool saiu = false, solto = false; Dictionary<string, object> d;
                    using (new System.Threading.Timer(x =>
                    {
                        if (!Focado()) saiu = true; if (!Trava.Ligada && UltimaEntrada() != ent) solto = true;
                        int a = Trava.Mexeu; if (a != visto) { visto = a; nc.Rapido(ANG); } // devolve a câmera na hora
                    }, null, 100, 100)) d = medir();
                    bool mexeu = solto || Trava.Mexeu - m > 60; if (Testes.Cancelado || !saiu && !mexeu) return d;
                    if (refeitos >= 5) { if (!saiu) Atrapalhado = true; Core.Log("aviso: CS2: " + (saiu ? "o jogo ficou atrás de outra janela" : "mexeram no mouse") + " de novo; este trecho " + (saiu ? "não vale" : "foi aceito assim")); return saiu ? null : d; }
                    refeitos++; Core.Log("CS2: " + (saiu ? "outra janela passou na frente do jogo" : "mexeram no mouse") + "; repetindo o trecho"); etapa("Algo mexeu no jogo. Repetindo este trecho…"); Thread.Sleep(2000);
                }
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
            // um comando no console do jogo e o que ele respondeu
            public string Dizer(string cmd, int ms = 700) { int ini = nc.Texto().Length; nc.Enviar(cmd); Thread.Sleep(ms); string t = nc.Texto(); return t.Length > ini ? t.Substring(ini) : ""; }
            // um trecho com a câmera no ponto fixo. null = não gravou
            public Dictionary<string, object> Trecho(string nome, int seg) { return Limpo(() => Parado(nome, seg)); }
            Dictionary<string, object> Parado(string nome, int seg)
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
                if (conectou) foreach (var x in doMapa) nc.Enviar(x.Key + " " + x.Value);
                if (nc != null) { Fechar(nc, conectou, inicio); if (AoFechar != null) AoFechar(); new Thread(() => { var feitas = new HashSet<IntPtr>(); for (int i = 0; i < 20; i++) { Fundo.Recolher(feitas); Thread.Sleep(1000); } }) { IsBackground = true }.Start(); } // a Steam e o medidor de temperatura às vezes só voltam para a tela uns segundos depois
                VoltarLimitesNvidia(limites); VoltarLimitesRadeon(limitesAmd); try { DevolverConsole(); } catch (Exception e) { Core.Log("aviso: config do CS2: " + e.Message); }
                aviso("");
            }
        }

        // devolve as métricas no mesmo formato do teste manual (com "auto_cs2" = 1); null = não deu (aí o app cai no modo F10)
        // cena_cs2 = 4: o mapa de benchmark. Até a 7.0 era o Mirage com bots (2 = FPS médio com os bots parados; sem ela, com eles lutando), que não se compara com o mapa
        // o FPS ao longo do voo; null = teste sem a curva (de outro jogo ou de versão antiga)
        internal static double[] Voo(Dictionary<string, double> d) { if (d == null) return null; var l = new List<double>(); double v; while (d.TryGetValue("voo_" + l.Count.ToString("00"), out v)) l.Add(v); return l.Count >= 8 && l.Max() > 0 ? l.ToArray() : null; }
        static int Cena(Dictionary<string, double> d) { double v; return d != null && d.TryGetValue("cena_cs2", out v) ? (int)v : 0; }
        internal static bool CenaParada(Dictionary<string, double> d) { return Cena(d) >= 2; }
        internal static void MesmaCena(ref Dictionary<string, double> a, ref Dictionary<string, double> d)
        {
            if (a == null || d == null || a.Count == 0 || d.Count == 0 || Cena(a) == Cena(d) || Cena(a) == 4 || Cena(d) == 4) return; // contra o mapa de benchmark nada se compara: quem barra é o auto_cs2 (veja Antigo)
            if (CenaParada(a)) a = Lutando(a); if (CenaParada(d)) d = Lutando(d);
        }
        static Dictionary<string, double> Lutando(Dictionary<string, double> x)
        {
            var c = new Dictionary<string, double>(x); double v; c.Remove("cena_cs2"); c.Remove("avg_fps"); c.Remove("avg_fps__r");
            if (x.TryGetValue("fps_lutando", out v)) c["avg_fps"] = v; if (x.TryGetValue("fps_lutando__r", out v)) c["avg_fps__r"] = v; return c;
        }
        // teste guardado por versão antiga: continua valendo entre si, mas não contra o mapa de benchmark
        internal static void Antigo(params Dictionary<string, double>[] l) { double v; foreach (var d in l) if (d != null && Cena(d) < 4 && d.TryGetValue("auto_cs2", out v) && v == 1) d["auto_cs2"] = 2; }
        internal static bool Sozinho(Dictionary<string, double> d) { double v; return d != null && d.TryGetValue("auto_cs2", out v) && v >= 1; } // medido sem F10
        public static Dictionary<string, double> Medir(string fase, Action<string> etapa, Action<string> aviso)
        {
            var s = new Sessao(); UsoGpu gpu = null;
            try
            {
                if (!s.Abrir(fase, "TESTE DO CS2 (" + fase + "): o CS2 abre sozinho no mapa de benchmark, e a câmera voa pela Dust 2 medindo o seu FPS. Não precisa fazer nada: o jogo fecha sozinho no fim (uns " + (3 + Math.Ceiling(Voos * 2.4)) + " minutos).", etapa, aviso, true)) return null;
                var acc = new Dictionary<string, List<double>>(); var linhas = new List<double[]>(); double[] frio = null, quente = null; double usoGpu = double.NaN; bool gpuOk = false;
                for (int i = 0; i <= Voos && !Testes.Cancelado; i++) // o primeiro voo carrega o mapa e os shaders e não conta
                {
                    etapa(i == 0 ? "Primeiro voo pela Dust 2, para o jogo carregar tudo…" : "Medindo o seu FPS: voo " + i + " de " + Voos + "…"); if (i == 1) { gpu = new UsoGpu(); gpuOk = gpu.Iniciar(); }
                    if (ComCalor && (i == 0 || i == Voos)) { bool fim = i == Voos; new Thread(() => { try { Thread.Sleep(fim ? 122000 : 30000); if (Testes.Cancelado) return; var p = LerPlaca(); if (fim) quente = p; else frio = p; } catch { } }) { IsBackground = true }.Start(); } // a quente é lida com o voo já gravado
                    var d = s.Voar(fase + "_voo_" + i); if (d == null) { if (i == 0 || Testes.Cancelado) return null; continue; }
                    Core.Log(string.Format("CS2 {0}: {1:F1} FPS médio, 1% low {2:F1} (só o voo: {3:F1} e {4:F1})", i == 0 ? "aquecendo" : "voo " + i, Core.D(d, "avg_fps"), Core.D(d, "one_pct_low_fps"), Core.D(d, "voo_avg"), Core.D(d, "voo_low"))); if (i == 0) continue;
                    foreach (var k in new[] { "avg_fps", "one_pct_low_fps", "point_one_pct_low_fps", "p99_frametime_ms", "max_frametime_ms" })
                    {
                        double v = Core.D(d, k); if (double.IsNaN(v)) continue;
                        if (!acc.ContainsKey(k)) acc[k] = new List<double>(); acc[k].Add(v);
                    }
                    object lo; if (d.TryGetValue("linha", out lo) && lo is System.Collections.IEnumerable) linhas.Add(((System.Collections.IEnumerable)lo).Cast<object>().Select(z => Convert.ToDouble(z, System.Globalization.CultureInfo.InvariantCulture)).ToArray());
                }
                if (gpuOk) usoGpu = gpu.Parar(); if (Testes.Cancelado || acc.Count == 0) return null; // cancelado no meio: resultado parcial não vale
                var res = new Dictionary<string, double>();
                foreach (var kv in acc) { res[kv.Key] = kv.Value.Average(); res[kv.Key + "__r"] = kv.Value.Max() - kv.Value.Min(); }
                if (linhas.Count > 0) for (int k = 0; k < linhas.Min(z => z.Length); k++) res["voo_" + k.ToString("00")] = Math.Round(linhas.Average(z => z[k]), 1); // o FPS de cada 2 s do voo, para a curva da comparação
                if (!double.IsNaN(usoGpu)) { res["gpu_uso_pct"] = usoGpu; Core.Log(string.Format("CS2: placa de vídeo em {0:F0}% de uso durante a medição", usoGpu)); }
                res["auto_cs2"] = 1; res["cena_cs2"] = 4; if (s.Atrapalhado) res["mexeram"] = 1;
                if (frio != null && quente != null) { res["clock_frio"] = frio[0]; res["temp_frio"] = frio[1]; res["clock_quente"] = quente[0]; res["temp_quente"] = quente[1]; Core.Log("CS2: placa de " + frio[1].ToString("F0") + " para " + quente[1].ToString("F0") + " graus, clock de " + frio[0].ToString("F0") + " para " + quente[0].ToString("F0") + " MHz no fim do teste"); }
                return res;
            }
            catch (Exception e) { Core.Log("teste automático do CS2 falhou: " + e.Message); return null; }
            finally { if (gpu != null) { gpu.Parar(); gpu.Dispose(); } s.Dispose(); }
        }
    }
}
