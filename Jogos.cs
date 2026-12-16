// Jogos instalados (Steam, Epic, Riot) e os ajustes que valem por jogo: placa de vídeo dedicada (notebook / PC com duas
// placas) e Power Throttling desligado só nos jogos (no notebook, onde o desligamento global gasta bateria).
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
                    if (Directory.Exists(c)) r.AddRange(Directory.GetDirectories(c).Where(d => !Regex.IsMatch(Path.GetFileName(d), "(?i)^Steamworks Shared$|^SteamVR$|Redistributable")));
                }
            }
            catch (Exception e) { Core.Log("   aviso: Steam: " + e.Message); }
            try
            {
                string man = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
                var js = new JavaScriptSerializer();
                if (Directory.Exists(man))
                    foreach (var f in Directory.GetFiles(man, "*.item"))
                        try { var d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); object p; if (d.TryGetValue("InstallLocation", out p) && p != null) r.Add(p.ToString()); } catch { }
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

        public static List<string> PastasRiot()
        {
            var r = new List<string>();
            try
            {
                string riot = @"C:\ProgramData\Riot Games\Metadata";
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
            return r;
        }

        static readonly Regex NAO_JOGO = new Regex(@"(?i)unins|setup|install|redist|dxsetup|crash|report|easyanticheat|beservice|battleye|prereq|dotnet|vc_|ue4prereq|cefprocess|webhelper|update|patch|7z|cleanup|touchup|quicksfv|bugsplat|sentry|elevate");

        // os .exe de cada pasta de jogo (sem instaladores, relatórios de erro e anti-cheat)
        public static List<string> Executaveis(Analise an)
        {
            var r = new List<string>();
            foreach (var p in Pastas(an))
            {
                try
                {
                    var exes = Directory.EnumerateFiles(p, "*.exe", SearchOption.AllDirectories)
                        .Where(x => x.Substring(p.Length).Count(ch => ch == '\\') <= 5 && !NAO_JOGO.IsMatch(Path.GetFileName(x)) && new FileInfo(x).Length > 200 * 1024)
                        .Take(30);
                    r.AddRange(exes);
                }
                catch { }
            }
            r.AddRange(Avulsos());
            return r.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // Configurações > Sistema > Tela > Gráficos: "Alto desempenho" (a placa dedicada) para cada jogo
        public static void PlacaDedicada(string id, Analise an)
        {
            var exes = Executaveis(an);
            if (exes.Count == 0) { Core.Log("   nenhum jogo encontrado; instale os jogos e ative de novo"); return; }
            const string K = @"Software\Microsoft\DirectX\UserGpuPreferences";
            foreach (var e in exes)
            {
                string atual = null;
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(K)) if (k != null) atual = k.GetValue(e) as string;
                // mantém o que o Windows já guardou para o jogo (ex.: SwapEffectUpgradeEnable) e troca só a placa
                string novo = Regex.Replace(atual ?? "", @"GpuPreference=\d+;?", "");
                novo = "GpuPreference=2;" + novo;
                Core.SetReg(id, "HKCU", K, e, "String", novo, false);
            }
            Core.Log("   " + exes.Count + " executável(is) de " + Pastas(an).Count + " jogo(s) na placa dedicada");
        }

        public static void SemThrottlingNosJogos(string id, Analise an)
        {
            var exes = Executaveis(an);
            if (exes.Count == 0) { Core.Log("   nenhum jogo da Steam, Epic ou Riot encontrado; instale os jogos e ative de novo"); return; }
            foreach (var e in exes)
                Core.Comando(id, "powercfg.exe", "/powerthrottling disable /path \"" + e + "\"", "/powerthrottling reset /path \"" + e + "\"", "sem Power Throttling: " + e); // caminho inteiro: há vários javaw.exe, e o Roblox muda de pasta a cada versão
        }

        // ---------------------------------------------------------------- "Modo de energia" do Windows 11 (notebook)
        [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
        public const string MELHOR_DESEMPENHO = "ded574b5-45a0-4f42-8737-46345c09c238";

        static string Overlay(string guid)
        {
            string ps = "Add-Type -Namespace OG -Name P -MemberDefinition '[DllImport(\"powrprof.dll\")] public static extern uint PowerSetActiveOverlayScheme(Guid g);'; exit [OG.P]::PowerSetActiveOverlayScheme([Guid]'" + guid + "')";
            return "-NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
        }

        public static void ModoEnergia(string id, Analise an)
        {
            Guid atual = Guid.Empty;
            try { PowerGetEffectiveOverlayScheme(out atual); } catch { }
            if (atual.ToString() == MELHOR_DESEMPENHO) { Core.Log("   = o modo de energia já está em 'Melhor desempenho'"); return; }
            Core.Comando(id, "powershell.exe", Overlay(MELHOR_DESEMPENHO), Overlay(atual.ToString()), "modo de energia do Windows em 'Melhor desempenho'");
        }
    }
}
