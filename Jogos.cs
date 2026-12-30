// Jogos instalados (Steam, Epic, Riot, Rockstar, avulsos e emuladores) e os ajustes que valem por jogo: placa de vídeo dedicada
// (PC ou notebook com duas placas) e Power Throttling desligado só nos jogos (no notebook, onde o desligamento global gasta bateria).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace REIOtimizador
{
    public static class Jogos
    {
        // pastas de cada jogo instalado
        public static List<string> Pastas(Analise an)
        {
            var r = new List<string>();
            try
            {
                string steam = string.IsNullOrEmpty(an.SteamPath) ? null : an.SteamPath.Replace('/', '\\');
                var libs = new List<string>();
                if (steam != null) libs.Add(steam);
                string lf = steam == null ? null : Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (lf != null && File.Exists(lf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(lf), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                foreach (var l in libs.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    string c = Path.Combine(l, @"steamapps\common");
                    try { if (Directory.Exists(c)) r.AddRange(Directory.GetDirectories(c).Where(d => !Regex.IsMatch(Path.GetFileName(d), "(?i)^Steamworks Shared$|^SteamVR$|Redistributable|^wallpaper_engine$|^Soundpad$|^ShareX$|^Rainmeter$|^DisplayFusion$"))); }
                    catch (Exception e) { Core.Log("   aviso: Steam em " + l + ": " + e.Message); } // uma biblioteca com problema não esconde as outras
                }
            }
            catch (Exception e) { Core.Log("   aviso: Steam: " + e.Message); }
            try
            {
                string man = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
                var js = new JavaScriptSerializer();
                if (Directory.Exists(man))
                    foreach (var f in Directory.GetFiles(man, "*.item"))
                        try { var d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); object p; if (d.TryGetValue("InstallLocation", out p) && p != null) r.Add(p.ToString().Replace('/', '\\').TrimEnd('\\')); } catch { }
            }
            catch (Exception e) { Core.Log("   aviso: Epic: " + e.Message); }
            r.AddRange(PastasRiot());
            // GTA V e Red Dead comprados direto na Rockstar
            foreach (var k in new[] { "Grand Theft Auto V", "GTAV Enhanced", "Red Dead Redemption 2" })
            {
                string tipo, v;
                if (Core.RegGet("HKLM", @"SOFTWARE\WOW6432Node\Rockstar Games\" + k, "InstallFolder", out tipo, out v) && !string.IsNullOrEmpty(v)) r.Add(v.TrimEnd('\\'));
            }
            return r.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // jogos de GOG, Ubisoft Connect, EA app, Battle.net e Xbox (Game Pass): só para a placa dedicada e o Power Throttling
        // (a compactação e as configs ficam só nas lojas de antes)
        internal static List<string> PastasOutras()
        {
            var r = new List<string>();
            Action<Microsoft.Win32.RegistryKey, string, string> sub = (raiz, ch, val) =>
            {
                try
                {
                    using (var k = raiz.OpenSubKey(ch))
                        if (k != null)
                            foreach (var s in k.GetSubKeyNames())
                                try { using (var a = k.OpenSubKey(s)) { string v = a == null ? null : Convert.ToString(a.GetValue(val)); if (!string.IsNullOrEmpty(v)) r.Add(v.Trim().Trim('"').TrimEnd('\\', '/').Replace('/', '\\')); } }
                                catch { }
                }
                catch { }
            };
            var lm = Microsoft.Win32.Registry.LocalMachine;
            sub(lm, @"SOFTWARE\WOW6432Node\GOG.com\Games", "path");
            sub(lm, @"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs", "InstallDir");
            // EA app e Battle.net: pela lista de programas instalados, pelo fabricante (sem os próprios launchers)
            foreach (var ch in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                try
                {
                    using (var k = lm.OpenSubKey(ch))
                        if (k != null)
                            foreach (var s in k.GetSubKeyNames())
                                try
                                {
                                    using (var a = k.OpenSubKey(s))
                                    {
                                        if (a == null) continue;
                                        string pub = Convert.ToString(a.GetValue("Publisher")) ?? "", nome = Convert.ToString(a.GetValue("DisplayName")) ?? "", loc = Convert.ToString(a.GetValue("InstallLocation")) ?? "";
                                        if (Regex.IsMatch(pub, @"(?i)^(Electronic Arts|Blizzard Entertainment)") && !Regex.IsMatch(nome, @"(?i)^(EA app|Origin|Battle\.net)\b|\bLauncher\b|\bInstaller\b") && loc.Trim().Length > 3)
                                            r.Add(loc.Trim().Trim('"').TrimEnd('\\'));
                                    }
                                }
                                catch { }
                }
                catch { }
            // Xbox: X:\XboxGames\<jogo>\Content em cada disco
            try
            {
                foreach (var dr in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
                {
                    string x = Path.Combine(dr.RootDirectory.FullName, "XboxGames");
                    if (Directory.Exists(x)) foreach (var g in Directory.GetDirectories(x)) { string c = Path.Combine(g, "Content"); if (Directory.Exists(c)) r.Add(c); }
                }
            }
            catch { }
            var raizes = new HashSet<string>(new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.Windows) }
                .Where(x => !string.IsNullOrEmpty(x)).Select(x => x.TrimEnd('\\')), StringComparer.OrdinalIgnoreCase);
            return r.Where(p => { try { return Directory.Exists(p) && !raizes.Contains(p) && Path.GetPathRoot(p).TrimEnd('\\') != p.TrimEnd('\\'); } catch { return false; } })
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<string> PastasRiot()
        {
            var r = new List<string>();
            try
            {
                string riot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata");
                if (Directory.Exists(riot))
                    foreach (var f in Directory.GetFiles(riot, "*.product_settings.yaml", SearchOption.AllDirectories))
                    {
                        var m = Regex.Match(File.ReadAllText(f), "product_install_full_path:\\s*\"?([^\"\\r\\n]+)");
                        if (m.Success) r.Add(m.Groups[1].Value.Trim().Replace('/', '\\'));
                    }
            }
            catch (Exception e) { Core.Log("   aviso: Riot: " + e.Message); }
            return r;
        }

        // jogos que não moram na pasta de uma loja: FiveM, Roblox, o Java do launcher do Minecraft e o BlueStacks
        internal static IEnumerable<string> Avulsos()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string pf = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string fivem = FiveM.App(); var r = new List<string>();
            Action<string, string, SearchOption> busca = (pasta, filtro, modo) => { try { if (Directory.Exists(pasta)) r.AddRange(Directory.GetFiles(pasta, filtro, modo)); } catch { } };
            if (fivem != null) busca(Path.Combine(fivem, @"data\cache\subprocess"), "FiveM*GTAProcess.exe", SearchOption.TopDirectoryOnly);
            busca(Path.Combine(local, @"Roblox\Versions"), "RobloxPlayerBeta.exe", SearchOption.AllDirectories);
            foreach (var p in new[] { Path.Combine(roaming, @".minecraft\runtime"), Path.Combine(x86, @"Minecraft Launcher\runtime"), Path.Combine(local, @"Packages\Microsoft.4297127D64EC6_8wekyb3d8bbwe\LocalCache\Local\runtime") })
                busca(p, "javaw.exe", SearchOption.AllDirectories);
            foreach (var p in new[] { "BlueStacks_nxt", "BlueStacks_msi5" }) busca(Path.Combine(pf, p), "HD-Player.exe", SearchOption.TopDirectoryOnly);
            r.AddRange(Emuladores());
            return r;
        }

        // Emuladores: o .exe que desenha a tela, que é o que precisa da placa dedicada (no BlueStacks, LDPlayer, MuMu e afins não é
        // a máquina virtual). Acha pela lista de programas instalados, pelos atalhos (emulador portátil) e pelas pastas de costume.
        static readonly Regex EMU_NOME = new Regex(@"(?i)RetroArch|PCSX2|RPCS3|Dolphin|Ryujinx|yuzu|suyu|sudachi|citron|Citra|Lime3DS|Azahar|Cemu|PPSSPP|DuckStation|xemu|Xenia|shadPS4|Vita3K|melonDS|mGBA|Flycast|Redream|ePSXe|Project64|Snes9x|BlueStacks|LDPlayer|MuMu|NoxPlayer|\bNox\b|MEmu|GameLoop|TxGameAssistant");
        static readonly Regex EMU_EXE = new Regex(@"(?i)^(retroarch|pcsx2(-qt)?(x64)?(-avx2)?|rpcs3|Dolphin|DolphinWX|Ryujinx|yuzu|suyu|sudachi|citron|citra-qt|lime3ds(-gui)?|azahar|Cemu|PPSSPPWindows(64)?|duckstation-qt(-x64)?(-ReleaseLTCG)?|xemu|xenia(_canary)?|shadPS4|Vita3K|melonDS|mGBA|flycast|redream|ePSXe|Project64|snes9x(-x64)?|HD-Player|dnplayer|MuMuPlayer|MuMuNxDevice|Nox|MEmu|AndroidEmulatorEn|AndroidEmulatorEx|AndroidEmulator)\.exe$");

        // nome do primeiro emulador de Android instalado, ou null
        internal static string EmuladorAndroid()
        {
            foreach (var e in Emuladores())
            {
                string n = Path.GetFileNameWithoutExtension(e).ToLowerInvariant();
                if (n == "hd-player") return "BlueStacks";
                if (n == "dnplayer") return "LDPlayer";
                if (n.StartsWith("mumu")) return "MuMu";
                if (n == "nox") return "Nox";
                if (n == "memu") return "MEmu";
                if (n.StartsWith("androidemulator")) return "GameLoop";
            }
            return null;
        }

        // a análise, a placa dedicada e o Power Throttling pedem a lista em seguida: guarda por 2 minutos
        static List<string> emuCache; static DateTime emuQuando;
        internal static List<string> Emuladores()
        {
            if (emuCache != null && (DateTime.UtcNow - emuQuando).TotalMinutes < 2) return emuCache.ToList();
            emuCache = AcharEmuladores(); emuQuando = DateTime.UtcNow; return emuCache.ToList();
        }

        // .exe de emulador até 'nivel' pastas abaixo, sem descer na árvore inteira (pasta de thumbnails do RetroArch tem milhares de arquivos)
        static readonly Regex DADOS_EMU = new Regex(@"(?i)^(thumbnails|saves?|states|screenshots|shaders?|cache|logs?|playlists|assets|cores|bios|roms|games|textures|memcards|downloads)$");
        static void Descer(string d, int nivel, List<string> r)
        {
            try { r.AddRange(Directory.EnumerateFiles(d, "*.exe").Where(x => EMU_EXE.IsMatch(Path.GetFileName(x)))); } catch { }
            if (nivel <= 0 || r.Count > 40) return;
            try { foreach (var s in Directory.EnumerateDirectories(d).Where(s => !DADOS_EMU.IsMatch(Path.GetFileName(s))).Take(200)) Descer(s, nivel - 1, r); } catch { }
        }

        static List<string> AcharEmuladores()
        {
            var pastas = new List<string>(); var diretos = new List<string>();
            Action<string> pasta = d => { try { if (!string.IsNullOrEmpty(d)) { d = d.Trim().Trim('"').TrimEnd('\\'); if (Directory.Exists(d)) pastas.Add(d); } } catch { } };
            Action<string> doExe = f => { try { if (string.IsNullOrEmpty(f)) return; f = f.Trim().Trim('"'); int v = f.LastIndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (v <= 0) return; f = f.Substring(0, v + 4);
                if (EMU_EXE.IsMatch(Path.GetFileName(f)) && File.Exists(f)) diretos.Add(f); pasta(Path.GetDirectoryName(f)); } catch { } };
            // 1) Programas instalados (Configurações > Aplicativos)
            foreach (var raiz in new[] { Microsoft.Win32.Registry.LocalMachine, Microsoft.Win32.Registry.CurrentUser })
                foreach (var ch in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                    try
                    {
                        using (var k = raiz.OpenSubKey(ch))
                            if (k != null)
                                foreach (var s in k.GetSubKeyNames())
                                    try
                                    {
                                        using (var a = k.OpenSubKey(s))
                                        {
                                            if (a == null || !EMU_NOME.IsMatch(Convert.ToString(a.GetValue("DisplayName")) ?? "")) continue;
                                            pasta(Convert.ToString(a.GetValue("InstallLocation")));
                                            doExe(Convert.ToString(a.GetValue("DisplayIcon")));
                                        }
                                    }
                                    catch { }
                    }
                    catch { }
            // 2) Atalhos da área de trabalho e do menu Iniciar (RetroArch, Ryujinx, Cemu e outros costumam ser só uma pasta solta)
            object sh = null;
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                if (t != null) sh = Activator.CreateInstance(t);
                if (sh != null)
                    foreach (var esp in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
                    {
                        string d = Environment.GetFolderPath(esp);
                        if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
                        IEnumerable<string> lnks;
                        try { lnks = Directory.EnumerateFiles(d, "*.lnk", esp == Environment.SpecialFolder.Programs || esp == Environment.SpecialFolder.CommonPrograms ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Take(2000).ToList(); }
                        catch { continue; }
                        foreach (var l in lnks)
                        {
                            if (!EMU_NOME.IsMatch(Path.GetFileNameWithoutExtension(l))) continue;
                            object atalho = null;
                            try
                            {
                                atalho = sh.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { l });
                                doExe(Convert.ToString(atalho.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, atalho, null)));
                            }
                            catch { }
                            finally { if (atalho != null) try { Marshal.ReleaseComObject(atalho); } catch { } }
                        }
                    }
            }
            catch { }
            finally { if (sh != null) try { Marshal.ReleaseComObject(sh); } catch { } }
            // 3) Pastas de costume
            string pf = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            foreach (var d in new[] { @"C:\RetroArch-Win64", @"C:\RetroArch", @"C:\LDPlayer", Path.Combine(pf, "Netease"), Path.Combine(pf, @"Microvirt\MEmu"), Path.Combine(x86, @"Nox\bin"), Path.Combine(pf, @"TxGameAssistant\ui") })
                pasta(d);
            // nunca varrer uma pasta-raiz (ex.: DisplayIcon apontando para o Windows ou o Program Files)
            var raizes = new HashSet<string>(new[] { pf, x86, Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) }
                .Where(x => !string.IsNullOrEmpty(x)).Select(x => x.TrimEnd('\\')), StringComparer.OrdinalIgnoreCase);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
            var r = new List<string>(diretos);
            foreach (var d in pastas.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (raizes.Contains(d) || Path.GetPathRoot(d).TrimEnd('\\').Equals(d, StringComparison.OrdinalIgnoreCase) || (d + "\\").StartsWith(win, StringComparison.OrdinalIgnoreCase)) continue;
                Descer(d, 5, r); // MuMu 12 novo: ...\nx_device\12.0\shell\MuMuNxDevice.exe
            }
            return r.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static readonly Regex NAO_JOGO = new Regex(@"(?i)unins|setup|install|redist|dxsetup|crash(report|handler|pad|sender|mon|dump)|bugreport|reporter|errorreport|easyanticheat|beservice|battleye|prereq|dotnet|vc_|ue4prereq|cefprocess|cefsubprocess|start_protected_game|webhelper|update|patcher|^patch|7z|cleanup|touchup|quicksfv|bugsplat|sentry|elevate");
        // "crash" e "patch" soltos tiravam jogos de verdade (Crash Bandicoot, Crashday, Dispatch)

        // os .exe de cada pasta de jogo (sem instaladores, relatórios de erro e anti-cheat)
        public static List<string> Executaveis(Analise an, string id = null)
        {
            var r = new List<string>(); var vistas = new List<string>();
            foreach (var p in Pastas(an).Concat(PastasOutras()).Distinct(StringComparer.OrdinalIgnoreCase)) { var e = ExesDe(p); if (e.Count > 0) vistas.Add(p); r.AddRange(e); }
            GuardarVistas(id, vistas); // cada item tem a sua lista: ligar um não esconde o jogo novo do outro
            r.AddRange(Avulsos());
            return r.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // pasta por pasta: uma subpasta sem permissão (comum no XboxGames) ou caminho longo não derruba o jogo inteiro
        static List<string> ExesDe(string p)
        {
            var r = new List<string>();
            Action<string, int> descer = null;
            descer = (d, nivel) =>
            {
                if (r.Count >= 30) return;
                try { foreach (var x in Directory.EnumerateFiles(d, "*.exe")) { if (r.Count >= 30) return; try { if (!NAO_JOGO.IsMatch(Path.GetFileName(x)) && new FileInfo(x).Length > 200 * 1024) r.Add(x); } catch { } } } catch { }
                if (nivel >= 5) return;
                try { foreach (var s in Directory.EnumerateDirectories(d)) descer(s, nivel + 1); } catch { }
            };
            descer(p, 1);
            return r;
        }

        // Guardião (a cada logon): jogo ou emulador instalado depois de ligar "Jogos na placa de vídeo dedicada" ou "Jogos sem Power Throttling"
        // entra também, sem precisar ligar de novo. O Roblox muda de pasta a cada atualização e perdia a placa dedicada.
        // Só percorre as pastas de jogo que ainda não viu (no HD do PC fraco, varrer tudo a cada logon pesaria).
        // pastas de jogo já percorridas (só as que tinham .exe: download pela metade é visto de novo depois)
        // pastas de jogo já percorridas, uma lista por item (só as que tinham .exe: download pela metade é visto de novo depois)
        static string ArqVistas(string id) { return Path.Combine(Core.Base, "guardiao_pastas_" + id + ".txt"); }
        static HashSet<string> LerVistas(string id)
        {
            var v = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try { if (File.Exists(ArqVistas(id))) foreach (var l in File.ReadAllLines(ArqVistas(id), Encoding.UTF8)) if (l.Trim() != "") v.Add(l.Trim()); } catch { }
            return v;
        }
        static void GuardarVistas(string id, IEnumerable<string> novas)
        {
            if (Core.Simular || id == null) return;
            try { var v = LerVistas(id); int antes = v.Count; foreach (var p in novas) v.Add(p); if (v.Count != antes) File.WriteAllLines(ArqVistas(id), v.ToArray(), Encoding.UTF8); else if (File.Exists(ArqVistas(id))) File.SetLastWriteTimeUtc(ArqVistas(id), DateTime.UtcNow); } catch { }
        }

        // o jogo terminou de baixar ou mudou de .exe depois da última olhada
        static bool Mexida(string pasta, string id) { try { return Directory.GetLastWriteTimeUtc(pasta) > File.GetLastWriteTimeUtc(ArqVistas(id)); } catch { return false; } }

        [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr h, uint c);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        internal const string MUTEX_BACKUP = @"Global\OtimizadorGabriel_Backup";

        internal static int NovosNoLogon()
        {
            var est = Core.CarregarEstado(); // o que está ligado de verdade (o item pode estar ligado sem nenhum jogo ainda)
            bool gpu = est.Ativos.Contains("jogosgpu"), thr = est.Ativos.Contains("throttlingjogos");
            if (!gpu && !thr) return 0;
            // 1) varredura sem segurar nada, em modo de fundo (no HD do PC fraco o logon não pode travar)
            var vg = LerVistas("jogosgpu"); var vt = LerVistas("throttlingjogos");
            var porPasta = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase); List<string> avulsos;
            try { SetPriorityClass(GetCurrentProcess(), 0x00100000); } catch { }
            try
            {
                var a = new Analise();
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) a.SteamPath = k == null ? null : k.GetValue("SteamPath") as string; } catch { }
                foreach (var p in Pastas(a).Concat(PastasOutras()).Distinct(StringComparer.OrdinalIgnoreCase).Where(p => (gpu && (!vg.Contains(p) || Mexida(p, "jogosgpu"))) || (thr && (!vt.Contains(p) || Mexida(p, "throttlingjogos")))))
                { var e = ExesDe(p); if (e.Count > 0) porPasta[p] = e; }
                avulsos = Avulsos().ToList();
            }
            finally { try { SetPriorityClass(GetCurrentProcess(), 0x00200000); } catch { } }
            // 2) só a gravação fica dentro do mutex do backup, que a janela espera antes de ler; com a janela aberta fica para o próximo logon
            using (var mb = new System.Threading.Mutex(false, MUTEX_BACKUP))
            {
                bool tem = false;
                try
                {
                    try { tem = mb.WaitOne(5000); } catch (System.Threading.AbandonedMutexException) { tem = true; }
                    if (!tem) return 0;
                    System.Threading.Mutex jan;
                    if (System.Threading.Mutex.TryOpenExisting(@"Global\OtimizadorGabriel_Janela", out jan)) { jan.Dispose(); Core.Log("guardião: app aberto, jogos novos ficam para o próximo logon"); return 0; }
                    // a varredura pode ter levado minutos: a pessoa pode ter desligado um dos itens nesse meio tempo
                    var est2 = Core.CarregarEstado(); gpu &= est2.Ativos.Contains("jogosgpu"); thr &= est2.Ativos.Contains("throttlingjogos");
                    if (!gpu && !thr) return 0;
                    Core.CarregarBackup(); // o que está no disco agora
                    int n = 0;
                    if (gpu) n += Marcar("jogosgpu", porPasta, avulsos);
                    if (thr) n += Marcar("throttlingjogos", porPasta, avulsos);
                    return n;
                }
                finally { if (tem) mb.ReleaseMutex(); }
            }
        }

        static int Marcar(string id, IEnumerable<KeyValuePair<string, List<string>>> pastas, List<string> avulsos)
        {
            var lista = pastas.ToList(); int n = 0;
            const string K = @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences";
            foreach (var e in lista.SelectMany(x => x.Value).Concat(avulsos).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (id == "jogosgpu")
                {
                    // só conta se já é do jogosgpu: se for só do "jogo específico", entra junto (Tambem), para não sair da placa quando ele for desligado
                    if (Core.Backup.Any(m => m.Tipo == "reg" && m.Alvo == K && string.Equals(m.Nome, e, StringComparison.OrdinalIgnoreCase) && (m.Item == id || (m.Tambem != null && m.Tambem.Contains(id))))) continue;
                    UmNaDedicada(id, e); n++; Core.Log("guardião: na placa dedicada: " + e);
                }
                else
                {
                    string cmd = "/powerthrottling disable /path \"" + e + "\"";
                    if (Core.Backup.Any(m => m.Item == id && string.Equals(m.Depois, cmd, StringComparison.OrdinalIgnoreCase))) continue;
                    if (SemThrottling(id, e)) n++;
                }
            }
            GuardarVistas(id, lista.Select(x => x.Key));
            if (id == "jogosgpu")
                foreach (var e in IdentidadesStore().Where(e => !Core.Backup.Any(m => m.Tipo == "reg" && m.Alvo == K && string.Equals(m.Nome, e, StringComparison.OrdinalIgnoreCase) && (m.Item == id || (m.Tambem != null && m.Tambem.Contains(id))))))
                { UmNaDedicada(id, e); n++; Core.Log("guardião: na placa dedicada: " + e); }
            return n;
        }

        // um .exe em "Alto desempenho"; mantém o que o Windows já guardou para ele (ex.: SwapEffectUpgradeEnable) e troca só a placa
        internal static void UmNaDedicada(string id, string exe)
        {
            const string K = @"Software\Microsoft\DirectX\UserGpuPreferences";
            string atual = null;
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(K)) if (k != null) atual = k.GetValue(exe) as string;
            string novo = "GpuPreference=2;" + Regex.Replace(atual ?? "", @"GpuPreference=\d+;?", "");
            Core.SetReg(id, "HKCU", K, exe, "String", novo, false);
        }

        // jogo da Microsoft Store/Xbox: as Configurações do Windows guardam a escolha pela identidade do pacote (família!aplicativo), que não muda a cada versão como a pasta
        internal static List<string> IdentidadesStore()
        {
            var r = new List<string>();
            try
            {
                using (var raiz = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\GamingServices\PackageRepository\Root"))
                    if (raiz != null)
                        foreach (var a in raiz.GetSubKeyNames()) try
                        {
                            using (var k = raiz.OpenSubKey(a)) foreach (var b in k.GetSubKeyNames()) using (var p = k.OpenSubKey(b))
                            {
                                string pasta = (Convert.ToString(p.GetValue("Root")) ?? "").Replace(@"\\?\", ""), pacote = Convert.ToString(p.GetValue("Package")) ?? "", man = Path.Combine(pasta, "AppxManifest.xml");
                                var n = Regex.Match(pacote, @"^([\w.-]+?)_[\d.]+_[^_]*_[^_]*_(\w{13})$");
                                if (pasta != "" && n.Success && File.Exists(man)) r.AddRange(DoManifesto(File.ReadAllText(man, Encoding.UTF8), n.Groups[1].Value + "_" + n.Groups[2].Value));
                            }
                        }
                        catch { } // pacote pela metade ou sem permissão de leitura: os outros seguem
            }
            catch { }
            return r.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        internal static IEnumerable<string> DoManifesto(string xml, string familia)
        { return Regex.Matches(xml, "<Application\\s[^>]*?\\bId=\"([\\w.]+)\"").Cast<Match>().Select(m => familia + "!" + m.Groups[1].Value); }

        // Configurações > Sistema > Tela > Gráficos: "Alto desempenho" (a placa dedicada) para cada jogo
        public static void PlacaDedicada(string id, Analise an)
        {
            var exes = Executaveis(an, id);
            if (exes.Count == 0 && IdentidadesStore().Count == 0) { Core.Log("   nenhum jogo encontrado; instale os jogos e ative de novo"); return; }
            foreach (var e in exes.Concat(IdentidadesStore())) UmNaDedicada(id, e);
            Core.Log("   " + exes.Count + (exes.Count == 1 ? " executável" : " executáveis") + " na placa dedicada (" + Pastas(an).Count + (Pastas(an).Count == 1 ? " jogo" : " jogos") + " de loja, mais avulsos e emuladores)");
        }

        public static void SemThrottlingNosJogos(string id, Analise an)
        {
            var exes = Executaveis(an, id);
            if (exes.Count == 0) { Core.Log("   nenhum jogo nem emulador encontrado; instale e ative de novo"); return; }
            foreach (var e in exes) SemThrottling(id, e);
        }
        // Jogo instalado pela Xbox ou pela Loja: o Windows tranca a pasta dele e recusa este ajuste em alguns. Não é defeito, e o cartão não fica "em parte" por isso
        static bool SemThrottling(string id, string e)
        {
            int antes = Core.Negados;
            Core.Comando(id, "powercfg.exe", "/powerthrottling disable /path \"" + e + "\"", "/powerthrottling reset /path \"" + e + "\"", "sem Power Throttling: " + e); // caminho inteiro: há vários javaw.exe, e o Roblox muda de pasta a cada versão
            if (Core.Negados > antes && Regex.IsMatch(e, @"(?i)\\(XboxGames|WindowsApps)\\")) { Core.Negados = antes; Core.Log("   é um jogo da Loja da Microsoft, e o Windows não deixa mudar isto nele: fica como está"); return false; }
            return true;
        }

        // ---------------------------------------------------------------- "Modo de energia" do Windows 11 (notebook)
        [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
        public const string MELHOR_DESEMPENHO = "ded574b5-45a0-4f42-8737-46345c09c238";

        static string Overlay(string guid)
        {
            string ps = "Add-Type -Namespace OG -Name P -MemberDefinition '[DllImport(\"powrprof.dll\")] public static extern uint PowerSetActiveOverlayScheme(Guid g);'; exit [OG.P]::PowerSetActiveOverlayScheme([Guid]'" + guid + "')";
            return "-NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
        }

        // o Windows guarda um modo para a tomada e outro para a bateria, e só troca o do momento
        internal static bool NaBateria() { try { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline; } catch { return false; } }
        internal const string MODO_NOME = "modo de energia do Windows em 'Melhor desempenho'";

        public static void ModoEnergia(string id, Analise an)
        {
            if (!Core.Simular && NaBateria()) throw new Exception("ligue o notebook na tomada e tente de novo: o Windows guarda um modo para a tomada e outro para a bateria");
            Guid atual = Guid.Empty;
            try { PowerGetEffectiveOverlayScheme(out atual); } catch { }
            if (atual.ToString() == MELHOR_DESEMPENHO) { Core.Log("   = o modo de energia já está em 'Melhor desempenho'"); return; }
            const string D = MODO_NOME;
            bool tinha = Core.Find("comando", "powershell.exe", D) != null;
            Core.Comando(id, "powershell.exe", Overlay(MELHOR_DESEMPENHO), Overlay(atual.ToString()), D);
            if (Core.Simular) return;
            Guid depois = Guid.Empty;
            try { PowerGetEffectiveOverlayScheme(out depois); } catch { }
            if (depois.ToString() != MELHOR_DESEMPENHO)
            {
                // nada mudou: tira o registro para o item não aparecer ligado
                var m = Core.Find("comando", "powershell.exe", D);
                if (!tinha && m != null) { Core.Backup.Remove(m); Core.SalvarBackup(); }
                throw new Exception("o Windows não aceitou o modo 'Melhor desempenho' com o plano de energia ativo; nada mudou");
            }
        }
    }
}
