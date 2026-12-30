// Deixa o PC na mesma situação nos dois testes: fecha os programas abertos antes de medir, anota o que ficou rodando e reabre tudo no fim.
// Nada é morto à força: cada programa recebe o pedido de fechar, salva o que tem e pode recusar. Quem recusa continua aberto e entra na anotação.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Fundo
    {
        delegate bool VerJanela(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(VerJanela f, IntPtr p);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int c);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr a, IntPtr b);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int acesso, bool herda, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref int n, StringBuilder s);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long ini, out long fim, out long kernel, out long usuario);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out int s, int f, StringBuilder chave);
        [DllImport("rstrtmgr.dll")] static extern int RmRegisterResources(int s, int n1, IntPtr a, int n2, [In] UNICO[] p, int n3, IntPtr c);
        [DllImport("rstrtmgr.dll")] static extern int RmGetList(int s, out int precisa, ref int tem, IntPtr info, out int motivo);
        [DllImport("rstrtmgr.dll")] static extern int RmShutdown(int s, int f, IntPtr aviso);
        [DllImport("rstrtmgr.dll")] static extern int RmEndSession(int s);
        [StructLayout(LayoutKind.Sequential)] struct UNICO { public int Pid; public int IniBaixo, IniAlto; }
        const int VER = 0x1000, WM_CLOSE = 0x10, RM_INFO = 668; // tamanho de RM_PROCESS_INFO

        public class Programa
        {
            public string Nome, Exe, Caminho, Aumid; public bool Visivel, Navegador, Conhecido, Console, Fica, EmChamada, SoChamada; // SoChamada = fecharia, se não fosse o microfone
            public readonly List<int> Pids = new List<int>(); public readonly List<long> Inicios = new List<long>(); public readonly List<IntPtr> Janelas = new List<IntPtr>();
        }

        static readonly HashSet<string> NAVEGADOR = Lista("chrome brave msedge opera vivaldi firefox");
        // rodam escondidos perto do relógio: fecham mesmo sem janela na tela
        static readonly HashSet<string> CONHECIDO = Lista("onedrive dropbox googledrivefs ms-teams slack telegram|creative cloud|qbittorrent utorrent discord spotify whatsapp whatsapp.root signal zoom");
        // fechar tiraria da pessoa um trabalho em andamento sem perguntar (terminal, máquina virtual, editor com programa rodando), ou mexeria em algo que o jogo ou o PC usa
        static readonly HashSet<string> FICA = Lista("windowsterminal cmd powershell powershell_ise pwsh conhost openconsole wezterm-gui alacritty mintty putty code cursor windsurf devenv idea64 pycharm64 webstorm64 rider64 studio64 claude codex orca|docker desktop|vmware vmware-vmx vmplayer virtualbox virtualboxvm vmconnect mstsc anydesk teamviewer rustdesk parsecd sunshine moonlight handbrake java javaw|adobe media encoder|resolve blender");
        static readonly HashSet<string> SISTEMA = Lista("steam steamwebhelper steamservice gameoverlayui explorer msiafterburner rtss rtsshooksloader64 hwinfo64 hwinfo32 hwmonitor hwmonitor_x64 fancontrol librehardwaremonitor openhardwaremonitor aida64|core temp|nvidia app|nvidia overlay|nvcontainer radeonsoftware amdrssrcext lghub lghub_agent icue signalrgb ctfmon textinputhost otimizadorgabriel zebar stellaria-helper stellaria-launcher stellariaswitcher norbanner winlestia yasb glazewm komorebi komorebi-bar"); // os últimos são temas que ficam no lugar da barra do Windows: fechar deixaria a pessoa sem barra nenhuma
        static HashSet<string> Lista(string s) { return new HashSet<string>(s.Split('|').SelectMany(p => p.Contains(" ") && NomeComEspaco(p) ? new[] { p } : p.Split(' ')), StringComparer.OrdinalIgnoreCase); }
        static bool NomeComEspaco(string p) { return p == "creative cloud" || p == "docker desktop" || p == "adobe media encoder" || p == "nvidia app" || p == "nvidia overlay" || p == "core temp"; }

        // Steam, medidor de temperatura e parecidos ficam abertos, mas a janela não precisa aparecer na cara da pessoa toda vez que o jogo do teste fecha
        static readonly HashSet<string> RECOLHE = Lista("steam steamwebhelper msiafterburner rtss hwinfo64 hwinfo32 hwmonitor hwmonitor_x64 fancontrol librehardwaremonitor openhardwaremonitor aida64|core temp|nvidia app|radeonsoftware lghub icue signalrgb");
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int n);
        // a Steam vai para a bandeja, como no X da janela dela; os outros minimizam. feitas = janelas já recolhidas: se a pessoa abrir de novo, fica
        public static void Recolher(HashSet<IntPtr> feitas = null)
        {
            if (Core.Simular) return;
            try { var ids = new Dictionary<int, bool>(); foreach (var p in Process.GetProcesses()) { try { if (RECOLHE.Contains(p.ProcessName)) ids[p.Id] = p.ProcessName.StartsWith("steam", StringComparison.OrdinalIgnoreCase); } catch { } p.Dispose(); } EnumWindows((h, x) => { int pid; bool steam; GetWindowThreadProcessId(h, out pid); if (!ids.TryGetValue(pid, out steam) || !NaBarra(h) || (!steam && IsIconic(h)) || (feitas != null && !feitas.Add(h))) return true; if (steam) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); else ShowWindowAsync(h, 7); return true; }, IntPtr.Zero); }
            catch (Exception e) { Core.Log("recolher janelas: " + e.Message); }
        }

        // ------------------------------------------------------------ o que está aberto
        public static List<Programa> Abertos(Func<int, bool> so = null)
        {
            var vis = new Dictionary<int, List<IntPtr>>(); var com = new HashSet<int>(); var consoles = new HashSet<int>();
            EnumWindows((h, x) => { int pid; GetWindowThreadProcessId(h, out pid); com.Add(pid); if (NaBarra(h)) { var cl = new StringBuilder(64); GetClassName(h, cl, 64); if (cl.ToString() == "ConsoleWindowClass") consoles.Add(pid); List<IntPtr> l; if (!vis.TryGetValue(pid, out l)) vis[pid] = l = new List<IntPtr>(); l.Add(h); } return true; }, IntPtr.Zero);
            var r = new Dictionary<string, Programa>(StringComparer.OrdinalIgnoreCase); int eu, sessao; using (var p = Process.GetCurrentProcess()) { eu = p.Id; sessao = p.SessionId; }
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\"; var usando = NoMicrofone(); var jogos = Jogados();
            foreach (int pid in com)
            {
                if (pid == eu || pid == 0 || (so != null && !so(pid))) continue; int s; try { using (var p = Process.GetProcessById(pid)) s = p.SessionId; } catch { continue; } if (s != sessao) continue;
                string c, a; long ini; if (!Ler(pid, out c, out a, out ini)) continue;
                string exe = Path.GetFileNameWithoutExtension(c); bool nav = NAVEGADOR.Contains(exe), con = nav || CONHECIDO.Contains(exe), v = vis.ContainsKey(pid);
                if (SISTEMA.Contains(exe) || (c.StartsWith(win, StringComparison.OrdinalIgnoreCase) && !FICA.Contains(exe)) || (!v && !con) || exe.StartsWith("REI_", StringComparison.OrdinalIgnoreCase)) continue;
                Programa g; if (!r.TryGetValue(c, out g)) r[c] = g = new Programa { Exe = exe, Caminho = c, Aumid = a, Nome = NomeDe(c, exe), Navegador = nav, Conhecido = con };
                // janela preta: o Windows diz que o dono é o programa de dentro (python, ffmpeg, servidor), e fechar encerra na hora
                g.Pids.Add(pid); g.Inicios.Add(ini); if (consoles.Contains(pid)) g.Console = true; if (v) { g.Visivel = true; g.Janelas.AddRange(vis[pid]); }
            }
            foreach (var g in r.Values) { g.EmChamada = usando.Contains(g.Exe) || (g.Aumid != null && usando.Contains("pacote:" + g.Aumid.Split('!')[0])); g.SoChamada = !(g.Console || FICA.Contains(g.Exe) || EhJogo(g.Caminho) || (!DaLista(g) && jogos.Contains(g.Caminho)) || (g.Navegador && Baixando())); g.Fica = !g.SoChamada || (ManterChamada && g.EmChamada); }
            return r.Values.OrderByDescending(g => g.Visivel).ThenBy(g => g.Nome).ToList();
        }
        static bool DaLista(Programa g) { return g.Navegador || g.Conhecido; }
        // janela que aparece na barra de tarefas
        static bool NaBarra(IntPtr h)
        {
            int esc; if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0 || GetWindow(h, 4) != IntPtr.Zero || (GetWindowLong(h, -20) & 0x80) != 0) return false;
            return DwmGetWindowAttribute(h, 14, out esc, 4) != 0 || esc == 0;
        }
        static bool Ler(int pid, out string caminho, out string aumid, out long ini)
        {
            caminho = aumid = null; ini = 0; IntPtr h = OpenProcess(VER, false, pid); if (h == IntPtr.Zero) return false;
            try
            {
                var s = new StringBuilder(1024); int n = s.Capacity; if (!QueryFullProcessImageName(h, 0, s, ref n)) return false; caminho = s.ToString();
                long f, k, u; GetProcessTimes(h, out ini, out f, out k, out u);
                try { s = new StringBuilder(512); n = s.Capacity; if (caminho.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) > 0 && GetApplicationUserModelId(h, ref n, s) == 0) aumid = s.ToString(); } catch { }
                return true;
            }
            finally { CloseHandle(h); }
        }
        static bool Vivo(int pid, long ini) { string c, a; long i; return Ler(pid, out c, out a, out i) && i == ini && !Saiu(pid); }
        static bool Saiu(int pid) { try { using (var p = Process.GetProcessById(pid)) return p.HasExited; } catch { return true; } }
        static string NomeDe(string c, string exe)
        {
            string n = null; try { n = (FileVersionInfo.GetVersionInfo(c).FileDescription ?? "").Trim(); } catch { }
            if (string.IsNullOrEmpty(n) || n.Length > 32) n = exe; return n.Replace(" Browser", "").Replace("Google ", "").Replace("Microsoft ", "");
        }
        static bool EhJogo(string c) { return new[] { "\\steamapps\\common\\", "\\Epic Games\\", "\\Riot Games\\", "\\XboxGames\\", "\\Rockstar Games\\", "\\FiveM\\", "\\Roblox\\", "\\EA Games\\", "\\Electronic Arts\\", "\\Ubisoft Game Launcher\\games\\", "\\GOG Galaxy\\Games\\", "\\GOG Games\\" }.Any(x => c.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0) && Path.GetFileName(c).IndexOf("Launcher", StringComparison.OrdinalIgnoreCase) < 0 && c.IndexOf("\\Launcher\\", StringComparison.OrdinalIgnoreCase) < 0; }
        // os jogos que a Barra de Jogo do Windows já reconheceu neste PC, de qualquer loja
        static HashSet<string> Jogados()
        {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase); try { using (var k = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children")) if (k != null) foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) { var c = s == null ? null : s.GetValue("MatchedExeFullPath") as string; if (!string.IsNullOrEmpty(c)) r.Add(c); } } catch { } return r;
        }
        // download em andamento: fechar o navegador perderia o arquivo
        static bool Baixando()
        {
            var pastas = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Action<string> mais = p => { try { if (!string.IsNullOrEmpty(p)) pastas.Add(Environment.ExpandEnvironmentVariables(p)); } catch { } };
            mais(@"%USERPROFILE%\Downloads"); try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders")) if (k != null) mais(k.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string); } catch { }
            // a pasta que a pessoa escolheu no navegador
            foreach (var u in new[] { @"%LOCALAPPDATA%\Google\Chrome\User Data", @"%LOCALAPPDATA%\BraveSoftware\Brave-Browser\User Data", @"%LOCALAPPDATA%\Microsoft\Edge\User Data", @"%LOCALAPPDATA%\Vivaldi\User Data", @"%APPDATA%\Opera Software" })
                try { string b = Environment.ExpandEnvironmentVariables(u); if (Directory.Exists(b)) foreach (var d in Directory.GetDirectories(b)) { string f = Path.Combine(d, "Preferences"); if (!File.Exists(f)) continue; string s; using (var a = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))) s = a.ReadToEnd(); foreach (Match m in Regex.Matches(s, "\"default_directory\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"")) mais(m.Groups[1].Value.Replace("\\\\", "\\").Replace("\\/", "/")); } } catch { }
            // aberto por outro programa = ainda baixando. A hora do arquivo não serve: o Windows só a atualiza quando ele é fechado
            foreach (var p in pastas) try { if (Directory.Exists(p)) foreach (var f in Directory.GetFiles(p)) { string x = Path.GetExtension(f).ToLowerInvariant(); if ((x == ".crdownload" || x == ".opdownload" || x == ".part") && EmUso(f)) return true; } } catch { }
            return false;
        }

        static bool EmUso(string f) { try { using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.None)) { } return false; } catch (FileNotFoundException) { return false; } catch (IOException) { return true; } catch { return false; } }

        // quem está com o microfone aberto agora: numa chamada, fechar derruba a conversa
        public static bool ManterChamada = true;
        public static HashSet<string> NoMicrofone()
        {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Func<RegistryKey, bool> agora = s => s != null && Convert.ToInt64(s.GetValue("LastUsedTimeStart") ?? 0L) > 0 && Convert.ToInt64(s.GetValue("LastUsedTimeStop") ?? 1L) == 0;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone")) // apps da Store: WhatsApp, Teams novo
                    if (k != null) foreach (var n in k.GetSubKeyNames()) if (n != "NonPackaged") using (var s = k.OpenSubKey(n)) if (agora(s)) r.Add("pacote:" + n);
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged"))
                    if (k != null) foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n))
                        if (agora(s)) { string e = Path.GetFileNameWithoutExtension(n.Substring(n.LastIndexOf('#') + 1)); if (Process.GetProcessesByName(e).Length > 0) r.Add(e); }
            }
            catch { }
            return r;
        }

        // ------------------------------------------------------------ fechar
        public class Resultado { public List<Programa> Fechados = new List<Programa>(), Ficaram = new List<Programa>(); }

        // espera = quantos segundos dar para a pessoa responder "salvar?" num programa que perguntou
        public static Resultado Fechar(List<Programa> l, int espera, Action<string> status, Func<bool> parar)
        {
            var r = new Resultado(); r.Ficaram.AddRange(l.Where(p => p.Fica)); var alvo = l.Where(p => !p.Fica).ToList(); if (alvo.Count == 0) return r;
            foreach (var p in alvo) Guardar(p); // antes de fechar: se o app cair no meio, dá para reabrir
            status("Fechando " + Nomes(alvo) + "…");
            // navegador e programas de conversa: o mesmo pedido que o Windows faz ao desligar. Assim as abas de todas as janelas voltam depois
            Pedir(alvo.Where(p => p.Conhecido).ToList());
            foreach (var p in alvo.Where(p => !p.Conhecido)) foreach (var h in p.Janelas) PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            var rel = Stopwatch.StartNew(); List<Programa> resta;
            for (; ; )
            {
                resta = alvo.Where(NaTela).ToList(); double s = rel.Elapsed.TotalSeconds;
                if (parar() || s > (resta.Count == 0 ? 4 : 8 + espera) || (resta.Count == 0 && alvo.All(Acabou))) break;
                if (s > 8 && resta.Count > 0) status("Responda na janela de " + Nomes(resta) + " (salvar ou fechar). O teste segue em " + Math.Max(0, (int)(8 + espera - s)) + " s…");
                Thread.Sleep(250);
            }
            foreach (var p in alvo) if (Acabou(p)) r.Fechados.Add(p); else if (NaTela(p)) { Esquecer(p); r.Ficaram.Add(p); } // sem janela, mas ainda rodando: ou está perto do relógio, ou demora a fechar. Fica na lista, e o Reabrir pula o que continua aberto
            Core.Log("Antes do teste: " + (r.Fechados.Count == 0 ? "nada para fechar" : (r.Fechados.Count == 1 ? "fechado " : "fechados ") + Nomes(r.Fechados)) + (r.Ficaram.Count == 0 ? "" : (r.Ficaram.Count == 1 ? "; continua aberto " : "; continuam abertos ") + Nomes(r.Ficaram)));
            return r;
        }
        static bool Acabou(Programa p) { for (int i = 0; i < p.Pids.Count; i++) if (Vivo(p.Pids[i], p.Inicios[i])) return false; return true; }
        public static bool Aberto(Programa p) { return !Acabou(p) && NaTela(p); }
        static bool NaTela(Programa p) { return p.Visivel && p.Janelas.Any(h => { int pid; GetWindowThreadProcessId(h, out pid); return p.Pids.Contains(pid) && IsWindowVisible(h); }); }
        static void Pedir(List<Programa> l)
        {
            var u = l.SelectMany(p => p.Pids.Select((x, i) => new UNICO { Pid = x, IniBaixo = (int)(p.Inicios[i] & 0xFFFFFFFF), IniAlto = (int)(p.Inicios[i] >> 32) })).ToArray(); if (u.Length == 0) return;
            int s, precisa, tem = 0, motivo; if (RmStartSession(out s, 0, new StringBuilder(64)) != 0) return; IntPtr m = IntPtr.Zero;
            try
            {
                if (RmRegisterResources(s, 0, IntPtr.Zero, u.Length, u, 0, IntPtr.Zero) != 0) return;
                int e = RmGetList(s, out precisa, ref tem, IntPtr.Zero, out motivo); // sem montar a lista, o Windows não deixa pedir o fechamento
                if (e == 234) { tem = precisa + 8; m = Marshal.AllocHGlobal(tem * RM_INFO); e = RmGetList(s, out precisa, ref tem, m, out motivo); }
                e = e != 0 ? e : RmShutdown(s, 0, IntPtr.Zero); if (e != 0) Core.Log("aviso: o Windows respondeu " + e + " ao pedido de fechar os programas");
            }
            finally { if (m != IntPtr.Zero) Marshal.FreeHGlobal(m); RmEndSession(s); }
        }
        public static string Nomes(IEnumerable<Programa> l) { return Juntar(l.Select(p => p.Nome).Distinct().ToList(), 4); }
        public static string Juntar(List<string> n, int max)
        {
            if (n.Count > max) { int q = n.Count - max + 1; n = n.Take(max - 1).ToList(); n.Add("mais " + q); }
            return n.Count < 2 ? string.Join("", n) : string.Join(", ", n.Take(n.Count - 1)) + " e " + n[n.Count - 1];
        }

        // ------------------------------------------------------------ reabrir
        static string Arq { get { return Path.Combine(Core.Base, "reabrir.txt"); } }
        static readonly object trava = new object();
        static List<string> Guardados() { try { return File.Exists(Arq) ? File.ReadAllLines(Arq).Where(x => x.Contains("|")).ToList() : new List<string>(); } catch { return new List<string>(); } }
        static void Gravar(List<string> l) { try { if (l.Count == 0) File.Delete(Arq); else File.WriteAllLines(Arq, l, Encoding.UTF8); } catch (Exception e) { Core.Log("aviso: lista para reabrir: " + e.Message); } }
        // navegador que só rodava escondido não estava aberto para a pessoa: não volta
        static void Guardar(Programa p) { if (p.Navegador && !p.Visivel) return; lock (trava) { var l = Guardados(); if (!l.Any(x => x.EndsWith("|" + p.Caminho, StringComparison.OrdinalIgnoreCase))) { l.Add((p.Navegador ? "n" : "p") + "|" + p.Aumid + "|" + p.Caminho); Gravar(l); } } }
        static void Esquecer(Programa p) { lock (trava) Gravar(Guardados().Where(x => !x.EndsWith("|" + p.Caminho, StringComparison.OrdinalIgnoreCase)).ToList()); }
        public static bool TemParaReabrir { get { lock (trava) return Guardados().Count > 0; } }
        // o app caiu ou foi encerrado no meio do teste agora há pouco: os programas ainda fazem falta
        public static bool Recente { get { try { return File.Exists(Arq) && (DateTime.Now - File.GetLastWriteTime(Arq)).TotalMinutes < 30; } catch { return false; } } }
        // lista de uma vez que o app não terminou: depois de um dia, reabrir seria estranho
        public static void Limpar(bool tudo) { lock (trava) try { if (File.Exists(Arq) && (tudo || (DateTime.Now - File.GetLastWriteTime(Arq)).TotalHours > 24)) File.Delete(Arq); } catch { } }

        // pelo Explorer: o programa volta sem a permissão de administrador deste app
        public static List<string> Reabrir()
        {
            List<string> l; lock (trava) { l = Guardados(); Gravar(new List<string>()); } var r = new List<string>();
            foreach (var x in l)
            {
                var c = x.Split('|'); if (c.Length < 3) continue; string exe = Path.GetFileNameWithoutExtension(c[2]);
                try
                {
                    if (Process.GetProcessesByName(exe).Any(p => { string cam, a; long i; return Ler(p.Id, out cam, out a, out i) && cam.Equals(c[2], StringComparison.OrdinalIgnoreCase); })) continue;
                    if (c[1] != "") { using (Process.Start("explorer.exe", "shell:AppsFolder\\" + c[1])) { } }
                    else
                    {
                        if (!File.Exists(c[2])) continue; string lnk = Path.Combine(Core.Base, "reabrir" + r.Count + ".lnk"), arg = c[0] == "n" && !exe.Equals("firefox", StringComparison.OrdinalIgnoreCase) ? "--restore-last-session" : "";
                        var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t), at = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                        foreach (var par in new[] { new object[] { "TargetPath", c[2] }, new object[] { "Arguments", arg }, new object[] { "WorkingDirectory", Path.GetDirectoryName(c[2]) }, new object[] { "WindowStyle", 7 } }) at.GetType().InvokeMember((string)par[0], BindingFlags.SetProperty, null, at, new[] { par[1] });
                        at.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, at, null); using (Process.Start("explorer.exe", "\"" + lnk + "\"")) { }
                    }
                    r.Add(NomeDe(c[2], exe));
                }
                catch (Exception e) { Core.Log("aviso: não reabriu " + exe + ": " + e.Message); }
            }
            if (r.Count > 0) Core.Log("Reabertos depois do teste: " + Juntar(r, 20)); return r;
        }

        // ------------------------------------------------------------ a situação era a mesma?
        // quanto cada programa usa do processador inteiro (%), somando os processos de mesmo nome
        public static Dictionary<string, double> Retrato(double segundos)
        {
            Func<Dictionary<string, double>> ler = () => { var m = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); foreach (var p in Process.GetProcesses()) using (p) try { string n = p.ProcessName.ToLowerInvariant(); if (p.Id < 8 || n == "otimizadorgabriel") continue; double v; m.TryGetValue(n, out v); m[n] = v + p.TotalProcessorTime.TotalMilliseconds; } catch { } return m; };
            var rel = Stopwatch.StartNew(); var a = ler(); Thread.Sleep((int)(segundos * 1000)); var d = ler(); double tot = rel.Elapsed.TotalMilliseconds * Environment.ProcessorCount;
            return d.ToDictionary(x => x.Key, x => { double v; a.TryGetValue(x.Key, out v); return Math.Round(Math.Max(0, 100 * (x.Value - v) / tot), 2); });
        }
        const string CHAVE = "fundo:";
        public static void Anotar(Dictionary<string, double> sis, Dictionary<string, double> retrato) { sis["limpo"] = 1; foreach (var x in retrato) sis[CHAVE + x.Key] = x.Value; }
        public static bool Limpo(Dictionary<string, double> sis) { double v; return sis != null && sis.TryGetValue("limpo", out v) && v == 1; }
        // null = a mesma situação (ou diferença pequena demais para mudar o FPS)
        public static string Diferenca(Dictionary<string, double> antes, Dictionary<string, double> depois)
        {
            if (!Limpo(antes) || !Limpo(depois)) return null;
            Func<Dictionary<string, double>, Dictionary<string, double>, List<KeyValuePair<string, double>>> so = (x, y) => x.Where(k => k.Key.StartsWith(CHAVE) && k.Value >= 0.5 && !y.ContainsKey(k.Key)).OrderByDescending(k => k.Value).ToList();
            var mais = so(depois, antes); var menos = so(antes, depois); Func<List<KeyValuePair<string, double>>, string> nomes = l => Juntar(l.Select(k => k.Key.Substring(CHAVE.Length)).ToList(), 3);
            if (mais.Sum(k => k.Value) >= 2) return "No DEPOIS havia programa a mais usando o processador (" + nomes(mais) + "): o resultado pode parecer pior do que é";
            if (menos.Sum(k => k.Value) >= 2) return "No ANTES havia programa a mais usando o processador (" + nomes(menos) + "): parte do ganho pode ser só isso";
            return null;
        }
    }
}
