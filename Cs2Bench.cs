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
            public void Enviar(string cmd) { try { var d = Encoding.UTF8.GetBytes(cmd + "\n"); s.Write(d, 0, d.Length); s.Flush(); } catch { } Thread.Sleep(250); }
            public string Texto() { lock (buf) return buf.ToString(); }
            public void Dispose() { vivo = false; try { c.Close(); } catch { } }
        }

        static void Fechar(Console2 nc)
        {
            if (nc != null) { nc.Enviar("quit"); nc.Dispose(); }
            Thread.Sleep(5000);
            foreach (var p in Process.GetProcessesByName("cs2")) try { p.Kill(); } catch { }
        }

        // devolve as métricas no mesmo formato do teste manual; null = não deu (aí o app cai no modo F10)
        public static Dictionary<string, double> Medir(string fase, Action<string> etapa, Action<string> aviso)
        {
            string steam = Steam();
            if (steam == null) { Core.Log("teste automático do CS2: Steam não encontrada; usando o modo F10"); return null; }
            if (Process.GetProcessesByName("cs2").Length > 0) { Core.Log("teste automático do CS2: o jogo já está aberto; feche para o app abrir do jeito certo. Usando o modo F10"); return null; }
            Console2 nc = null;
            try
            {
                aviso("TESTE DO CS2 (" + fase + "): o app vai abrir o CS2 sozinho num mapa com bots e medir 3 trechos de 25 s. Se a Steam perguntar sobre as opções de inicialização, confirme. Depois não mexa no PC até ele fechar o jogo (uns 4 minutos).");
                etapa("Abrindo o CS2 pela Steam (" + fase + ")…");
                Process.Start(new ProcessStartInfo(steam, "-applaunch 730 -insecure -novid -netconport " + PORTA + " +engine_no_focus_sleep 0 +fps_max 0 +map de_mirage") { UseShellExecute = false });
                nc = new Console2();
                if (!nc.Conectar(180)) { Core.Log("teste automático do CS2: o console do jogo não respondeu"); return null; }
                etapa("Carregando o mapa…");
                var fim = DateTime.Now.AddSeconds(240);
                while (!nc.Texto().Contains("CSGO_GAME_UI_STATE_INGAME"))
                {
                    if (Testes.Cancelado || DateTime.Now > fim) { Core.Log("teste automático do CS2: o mapa não carregou a tempo"); return null; }
                    Thread.Sleep(2000);
                }
                Thread.Sleep(5000);
                foreach (var c in new[] { "sv_cheats 1", "mp_warmup_end", "mp_ignore_round_win_conditions 1", "mp_roundtime 60", "mp_freezetime 0",
                                          "mp_autoteambalance 0", "mp_limitteams 0", "bot_quota_mode normal", "bot_quota 10", "bot_difficulty 2",
                                          "mp_respawn_on_death_ct 1", "mp_respawn_on_death_t 1", "mp_respawn_immunitytime 0", "jointeam 3 1" }) nc.Enviar(c);
                Thread.Sleep(3000);
                foreach (var c in new[] { "god", "bot_ignore_players 1", POS, ANG }) nc.Enviar(c);
                etapa("Aquecendo a cena (45 s)…");
                for (int i = 0; i < 45 && !Testes.Cancelado; i++) Thread.Sleep(1000);

                var acc = new Dictionary<string, List<double>>();
                var gpu = new UsoGpu(); bool gpuOk = gpu.Iniciar();
                for (int rod = 1; rod <= 3 && !Testes.Cancelado; rod++)
                {
                    etapa(string.Format("Medindo o CS2 ({0}, trecho {1}/3)…", fase, rod));
                    nc.Enviar(POS); nc.Enviar(ANG); Thread.Sleep(2000);
                    string jf = Path.Combine(Core.Base, string.Format("cs2_{0}_{1}.json", fase, rod));
                    if (File.Exists(jf)) File.Delete(jf);
                    Core.Run(Core.Tool("REI_FrameCap.exe"), "--process cs2.exe --duration 25 --warmup 0 --wait 10 --json \"" + jf + "\"", 120000);
                    if (!File.Exists(jf)) { Core.Log("trecho " + rod + " sem quadros"); continue; }
                    Dictionary<string, object> d;
                    try { d = Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(jf)); } catch { continue; }
                    foreach (var k in new[] { "avg_fps", "one_pct_low_fps", "point_one_pct_low_fps", "p99_frametime_ms", "max_frametime_ms" })
                    {
                        double v = Core.D(d, k); if (double.IsNaN(v)) continue;
                        if (!acc.ContainsKey(k)) acc[k] = new List<double>(); acc[k].Add(v);
                    }
                    Core.Log(string.Format("CS2 trecho {0}: {1:F1} FPS médio, 1% low {2:F1}", rod, Core.D(d, "avg_fps"), Core.D(d, "one_pct_low_fps")));
                }
                double usoGpu = gpuOk ? gpu.Parar() : double.NaN; gpu.Dispose();
                if (acc.Count == 0) return null;
                var res = new Dictionary<string, double>();
                foreach (var kv in acc) { res[kv.Key] = kv.Value.Average(); res[kv.Key + "__r"] = kv.Value.Max() - kv.Value.Min(); }
                if (!double.IsNaN(usoGpu)) { res["gpu_uso_pct"] = usoGpu; Core.Log(string.Format("CS2: placa de vídeo em {0:F0}% de uso durante a medição", usoGpu)); }
                return res;
            }
            catch (Exception e) { Core.Log("teste automático do CS2 falhou: " + e.Message); return null; }
            finally { etapa("Fechando o CS2…"); Fechar(nc); aviso(""); }
        }
    }
}
