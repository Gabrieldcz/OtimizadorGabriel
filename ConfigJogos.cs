// Configs de desempenho dentro dos jogos: só nos arquivos que o próprio jogo grava pelo menu de opções
// (nada de executável, .pak ou .dll), só com o jogo fechado, só trocando chaves que já existem, com o original guardado.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace REIOtimizador
{
    public static class ConfigJogos
    {
        // ---- trocas de valor (só se a chave já existe no arquivo)
        static string Ini(string s, string chave, string valor)
        { return Regex.Replace(s, @"(?im)^(" + Regex.Escape(chave) + @")=[^\r\n]*", m => m.Groups[1].Value + "=" + valor); }
        static string Kv(string s, string chave, string valor) // formato Source/Respawn: "chave"   "valor"
        { return Regex.Replace(s, "(\"" + Regex.Escape(chave) + "\"\\s+\")[^\"]*(\")", m => m.Groups[1].Value + valor + m.Groups[2].Value); }
        static string Dois(string s, string chave, string valor) // formato Minecraft: chave:valor
        { return Regex.Replace(s, @"(?m)^(" + Regex.Escape(chave) + @"):[^\r\n]*", m => m.Groups[1].Value + ":" + valor); }
        static string Xml(string s, string tag, string valor) // formato GTA V: <Tag value="x" />
        { return Regex.Replace(s, "(<" + Regex.Escape(tag) + "\\s+value=\")[^\"]*(\")", m => m.Groups[1].Value + valor + m.Groups[2].Value); }
        static string Teto(string s, string chave, int max) // Minecraft: só baixa se estiver acima
        {
            return Regex.Replace(s, @"(?m)^(" + Regex.Escape(chave) + @"):(\d+)", m => { int v = int.Parse(m.Groups[2].Value); return m.Groups[1].Value + ":" + Math.Min(v, max); });
        }

        // LoL: o game.cfg (chave=valor) é regravado pelo PersistedSettings.json ("name": chave, "value": valor); precisa mudar nos dois
        static string Lol(string s, string chave, Func<int, int> novo)
        {
            MatchEvaluator t = m => m.Groups[1].Value + novo(int.Parse(m.Groups[2].Value));
            s = Regex.Replace(s, @"(?m)^(" + chave + @"=)(\d{1,4})(?=\s*$)", t);
            return Regex.Replace(s, "(\"name\"\\s*:\\s*\"" + chave + "\"\\s*,\\s*\"value\"\\s*:\\s*\")(\\d{1,4})(?=\")", t);
        }
        static IEnumerable<string> ArquivosLol(Analise an)
        {
            return Jogos.Pastas(an).Where(p => Path.GetFileName(p.TrimEnd('\\', '/')).Equals("League of Legends", StringComparison.OrdinalIgnoreCase)).SelectMany(p => new[] { Path.Combine(p, @"Config\game.cfg"), Path.Combine(p, @"Config\PersistedSettings.json") });
        }
        static readonly string[] PROC_LOL = { "League of Legends", "LeagueClient", "LeagueClientUx" };

        static string Docs { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } }
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }

        class Jogo { public string Nome; public string[] Processos; public Func<IEnumerable<string>> Arquivos; public Func<string, string> Trocar; }

        static List<Jogo> Lista(Analise an)
        {
            return new List<Jogo> {
                new Jogo { Nome = "Fortnite", Processos = new[] { "FortniteClient-Win64-Shipping", "FortniteLauncher" },
                    Arquivos = () => new[] { Path.Combine(Local, @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini") },
                    Trocar = s => {
                        // modo Desempenho (o que os profissionais usam): DX11 com nível de recursos móvel
                        s = Ini(s, "PreferredRHI", "dx11"); s = Ini(s, "PreferredFeatureLevel", "es31");
                        s = Ini(s, "bUseVSync", "False"); s = Ini(s, "bMotionBlur", "False");
                        foreach (var k in new[] { "sg.ShadowQuality", "sg.PostProcessQuality", "sg.EffectsQuality", "sg.FoliageQuality", "sg.GlobalIlluminationQuality", "sg.ReflectionQuality" }) s = Ini(s, k, "0");
                        return s; } },
                new Jogo { Nome = "Apex Legends", Processos = new[] { "r5apex", "r5apex_dx12" },
                    Arquivos = () => new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Saved Games\Respawn\Apex\local\videoconfig.txt") },
                    Trocar = s => {
                        foreach (var k in new[] { "setting.mat_vsync_mode", "setting.dvs_enable", "setting.ssao_enabled", "setting.csm_enabled", "setting.shadow_enable", "setting.volumetric_lighting", "setting.r_decals", "setting.mat_depthfeather_enable", "setting.particle_cpu_level" }) s = Kv(s, k, "0");
                        return Kv(s, "setting.mat_forceaniso", "4"); } },
                new Jogo { Nome = "Minecraft Java", Processos = new[] { "javaw", "Minecraft" },
                    Arquivos = () => new[] { Path.Combine(Roaming, @".minecraft\options.txt") },
                    Trocar = s => {
                        s = Dois(s, "enableVsync", "false"); s = Dois(s, "maxFps", "260"); s = Dois(s, "graphicsMode", "0"); s = Dois(s, "particles", "2");
                        s = Dois(s, "entityShadows", "false"); s = Dois(s, "ao", "false"); s = Dois(s, "biomeBlendRadius", "0");
                        s = Teto(s, "renderDistance", 12); return Teto(s, "simulationDistance", 8); } },
                new Jogo { Nome = "GTA V", Processos = new[] { "GTA5", "GTA5_Enhanced", "PlayGTAV" },
                    Arquivos = () => new[] { Path.Combine(Docs, @"Rockstar Games\GTA V\settings.xml"), Path.Combine(Docs, @"Rockstar Games\GTAV Enhanced\settings.xml") },
                    Trocar = s => {
                        foreach (var k in new[] { "GrassQuality", "MSAA", "PostFX", "SSAO", "Tessellation" }) s = Xml(s, k, "0");
                        s = Xml(s, "MotionBlurStrength", "0.000000"); return Xml(s, "AnisotropicFiltering", "16"); } },
                new Jogo { Nome = "League of Legends", Processos = PROC_LOL, Arquivos = () => ArquivosLol(an),
                    Trocar = s => { // sombra desligada, efeitos no baixo, personagem e cenário até o médio
                        foreach (var k in new[] { "ShadowQuality", "ShadowsEnabled", "EnableGrassSwaying", "CharacterInking", "WaitForVerticalSync" }) s = Lol(s, k, v => 0);
                        s = Lol(s, "EffectsQuality", v => Math.Min(v, 1)); s = Lol(s, "CharacterQuality", v => Math.Min(v, 2)); return Lol(s, "EnvironmentQuality", v => Math.Min(v, 2)); } },
                new Jogo { Nome = "Rocket League", Processos = new[] { "RocketLeague" },
                    Arquivos = () => new[] { Path.Combine(Docs, @"My Games\Rocket League\TAGame\Config\TASystemSettings.ini") },
                    Trocar = s => { foreach (var k in new[] { "MotionBlur", "DepthOfField", "Bloom", "LensFlares", "LightShafts", "Distortion", "AmbientOcclusion", "UseVsync" }) s = Ini(s, k, "False"); return s; } },
                new Jogo { Nome = "Marvel Rivals", Processos = new[] { "Marvel-Win64-Shipping", "MarvelRivals_Launcher" },
                    Arquivos = () => new[] { Path.Combine(Local, @"Marvel\Saved\Config\Windows\GameUserSettings.ini") },
                    Trocar = s => {
                        foreach (var k in new[] { "sg.GlobalIlluminationQuality", "sg.ShadowQuality", "sg.ReflectionQuality", "sg.EffectsQuality", "sg.PostProcessQuality" }) s = Ini(s, k, "0");
                        return Ini(s, "bUseVSync", "False"); } },
                new Jogo { Nome = "Deadlock", Processos = new[] { "deadlock" },
                    Arquivos = () => Jogos.Pastas(an).Where(p => Path.GetFileName(p).Equals("Deadlock", StringComparison.OrdinalIgnoreCase)).Select(p => Path.Combine(p, @"game\citadel\cfg\video.txt")),
                    Trocar = s => { foreach (var k in new[] { "setting.r_citadel_motion_blur", "r_citadel_motion_blur", "setting.r_depth_of_field", "r_depth_of_field" }) s = Kv(s, k, "0"); return s; } },
            };
        }

        // CS2: só a imagem; resolução, tela cheia, V-Sync e Reflex ficam como a pessoa deixou.
        // Medido em 16/12/2026 com a placa presa em 600 MHz, 1080p, 3 rodadas: médio 193 FPS, leve 268, leve com CMAA2 273 (1% low de 90 para 119). O FSR não se separou do ruído: fica fora.
        static readonly string[][] CS2 = { new[] { "shaderquality", "0" }, new[] { "r_texturefilteringquality", "1" }, new[] { "msaa_samples", "0" }, new[] { "r_csgo_cmaa_enable", "1" },
            new[] { "videocfg_shadow_quality", "0" }, new[] { "videocfg_texture_detail", "0" }, new[] { "videocfg_particle_detail", "0" }, new[] { "videocfg_ao_detail", "0" }, new[] { "videocfg_hdr_detail", "3" } };
        static List<Jogo> Cs2(Analise an)
        {
            return new List<Jogo> { new Jogo { Nome = "CS2", Processos = new[] { "cs2" },
                Arquivos = () => { string u = Path.Combine((an.SteamPath ?? "").Replace('/', '\\'), "userdata"); return string.IsNullOrEmpty(an.SteamPath) || !Directory.Exists(u) ? new string[0] : Directory.GetDirectories(u).Select(d => Path.Combine(d, @"730\local\cfg\cs2_video.txt")).ToArray(); },
                Trocar = s => { foreach (var k in CS2) s = Kv(s, "setting." + k[0], k[1]); return s; } } };
        }
        public static void Cs2Leve(string id, Analise an) { Aplicar(id, an, Cs2(an)); }

        // Medido em 16/12/2026, placa presa em 600 MHz, imagem leve, 3 rodadas: 1080p 266 FPS (1% low 109), 1600x900 303 (119), 1280x960 339 (132).
        static string Valor(string s, string chave) { var m = Regex.Match(s, "\"" + Regex.Escape(chave) + "\"\\s+\"([^\"]*)\""); return m.Success ? m.Groups[1].Value : null; }
        static string Res960(string s)
        {
            int l, a;
            if (!int.TryParse(Valor(s, "setting.defaultres"), out l) || !int.TryParse(Valor(s, "setting.defaultresheight"), out a) || l * a <= 1280 * 960) return s; // já é leve
            if (Valor(s, "setting.fullscreen") != "1") { Core.Log("   CS2: o jogo está em janela; a resolução menor só ajuda em tela cheia. Mude em Vídeo > Modo de exibição e ative de novo"); return s; }
            return Kv(Kv(Kv(s, "setting.defaultres", "1280"), "setting.defaultresheight", "960"), "setting.aspectratiomode", "0"); // 0 = 4:3
        }
        static List<Jogo> Cs2Res(Analise an) { return Cs2(an).Select(j => new Jogo { Nome = j.Nome, Processos = j.Processos, Arquivos = j.Arquivos, Trocar = Res960 }).ToList(); }
        public static void Cs2Resolucao(string id, Analise an) { Aplicar(id, an, Cs2Res(an)); }

        // Duas otimizações no mesmo arquivo de jogo e uma delas foi desligada: volta o original e refaz só as que continuam ligadas.
        public static bool Refazer(Mudanca m)
        {
            if (string.IsNullOrEmpty(m.Antes) || !File.Exists(m.Antes)) return false;
            var donas = new List<string> { m.Item }; if (m.Tambem != null) donas.AddRange(m.Tambem);
            string s; Encoding enc;
            using (var sr = new StreamReader(m.Antes, new UTF8Encoding(false), true)) { s = sr.ReadToEnd(); enc = sr.CurrentEncoding; }
            foreach (var id in donas.Distinct())
            {
                var l = id == "configjogos" ? Lista(Otim.An) : id == "cs2leve" ? Cs2(Otim.An) : id == "cs2res" ? Cs2Res(Otim.An) : id == "fpslivre" ? Destravar(Otim.An) : null;
                var j = l == null ? null : l.FirstOrDefault(x => x.Arquivos().Any(f => string.Equals(f, m.Alvo, StringComparison.OrdinalIgnoreCase)));
                if (j == null) return false;
                if (j.Processos.Any(p => Process.GetProcessesByName(p).Length > 0)) { Core.Log("   " + j.Nome + " está aberto: feche o jogo e tente de novo"); return false; }
                s = j.Trocar(s);
            }
            File.WriteAllText(m.Alvo, s, enc);
            Core.Log("   " + m.Nome + ": voltou só a parte desta; continua valendo " + string.Join(" e ", donas.Distinct()));
            return true;
        }

        public static void Aplicar(string id, Analise an) { Aplicar(id, an, Lista(an)); }

        // FPS destravado: tira só o V-Sync e o teto de FPS gravados pelo próprio jogo; qualidade, resolução e controles não mudam.
        // Unreal: FrameRateLimit 0 = sem limite (vale para qualquer jogo que use o arquivo padrão da engine).
        static string SemTetoUnreal(string s)
        {
            s = Regex.Replace(s, @"(?im)^(FrameRateLimit)=(\d+(?:\.\d+)?)[ \t]*(?=\r?$)", m => double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) > 0 ? m.Groups[1].Value + "=0.000000" : m.Value);
            return Ini(Ini(s, "bUseVSync", "False"), "bFrameRateUncapped", "True");
        }
        static IEnumerable<string> ArquivosUnreal(string pasta)
        {
            foreach (var w in new[] { "Windows", "WindowsClient", "WindowsNoEditor", "WinGDK" }) yield return Path.Combine(pasta, @"Saved\Config\" + w + @"\GameUserSettings.ini");
        }
        static List<Jogo> Destravar(Analise an)
        {
            var l = Unreal(SemTetoUnreal);
            // Roblox: sai de fábrica em 60 (-1); 240 é o máximo que ele aceita
            l.Add(new Jogo { Nome = "Roblox", Processos = new[] { "RobloxPlayerBeta" }, Arquivos = () => new[] { Path.Combine(Local, @"Roblox\GlobalBasicSettings_13.xml") },
                Trocar = s => Regex.Replace(s, "(<int name=\"FramerateCap\">)(-?\\d+)(</int>)", m => int.Parse(m.Groups[2].Value) < 240 ? m.Groups[1].Value + "240" + m.Groups[3].Value : m.Value) });
            l.Add(new Jogo { Nome = "Minecraft Java", Processos = new[] { "javaw" }, Arquivos = () => new[] { Path.Combine(Roaming, @".minecraft\options.txt") },
                Trocar = s => Dois(Dois(s, "enableVsync", "false"), "maxFps", "260") }); // 260 = ilimitado no menu do jogo
            l.Add(new Jogo { Nome = "Minecraft Bedrock", Processos = new[] { "Minecraft.Windows" }, Arquivos = () => {
                    var r = new List<string> { Path.Combine(Local, @"Packages\Microsoft.MinecraftUWP_8wekyb3d8bbwe\LocalState\games\com.mojang\minecraftpe\options.txt") };
                    string u = Path.Combine(Roaming, @"Minecraft Bedrock\Users");
                    if (Directory.Exists(u)) r.AddRange(Directory.GetDirectories(u).Select(x => Path.Combine(x, @"games\com.mojang\minecraftpe\options.txt")));
                    return r; },
                Trocar = s => Regex.Replace(Dois(s, "gfx_vsync", "0"), @"(?m)^(gfx_max_framerate):([1-9]\d*)", m => m.Groups[1].Value + ":250") });
            l.AddRange(Cs2(an).Select(j => new Jogo { Nome = j.Nome, Processos = j.Processos, Arquivos = j.Arquivos, Trocar = s => Kv(s, "setting.mat_vsync", "0") }));
            foreach (var j in Lista(an))
            {
                if (j.Nome == "Apex Legends") j.Trocar = s => Kv(s, "setting.mat_vsync_mode", "0");
                else if (j.Nome == "GTA V") j.Trocar = s => Xml(s, "VSync", "0");
                else if (j.Nome == "League of Legends") j.Trocar = s => Lol(Lol(s, "WaitForVerticalSync", v => 0), "FrameCapType", v => v >= 3 && v <= 9 ? 10 : v); // 3 a 9 = 25 a 200 FPS, 2 = 240, 10 = sem limite
                else if (j.Nome == "Rocket League") j.Trocar = s => Ini(s, "UseVsync", "False");
                else continue;
                l.Add(j);
            }
            return l;
        }
        static List<Jogo> Unreal(Func<string, string> trocar)
        {
            var l = new List<Jogo>();
            string[] pastas = new string[0]; try { pastas = Directory.GetDirectories(Local); } catch { }
            foreach (var p0 in pastas)
            {
                string p = p0, nome = Path.GetFileName(p);
                try { if (!ArquivosUnreal(p).Any(File.Exists)) continue; } catch { continue; }
                string raiz = nome.Replace(" ", ""); if (raiz == "FortniteGame") raiz = "FortniteClient";
                var abertos = Process.GetProcesses().Select(x => x.ProcessName).Where(n => n.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)).ToArray();
                l.Add(new Jogo { Nome = nome, Processos = abertos, Arquivos = () => ArquivosUnreal(p), Trocar = trocar });
            }
            return l;
        }

        public static void FpsLivre(string id, Analise an) { Aplicar(id, an, Destravar(an)); }
        static void Aplicar(string id, Analise an, List<Jogo> jogos)
        {
            int feitos = 0;
            foreach (var j in jogos)
                foreach (var f in j.Arquivos().Where(File.Exists))
                {
                    if (j.Processos.Any(p => Process.GetProcessesByName(p).Length > 0)) { Core.Log("   " + j.Nome + " está aberto: feche o jogo e ative de novo (ele regrava o arquivo ao sair)"); continue; }
                    if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) { Core.Log("   " + j.Nome + ": o arquivo está como somente leitura (alguém travou de propósito); não mexi"); continue; }
                    string antes; Encoding enc; // grava na mesma codificação: jogos em Unreal usam UTF-16 às vezes
                    using (var sr = new StreamReader(f, new UTF8Encoding(false), true)) { antes = sr.ReadToEnd(); enc = sr.CurrentEncoding; }
                    string depois = j.Trocar(antes);
                    if (depois == antes) { Core.Log("   = " + j.Nome + ": já está com a config de desempenho"); continue; }
                    string bk = Path.Combine(Core.Base, "jogos-original", Regex.Replace(j.Nome, @"\W", "") + "_" + Math.Abs(f.ToLowerInvariant().GetHashCode()) + Path.GetExtension(f));
                    bool pendente = Core.Backup.Any(m => m.Tipo == "arquivo" && m.Alvo == f);
                    if (!Core.Simular && (!pendente || !File.Exists(bk)))
                        try { Directory.CreateDirectory(Path.GetDirectoryName(bk)); File.Copy(f, bk, true); }
                        catch (Exception e) { Core.Log("   " + j.Nome + ": não deu para guardar o original (" + e.Message + "); pulado"); continue; }
                    Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = f, Nome = "jogo:" + j.Nome, Antes = bk, Existia = true });
                    if (Core.Simular) { Core.Log("   [simulação] " + j.Nome + ": config de desempenho em " + f); feitos++; continue; }
                    File.WriteAllText(f, depois, enc);
                    Core.Log("   " + j.Nome + ": config de desempenho aplicada (original guardado)"); feitos++;
                }
            if (feitos == 0) Core.Log("   nenhum dos jogos suportados tem config para mudar neste PC (o arquivo aparece depois de abrir o jogo uma vez)");
            if (id != "configjogos") return;
            // aviso: mods no GTA V (ASI, scripts) dão ban no GTA Online
            foreach (var p in Jogos.Pastas(an).Where(p => Regex.IsMatch(Path.GetFileName(p), "(?i)^Grand Theft Auto V")))
                if (File.Exists(Path.Combine(p, "dinput8.dll")) || Directory.GetFiles(p, "*.asi").Length > 0)
                    Core.Log("   ATENÇÃO: o GTA V tem mods (ASI/dinput8). Não entre no GTA Online com eles: dá ban.");
        }
    }
}
