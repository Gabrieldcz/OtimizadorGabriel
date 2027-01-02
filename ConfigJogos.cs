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
        { return Regex.Replace(s, @"(?im)^(" + Regex.Escape(chave) + @")=[^\r\n]*", m => string.Equals(m.Value.TrimEnd(), m.Groups[1].Value + "=" + valor, StringComparison.OrdinalIgnoreCase) ? m.Value : m.Groups[1].Value + "=" + valor); } // "false" e "False" são o mesmo
        static string Aspas(string s, string chave, string valor) // formato Overwatch: Chave = "valor"
        { return Regex.Replace(s, @"(?m)^(" + Regex.Escape(chave) + "\\s*=\\s*\")[^\"]*(\")", m => m.Groups[1].Value + valor + m.Groups[2].Value); }
        static string Kv(string s, string chave, string valor) // formato Source/Respawn: "chave"   "valor"
        { return Regex.Replace(s, "(\"" + Regex.Escape(chave) + "\"\\s+\")[^\"]*(\")", m => m.Groups[1].Value + valor + m.Groups[2].Value); }
        static string TetoKv(string s, string chave, int max) // só baixa
        { return Regex.Replace(s, "(\"" + Regex.Escape(chave) + "\"\\s+\")(\\d{1,6})(?=\")", m => int.Parse(m.Groups[2].Value) > max ? m.Groups[1].Value + max : m.Value); }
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

        static List<Jogo> Lista(Analise an) { return ListaNivel(an, an.Fraco); }
        static List<Jogo> ListaNivel(Analise an, bool fraco)
        {
            var l = new List<Jogo> {
                new Jogo { Nome = "Fortnite", Processos = new[] { "FortniteClient-Win64-Shipping", "FortniteLauncher" },
                    Arquivos = () => new[] { Path.Combine(Local, @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini") },
                    Trocar = s => {
                        // modo Desempenho. O DX11 saiu do menu em 01/04/2026 (v40.10) e o jogo escolhe sozinho o DirectX desse modo: só o nível de recursos é do app
                        s = Ini(s, "PreferredFeatureLevel", "es31");
                        s = Ini(s, "bUseVSync", "False"); s = Ini(s, "bMotionBlur", "False");
                        foreach (var k in new[] { "sg.ShadowQuality", "sg.PostProcessQuality", "sg.EffectsQuality", "sg.FoliageQuality", "sg.GlobalIlluminationQuality", "sg.ReflectionQuality" }) s = Ini(s, k, "0");
                        return s; } },
                new Jogo { Nome = "Apex Legends", Processos = new[] { "r5apex", "r5apex_dx12" },
                    Arquivos = () => new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Saved Games\Respawn\Apex\local\videoconfig.txt") },
                    Trocar = s => {
                        foreach (var k in new[] { "setting.mat_vsync_mode", "setting.ssao_enabled", "setting.ssao_quality", "setting.csm_enabled", "setting.shadow_enable", "setting.volumetric_lighting", "setting.r_decals", "setting.mat_depthfeather_enable", "setting.particle_cpu_level" }) s = Kv(s, k, "0");
                        return TetoKv(s, "setting.mat_forceaniso", fraco ? 1 : 4); } }, // a resolução adaptativa (dvs) fica: é ela que segura o FPS de quem ligou
                new Jogo { Nome = "Minecraft Java", Processos = new[] { "javaw", "Minecraft" },
                    Arquivos = () => new[] { Path.Combine(Roaming, @".minecraft\options.txt") },
                    Trocar = s => {
                        s = Dois(s, "enableVsync", "false"); s = Dois(s, "maxFps", "260"); s = Dois(s, "graphicsMode", "0"); s = Dois(s, "particles", "2");
                        // 1.21.11 em diante: o "Rápido" virou um preset e cada parte tem a sua opção (só muda as que existem no arquivo)
                        s = Dois(s, "graphicsPreset", "\"custom\""); foreach (var k in new[] { "cutoutLeaves", "improvedTransparency", "vignette" }) s = Dois(s, k, "false");
                        s = Regex.Replace(s, "(?m)^(renderClouds:)\"(?:true|fancy)\"", "$1\"fast\"");
                        s = Dois(s, "entityShadows", "false"); s = Dois(s, "ao", "false"); s = Dois(s, "biomeBlendRadius", "0");
                        s = Teto(s, "renderDistance", fraco ? 8 : 12); return Teto(s, "simulationDistance", fraco ? 5 : 8); } },
                new Jogo { Nome = "League of Legends", Processos = PROC_LOL, Arquivos = () => ArquivosLol(an),
                    Trocar = s => { // sombra desligada, efeitos no baixo, personagem e cenário até o médio
                        foreach (var k in new[] { "ShadowQuality", "ShadowsEnabled", "EnableGrassSwaying", "CharacterInking", "WaitForVerticalSync" }) s = Lol(s, k, v => 0);
                        s = Lol(s, "EffectsQuality", v => Math.Min(v, 1)); s = Lol(s, "CharacterQuality", v => Math.Min(v, 2)); return Lol(s, "EnvironmentQuality", v => Math.Min(v, 2)); } },
                new Jogo { Nome = "Rocket League", Processos = new[] { "RocketLeague" },
                    Arquivos = () => new[] { Path.Combine(Docs, @"My Games\Rocket League\TAGame\Config\TASystemSettings.ini") },
                    Trocar = s => { foreach (var k in new[] { "MotionBlur", "DepthOfField", "Bloom", "LensFlares", "bAllowLightShafts", "Distortion", "AmbientOcclusion", "UseVsync" }) s = Ini(s, k, "False"); return s; } },
                new Jogo { Nome = "Deadlock", Processos = new[] { "deadlock" },
                    Arquivos = () => Jogos.Pastas(an).Where(p => Path.GetFileName(p).Equals("Deadlock", StringComparison.OrdinalIgnoreCase)).Select(p => Path.Combine(p, @"game\citadel\cfg\video.txt")).Concat(NaContaSteam(an, @"1422450\local\cfg\video.txt")), // desde setembro de 2026 a config fica na conta da Steam
                    Trocar = s => { foreach (var k in new[] { "setting.r_citadel_motion_blur", "r_citadel_motion_blur", "setting.r_depth_of_field", "r_depth_of_field" }) s = Kv(s, k, "0"); return s; } },
            };
            l.Add(Rdr(s => RdrPerfil(s, fraco)));
            l.AddRange(Caminhao(s => CaminhaoPerfil(s, fraco)));
            l.Add(EaFc(s => EaFcPerfil(s, fraco)));
            l.Add(Dota(an, s => DotaPerfil(s, fraco)));
            l.Add(Siege(s => SiegePerfil(s, fraco)));
            l.Add(Mta(s => MtaPerfil(s, fraco)));
            l.Add(Cyberpunk(s => CyberpunkPerfil(s, fraco)));
            l.Add(Rust(an, s => RustPerfil(s, fraco)));
            l.Add(Assetto(s => AssettoPerfil(s, fraco)));
            l.Add(Zomboid(s => ZomboidPerfil(s, fraco)));
            l.Add(Beam(s => BeamPerfil(s, fraco)));
            l.AddRange(Farming((s, ano) => FarmPerfil(s, fraco)));
            l.AddRange(Assassins(s => AssassinsPerfil(s, fraco)));
            l.Add(new Jogo { Nome = "Skyrim Special Edition", Processos = new[] { "SkyrimSE", "SkyrimSELauncher" }, Trocar = s => SkyrimPerfil(s, fraco),
                Arquivos = () => new[] { "Skyrim Special Edition", "Skyrim Special Edition GOG" }.Select(p => Path.Combine(Docs, @"My Games\" + p + @"\SkyrimPrefs.ini")) });
            l.Add(new Jogo { Nome = "Fallout 4", Processos = new[] { "Fallout4", "Fallout4Launcher" }, Trocar = s => FalloutPerfil(s, fraco), Arquivos = () => new[] { Path.Combine(Docs, @"My Games\Fallout4\Fallout4Prefs.ini") } });
            l.Add(Forza(s => ForzaPerfil(s, fraco)));
            l.Add(WarThunder(an, s => Regex.Replace(Regex.Replace(s, @"(?m)^(\s*motionBlur:b=)yes", "${1}no"), @"(?m)^(\s*ssaa:r=)(?:[2-9]|1\.\d*[1-9])\S*", "${1}1"))); // ssaa acima de 1 desenha o jogo maior que a tela
            l.AddRange(Source1(an, s => Source1Leve(s, fraco)));
            if (fraco)
            {
                l.AddRange(Poe(PoeLeve));
                // Roblox: modo "Desempenho" (0) no lugar de Equilibrado (1) ou Qualidade (2); qualidade manual acima de 3 desce para 3. Automática (0) fica
                l.Add(new Jogo { Nome = "Roblox", Processos = new[] { "RobloxPlayerBeta" }, Arquivos = ArquivosRoblox, Trocar = RobloxLeve });
            }
            return l;
        }

        // CS2: só a imagem; resolução, tela cheia, V-Sync e Reflex ficam como a pessoa deixou.
        // Medido em 16/12/2026 com a placa presa em 600 MHz, 1080p, 3 rodadas: médio 193 FPS, leve 268, leve com CMAA2 273 (1% low de 90 para 119). O FSR e o filtro bilinear não se separaram do ruído: ficam fora. Outra sessão: médio 186 (92), leve 262 (116).
        static readonly string[][] CS2 = { new[] { "shaderquality", "0" }, new[] { "r_texturefilteringquality", "1" }, new[] { "msaa_samples", "0" }, new[] { "r_csgo_cmaa_enable", "1" },
            new[] { "videocfg_shadow_quality", "0" }, new[] { "videocfg_texture_detail", "0" }, new[] { "videocfg_particle_detail", "0" }, new[] { "videocfg_ao_detail", "0" }, new[] { "videocfg_hdr_detail", "3" } };
        // Source antiga (Left 4 Dead 1 e 2, Portal 2, Alien Swarm...): jogo\<mod>\cfg\video.txt, com "VideoConfig" e chaves "setting.mat_*"
        static List<Jogo> Source1(Analise an, Func<string, string> trocar)
        {
            var l = new List<Jogo>();
            foreach (var p in Jogos.Pastas(an))
                try
                {
                    var arqs = Directory.GetDirectories(p).Select(d => Path.Combine(d, @"cfg\video.txt")).Where(f => File.Exists(f) && File.ReadAllText(f).IndexOf("setting.mat_queue_mode", StringComparison.Ordinal) >= 0).ToArray();
                    if (arqs.Length > 0) l.Add(new Jogo { Nome = Path.GetFileName(p.TrimEnd('\\')), Processos = Directory.GetFiles(p, "*.exe").Select(Path.GetFileNameWithoutExtension).ToArray(), Arquivos = () => arqs, Trocar = trocar });
                }
                catch (Exception e) { Core.Log("   aviso: " + p + ": " + e.Message); }
            return l;
        }
        // 0 = desenhar o jogo com um núcleo só; -1 = o jogo usa os que tiver. Antisserrilhado (2x a 8x) só sai em PC fraco
        static string Source1Leve(string s, bool fraco)
        {
            s = Regex.Replace(s, "(\"setting\\.mat_queue_mode\"\\s+)\"0\"", "$1\"-1\"");
            return fraco ? Regex.Replace(s, "(\"setting\\.mat_antialias\"\\s+)\"[2-9]\\d*\"", "$1\"1\"") : s;
        }
        // jogos da Valve guardam a config de vídeo por conta: Steam\userdata\<conta>\<jogo>\local\cfg
        static IEnumerable<string> NaContaSteam(Analise an, string resto)
        {
            string u = string.IsNullOrEmpty(an.SteamPath) ? null : Path.Combine(an.SteamPath.Replace('/', '\\'), "userdata");
            return u == null || !Directory.Exists(u) ? new string[0] : Directory.GetDirectories(u).Select(d => Path.Combine(d, resto)).ToArray();
        }
        static List<Jogo> Cs2(Analise an)
        {
            return new List<Jogo> { new Jogo { Nome = "CS2", Processos = new[] { "cs2" },
                Arquivos = () => { string u = Path.Combine((an.SteamPath ?? "").Replace('/', '\\'), "userdata"); return string.IsNullOrEmpty(an.SteamPath) || !Directory.Exists(u) ? new string[0] : Directory.GetDirectories(u).Select(d => Path.Combine(d, @"730\local\cfg\cs2_video.txt")).ToArray(); },
                Trocar = Cs2Imagem } };
        }
        // só baixa: quem já joga com menos (filtro bilinear, sem suavização nenhuma) continua como está
        internal static string Cs2Imagem(string s)
        {
            bool tinhaMsaa = Regex.IsMatch(s, "\"setting\\.msaa_samples\"\\s+\"[1-9]");
            foreach (var k in CS2)
                s = k[0] == "r_csgo_cmaa_enable" ? (tinhaMsaa ? Kv(s, "setting." + k[0], k[1]) : s) : k[0] == "videocfg_hdr_detail" ? Kv(s, "setting." + k[0], k[1]) : TetoKv(s, "setting." + k[0], int.Parse(k[1]));
            return s;
        }
        // ---- GTA V (Legacy e Enhanced) e FiveM: o mesmo formato de settings.xml
        static string TetoXml(string s, string tag, double max) // só baixa: quem já usa menos continua como está
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return Regex.Replace(s, "(<" + Regex.Escape(tag) + "\\s+value=\")(-?\\d+(?:\\.\\d+)?)(\")", m => double.Parse(m.Groups[2].Value, inv) <= max ? m.Value
                : m.Groups[1].Value + (m.Groups[2].Value.Contains(".") ? max.ToString("0.000000", inv) : max.ToString("0.######", inv)) + m.Groups[3].Value);
        }
        // Red Dead Redemption 2: <tag>kSettingLevel_High</tag>. Só baixa; "Custom" é escolha da pessoa e fica.
        static readonly string[] NIVEIS = { "Low", "Medium", "High", "Ultra" };
        static string NivelRdr(string s, string tag, int max)
        { return Regex.Replace(s, "(<" + tag + ">kSettingLevel_)(\\w+)(</" + tag + ">)", m => Array.IndexOf(NIVEIS, m.Groups[2].Value) > max ? m.Groups[1].Value + NIVEIS[max] + m.Groups[3].Value : m.Value); }
        internal static string RdrPerfil(string s, bool fraco)
        {
            s = TetoXml(s, "msaa", 0);
            //                        opção, fraco, outros (textura fica: pesa na memória de vídeo, não no FPS)
            foreach (var t in new[] { "reflectionQuality 0 1", "volumetricsQuality 0 1", "farShadowQuality 0 2", "shadowQuality 1 2", "mirrorQuality 0 2", "waterQuality 0 1", "ssao 1 2", "tessellation 0 2", "particleQuality 0 2", "lightingQuality 1 2", "ambientLightingQuality 1 2" })
            { var p = t.Split(' '); s = NivelRdr(s, p[0], int.Parse(p[fraco ? 1 : 2])); }
            if (!Regex.IsMatch(s, "<locked\\s+value=\"false\"")) return s; // avançadas travadas: quem manda é o jogo
            s = Xml(TetoXml(s, "reflectionMSAA", 0), "treeTessellationEnabled", "false");
            foreach (var t in new[] { "volumetricsRaymarchQuality 0 1", "volumetricsLightingQuality 0 1", "scatteringVolumeQuality 0 1", "waterReflectionQuality 0 1", "waterRefractionQuality 0 1", "shadowGrassShadows 0 1", "particleLightingQuality 0 1", "shadowSoftShadows 1 2", "treeQuality 0 2", "furDisplayQuality 1 2" })
            { var p = t.Split(' '); s = NivelRdr(s, p[0], int.Parse(p[fraco ? 1 : 2])); }
            return TetoXml(s, "grassLod", fraco ? 0.5 : 1.5);
        }
        // Euro Truck 2 e American Truck: uset nome "valor". Só baixa, até valores que o próprio jogo grava; textura, trânsito e alcance dos faróis ficam.
        // Escala acima de 1 desenha o jogo maior que a tela; os retrovisores desenham a cena de novo em cada espelho.
        internal static string CaminhaoPerfil(string s, bool fraco)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            //                        opção, fraco, outros
            foreach (var t in new[] { "r_scale_x 1 1", "r_scale_y 1 1.25", "r_mirror_scale_x 1 1", "r_mirror_scale_y 1 1", "r_mirror_view_distance 80 200", "r_deferred_mirrors 0 1", "r_sun_shadow_texture_size 2048 2048",
                "r_sun_shadow_quality 1 3", "r_ssao 0 1", "r_dof 0 0", "r_sunshafts 0 1", "r_cloud_shadows 0 1", "g_reflection 0 1", "g_rain_reflection 0 1", "g_grass_density 0 1" })
            {
                var p = t.Split(' '); double max = double.Parse(p[fraco ? 1 : 2], inv);
                s = Regex.Replace(s, "(?m)^(uset " + p[0] + " \")(\\d+(?:\\.\\d+)?)(?=\")", m => double.Parse(m.Groups[2].Value, inv) <= max ? m.Value : m.Groups[1].Value + max.ToString(inv));
            }
            return s;
        }
        static IEnumerable<Jogo> Caminhao(Func<string, string> trocar)
        {
            return new[] { new[] { "Euro Truck Simulator 2", "eurotrucks2" }, new[] { "American Truck Simulator", "amtrucks" } }
                .Select(t => new Jogo { Nome = t[0], Processos = new[] { t[1] }, Arquivos = () => new[] { Path.Combine(Docs, t[0], "config.cfg") }, Trocar = trocar });
        }
        // EA SPORTS FC (24 em diante): CHAVE = número. A EA classifica cabelo em fios e sombreamento como os mais pesados; 0 é o nível baixo.
        internal static string EaFcPerfil(string s, bool fraco)
        {
            //                        opção, fraco, outros
            foreach (var t in new[] { "STRAND_BASED_HAIR 0 0", "MOTION_BLUR 0 0", "MSAA_LEVEL 0 0", "DYNAMIC_AO_QUALITY 0 1", "CLOTH_QUALITY 0 1", "CROWD_QUALITY 0 1", "GRASS_QUALITY 0 1", "RENDERINGQUALITY 1 9" })
            { var p = t.Split(' '); s = Regex.Replace(s, @"(?m)^(" + p[0] + @"[ \t]*=[ \t]*)(\d{1,3})(?=\s*$)", m => m.Groups[1].Value + Math.Min(int.Parse(m.Groups[2].Value), int.Parse(p[fraco ? 1 : 2]))); }
            return s;
        }
        static Jogo EaFc(Func<string, string> trocar)
        {
            return new Jogo { Nome = "EA SPORTS FC", Processos = new[] { "FC24", "FC25", "FC26", "FC27" }, Trocar = trocar, Arquivos = () => {
                var r = new List<string>(); // o 26 guarda em AppData\Local; os anteriores, em Documentos
                foreach (var b in new[] { new[] { Local, "EA SPORTS FC *" }, new[] { Docs, "FC 2*" } }) try { r.AddRange(Directory.GetDirectories(b[0], b[1]).Select(d => Path.Combine(d, "fcsetup.ini"))); } catch { }
                return r; } };
        }
        // Forza Horizon 6: o bloco "selections" guarda o que está no menu, de 0 (desligado ou mínimo) a 4 ou 5. Carros e texturas ficam.
        static string OpcaoForza(string s, string id, int max)
        { return Regex.Replace(s, "(<option id=\"" + id + "\" value=\")(\\d{1,2})(?=\")", m => m.Groups[1].Value + Math.Min(int.Parse(m.Groups[2].Value), max)); }
        // FrameRate de 0 a 3 = Hz do monitor dividido por 4, 3, 2 e 1; só o 4 solta, e só com o V-Sync desligado
        internal static string ForzaLivre(string s)
        { return Regex.Replace(OpcaoForza(s, "VSync", 0), "(<option id=\"FrameRate\" value=\")[0-3](?=\")", "${1}4"); }
        internal static string ForzaPerfil(string s, bool fraco)
        {
            //                        opção, fraco, outros
            foreach (var t in new[] { "MotionBlurAmount 0 0", "MotionBlurQuality 0 0", "RTReflectionQuality 0 0", "RTGIQuality 0 0", "SSRQuality 0 2", "SSGIQuality 0 1", "VolumetricFogQuality 1 2", "ReflectionQuality 1 3",
                "ShadowQuality 1 3", "NightShadows 0 1", "ShaderQuality 1 3", "DeformableSnowQuality 1 2", "ParticlesSettings 1 3", "LensEffects 1 2", "GeometryQuality 2 4" })
            { var p = t.Split(' '); s = OpcaoForza(s, p[0], int.Parse(p[fraco ? 1 : 2])); }
            return s;
        }
        static Jogo Forza(Func<string, string> trocar)
        {
            return new Jogo { Nome = "Forza Horizon 6", Processos = new[] { "forzahorizon6" }, Trocar = trocar, Arquivos = () => new[] { Path.Combine(Local, @"ForzaHorizon6\LocalStorage_Shared\ForzaUserConfigSelections\UserConfigSelections") } };
        }
        // Dota 2: "setting.nome" "valor". Só baixa; resolução, escala, textura e suavização ficam. Com useadvanced 0 o jogo escolhe tudo sozinho e ignora o resto, então não mexe.
        internal static string DotaPerfil(string s, bool fraco)
        {
            if (Regex.IsMatch(s, "\"setting\\.useadvanced\"\\s+\"(?:0|false)\"")) return s; // trocar para o modo avançado poderia subir a imagem de quem usa o controle simples no mínimo
            //                        opção, fraco, outros
            foreach (var t in new[] { "r_ssao 0 0", "r_deferred_height_fog 0 0", "r_deferred_additive_pass 0 0", "r_deferred_specular_bloom 0 0", "dota_ambient_creatures 0 0", "dota_ambient_cloth 0 0", "dota_portrait_animate 0 0",
                "r_dota_allow_wind_on_trees 0 0", "cl_globallight_shadow_mode 0 1", "r_grass_quality 0 1", "r_deferred_specular 0 9", "r_dota_normal_maps 0 9", "r_dota_allow_parallax_mapping 0 9", "shaderquality 0 9" })
            { var p = t.Split(' '); s = Regex.Replace(s, "(\"setting\\." + p[0] + "\"\\s+\")(\\d{1,2})(?=\")", m => m.Groups[1].Value + Math.Min(int.Parse(m.Groups[2].Value), int.Parse(p[fraco ? 1 : 2])));
              if (p[fraco ? 1 : 2] == "0") s = Regex.Replace(s, "(\"setting\\." + p[0] + "\"\\s+\")true(?=\")", "${1}false"); } // o jogo de hoje grava liga/desliga por extenso
            return fraco ? Regex.Replace(Regex.Replace(s, "(\"setting\\.dota_cheap_water\"\\s+\")0(?=\")", "${1}1"), "(\"setting\\.dota_cheap_water\"\\s+\")false(?=\")", "${1}true") : s;
        }
        static Jogo Dota(Analise an, Func<string, string> trocar)
        {
            return new Jogo { Nome = "Dota 2", Processos = new[] { "dota2" }, Trocar = trocar, Arquivos = () => Jogos.Pastas(an).Where(p => Path.GetFileName(p.TrimEnd('\\', '/')).Equals("dota 2 beta", StringComparison.OrdinalIgnoreCase)).Select(p => Path.Combine(p, @"game\dota\cfg\video.txt")).Concat(NaContaSteam(an, @"570\local\cfg\video.txt")) };
        }
        // Rainbow Six: os números só valem com o preset em Custom. Textura e LOD ficam, e a sombra não sai: no baixo o jogo deixa de desenhar a dos inimigos.
        internal static string SiegePerfil(string s, bool fraco)
        {
            if (Regex.IsMatch(s, @"(?m)^(?:QualityPresetName|OverallQualityLevelName)=Custom\s*$"))
                foreach (var t in new[] { "AO 0 0", "LensEffects 0 0", "DepthOfField 0 0", "DOF 0 0", "MotionBlur 0 0", "Reflection 0 1", "Shadow 1 2", "Shading 1 9", "Lighting 1 9" }) // de 2025 em diante o jogo mudou os nomes; os antigos ficam
                { var p = t.Split(' '); s = Regex.Replace(s, @"(?m)^(" + p[0] + @"=)(\d{1,2})(?=\s*$)", m => m.Groups[1].Value + Math.Min(int.Parse(m.Groups[2].Value), int.Parse(p[fraco ? 1 : 2]))); }
            else if (fraco) s = Regex.Replace(s, @"(?m)^(QualityPresetName=)(?:Very ?)?(?:High|Ultra)\+?(?=\s*$)", "${1}Medium");
            return s;
        }
        static Jogo Siege(Func<string, string> trocar)
        {
            return new Jogo { Nome = "Rainbow Six Siege", Processos = new[] { "RainbowSix", "RainbowSix_DX11", "RainbowSix_Vulkan", "RainbowSix_BE" }, Trocar = trocar, Arquivos = () => {
                string r6 = Path.Combine(Docs, @"My Games\Rainbow Six - Siege"); // uma pasta por conta da Ubisoft
                return Directory.Exists(r6) ? Directory.GetDirectories(r6).Select(p => Path.Combine(p, "GameSettings.ini")) : new string[0]; } };
        }
        // GTA San Andreas online. No MTA cada ajuste é <nome>valor</nome>; no SA-MP, nome=valor.
        static string TagMta(string s, string nome, Func<int, int> novo)
        { return Regex.Replace(s, "(<" + nome + @">)(\d{1,5})(?=</" + nome + ">)", m => m.Groups[1].Value + novo(int.Parse(m.Groups[2].Value))); }
        internal static string MtaPerfil(string s, bool fraco)
        {
            foreach (var t in new[] { "volumetric_shadows", "dynamic_ped_shadows", "corona_reflections", "heat_haze", "blur" }) s = TagMta(s, t, v => 0);
            if (fraco) foreach (var t in new[] { "grass", "tyre_smoke_enabled", "high_detail_vehicles", "high_detail_peds", "anisotropic" }) s = TagMta(s, t, v => 0);
            return s;
        }
        static Jogo Mta(Func<string, string> trocar)
        {
            return new Jogo { Nome = "GTA San Andreas (MTA)", Processos = new[] { "gta_sa", "proxy_sa", "Multi Theft Auto" }, Trocar = trocar, Arquivos = () => {
                var l = new List<string>();
                using (var raiz = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Multi Theft Auto: San Andreas All"))
                    if (raiz != null) foreach (var v in raiz.GetSubKeyNames()) using (var k = raiz.OpenSubKey(v))
                        foreach (var nome in new[] { "Last Run Location", "Last Install Location" })
                        {
                            string p = k == null ? null : k.GetValue(nome) as string; if (string.IsNullOrEmpty(p)) continue;
                            if (p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) p = Path.GetDirectoryName(p);
                            l.Add(Path.Combine(p, @"MTA\config\coreconfig.xml"));
                        }
                return l.Distinct(StringComparer.OrdinalIgnoreCase); } };
        }
        // Cyberpunk 2077: cada ajuste traz no próprio arquivo a lista de valores aceitos, do mais leve ao mais pesado. Baixa a posição e copia o nome dela.
        static string ListaCp(string s, string nome, int max)
        {
            return Regex.Replace(s, "(\"name\": \"" + nome + "\",\\s*\"type\": \"\\w+_list\",\\s*\"is_dynamic\": false,\\s*\"value\": )(\"[^\"]*\"|\\d+)(,\\s*\"index\": )(\\d+)(,\\s*\"default_index\": \\d+,\\s*\"values\": \\[)([^\\]]*)(?=\\])", m =>
            {
                var aceitos = m.Groups[6].Value.Split(',').Select(x => x.Trim()).ToArray(); int i = int.Parse(m.Groups[4].Value);
                return i <= max || max >= aceitos.Length ? m.Value : m.Groups[1].Value + aceitos[max] + m.Groups[3].Value + max + m.Groups[5].Value + m.Groups[6].Value;
            });
        }
        static string SimNaoCp(string s, string nome)
        { return Regex.Replace(s, "(\"name\": \"" + nome + "\",\\s*\"type\": \"bool\",\\s*\"value\": )true", "${1}false"); }
        internal static string CyberpunkPerfil(string s, bool fraco)
        {
            string antes = s;
            foreach (var t in new[] { "RayTracing", "RayTracedPathTracing", "FilmGrain", "ChromaticAberration", "DepthOfField" }) s = SimNaoCp(s, t);
            if (fraco) foreach (var t in new[] { "ContactShadows", "LensFlares" }) s = SimNaoCp(s, t);
            //                        ajuste, fraco, outros (posição na lista do jogo)
            foreach (var t in new[] { "MotionBlur 0 0", "ScreenSpaceReflectionsQuality 0 2", "VolumetricFogResolution 0 1", "VolumetricCloudsQuality 0 1", "AmbientOcclusion 1 2", "LocalShadowsQuality 1 2", "CascadedShadowsRange 0 1",
                "CascadedShadowsResolution 0 1", "ShadowMeshQuality 0 1", "DistantShadowsResolution 0 9", "MaxDynamicDecals 0 1", "SubsurfaceScatteringQuality 0 1", "ColorPrecision 0 0", "MirrorQuality 0 1", "LODPreset 0 9", "CrowdDensity 0 9" })
            { var p = t.Split(' '); s = ListaCp(s, p[0], int.Parse(p[fraco ? 1 : 2])); }
            // com um preset pronto marcado o jogo voltaria tudo: passa a Personalizado, como ele mesmo faz quando a pessoa mexe em um ajuste
            return s == antes ? s : Regex.Replace(s, "(\"name\": \"QuickPresets\",\\s*\"type\": \"string_list\",\\s*\"is_dynamic\": true,\\s*\"value\": )\"[^\"]*\"(,\\s*\"index\": )\\d+", "${1}\"Custom\"${2}0");
        }
        static Jogo Cyberpunk(Func<string, string> trocar)
        { return new Jogo { Nome = "Cyberpunk 2077", Processos = new[] { "Cyberpunk2077" }, Trocar = trocar, Arquivos = () => new[] { Path.Combine(Local, @"CD Projekt Red\Cyberpunk 2077\UserSettings.json") } }; }
        // Rust: uma linha por ajuste, nome "valor". Distância de visão, campo de visão e textura ficam.
        internal static string RustPerfil(string s, bool fraco)
        {
            s = Regex.Replace(s, "(?m)^((?:effects\\.(?:ao|bloom|lensdirt|motionblur|shafts|vignet)|graphics\\.(?:contactshadows|dof|grassshadows|impostorshadows)) \")True(?=\")", "${1}False");
            //                        ajuste, fraco, outros
            foreach (var t in new[] { "graphics.parallax 0 0", "effects.maxgibs 0 0", "graphics.shadowlights 0 1", "graphics.shadowcascades 1 2", "graphicssettings.shadowqualitypreset 0 9", "graphicssettings.pixellightcount 1 9",
                "grass.quality 0 50", "decor.quality 0 50", "particle.quality 0 50", "mesh.quality 50 999", "terrain.quality 50 999", "tree.quality 100 999", "tree.meshes 50 999", "water.quality 0 9", "water.reflections 0 1" })
            { var p = t.Split(' '); s = Regex.Replace(s, "(?m)^(" + Regex.Escape(p[0]) + " \")(\\d{1,4})(?=\")", m => m.Groups[1].Value + Math.Min(int.Parse(m.Groups[2].Value), int.Parse(p[fraco ? 1 : 2]))); }
            return s;
        }
        static Jogo Rust(Analise an, Func<string, string> trocar)
        {
            return new Jogo { Nome = "Rust", Processos = new[] { "RustClient", "Rust" }, Trocar = trocar, Arquivos = () => Jogos.Pastas(an).Where(p => Path.GetFileName(p.TrimEnd('\\', '/')).Equals("Rust", StringComparison.OrdinalIgnoreCase)).Select(p => Path.Combine(p, @"cfg\client.cfg")) };
        }
        // Assetto Corsa: a mesma chave aparece em mais de uma seção, então a troca é por seção. Os espelhos continuam ligados, com menos detalhe; resolução, filtro e detalhe do mundo ficam.
        static string NaSecao(string s, string secao, string chave, double max)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return Regex.Replace(s, @"(?im)(^[ \t]*\[" + secao + @"\][^\n]*\n(?:(?![ \t]*\[)[^\n]*\n)*?[ \t]*" + chave + @"[ \t]*=[ \t]*)(\d+(?:\.(\d+))?)", m =>
            {
                if (double.Parse(m.Groups[2].Value, inv) <= max) return m.Value;
                int casas = m.Groups[3].Length; // "10000.0000" vira "3000.0000": o jogo regrava assim, e o desfazer reconhece a linha
                return m.Groups[1].Value + max.ToString(casas > 0 && casas <= 6 ? "F" + casas : "0.######", inv);
            });
        }
        internal static string AssettoPerfil(string s, bool fraco)
        {
            //                        seção, chave, fraco, outros
            return PorSecao(s, fraco, new[] { "VIDEO SHADOW_MAP_SIZE 1024 2048", "VIDEO AASAMPLES 2 4", "CUBEMAP FACES_PER_FRAME 1 2", "CUBEMAP SIZE 512 1024", "MIRROR SIZE 512 1024", "MIRROR HQ 0 0",
                "EFFECTS SMOKE 2 4", "EFFECTS RENDER_SMOKE_IN_MIRROR 0 0", "EFFECTS MOTION_BLUR 0 0", "POST_PROCESS QUALITY 1 3", "POST_PROCESS GLARE 1 3", "POST_PROCESS DOF 0 0", "POST_PROCESS HEAT_SHIMMER 0 0", "POST_PROCESS RAYS_OF_GOD 0 1" });
        }
        // Assassin's Creed Odyssey e Valhalla: 4 é o máximo. Textura, resolução e antisserrilhado ficam.
        internal static string AssassinsPerfil(string s, bool fraco)
        {
            return PorSecao(s, fraco, new[] { "Graphics Shadow 1 3", "Graphics Cloud 1 2", "Graphics Fog 0 1", "Graphics SSAO 1 2", "Graphics Reflection 0 1", "Graphics Tessellation 0 2", "Graphics DOF 0 1",
                "Graphics Water 1 2", "Graphics Environment 2 3", "Graphics Clutter 1 2", "Graphics MotionBlur 0 0" });
        }
        static IEnumerable<Jogo> Assassins(Func<string, string> trocar)
        {
            return new[] { new[] { "Assassin's Creed Odyssey", "ACOdyssey" }, new[] { "Assassin's Creed Valhalla", "ACValhalla" } }.Select(a => new Jogo { Nome = a[0], Processos = new[] { a[1], a[1] + "_plus" }, Trocar = trocar,
                Arquivos = () => new[] { Path.Combine(Docs, a[0] + "\\" + a[1] + ".ini") } });
        }
        // Far Cry 5: só a trava de FPS e o V-Sync
        internal static string FarCryLivre(string s)
        { return Regex.Replace(Regex.Replace(s, "(\\bFrameRateLockEnabled=\")1(?=\")", "${1}0"), "(\\bVSyncPreset=\")[^\"]*(?=\")", "${1}off"); }
        // Project Zomboid: água e poças vão de 0 (a mais pesada) a 2 (a mais leve), ao contrário dos outros jogos
        internal static string ZomboidPerfil(string s, bool fraco)
        {
            int alvo = fraco ? 2 : 1;
            s = Regex.Replace(s, @"(?m)^(water|puddles)=([0-2])(?=\r?$)", m => int.Parse(m.Groups[2].Value) < alvo ? m.Groups[1].Value + "=" + alvo : m.Value);
            if (!fraco) return s;
            s = Regex.Replace(s, @"(?m)^perfPuddles=[0-2](?=\r?$)", "perfPuddles=3"); // 3 = sem poças (Core.java do jogo)
            return Regex.Replace(s, @"(?m)^(doWindSpriteEffects|corpseShadows)=true(?=\r?$)", "$1=false");
        }
        // vem preso em 60. uncappedFPS não serve: o próprio jogo desfaz e volta para 60. 244 é o máximo que ele aceita.
        internal static string ZomboidLivre(string s)
        {
            if (!Regex.IsMatch(s, @"(?m)^uncappedFPS=true")) // já sem limite na versão 41; na 42 o jogo volta isso para false sozinho ao abrir
                s = Regex.Replace(s, @"(?m)^frameRate=(\d{2,3})(?=\r?$)", m => int.Parse(m.Groups[1].Value) < 244 ? "frameRate=244" : m.Value);
            return Regex.Replace(s, @"(?m)^vsync=true(?=\r?$)", "vsync=false");
        }
        // Farming Simulator 22 e 25. Escalas do menu do jogo: distâncias de 0,5 a 2, luzes com sombra de 1 a 10, retrovisores de 0 a 7
        // (nos presets baixo e médio o próprio jogo usa 0). Só desce; ajuste que não está no arquivo fica como está.
        static string FarmTeto(string s, string chave, double max)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return Regex.Replace(s, "(<" + chave + ">)(\\d+(?:\\.\\d+)?)(?=</" + chave + ">)", m => double.Parse(m.Groups[2].Value, inv) > max ? m.Groups[1].Value + (m.Groups[2].Value.Contains(".") ? max.ToString("0.000000", inv) : max.ToString("0", inv)) : m.Value);
        }
        internal static string FarmPerfil(string s, bool fraco)
        {
            s = FarmTeto(FarmTeto(s, "foliageViewDistanceCoeff", fraco ? 0.7 : 1.5), "maxNumShadowLights", fraco ? 1 : 5);
            return fraco ? FarmTeto(FarmTeto(FarmTeto(s, "viewDistanceCoeff", 1), "lodDistanceCoeff", 0.8), "maxNumMirrors", 0) : s;
        }
        // o jogo só aceita valores da lista dele: 240 está no código do 22; no 25 só o 120 foi confirmado
        internal static string FarmLivre(string s, int teto)
        {
            s = Regex.Replace(s, "(<vsync\\b[^>]*>)true(?=</vsync>)", "${1}false");
            return Regex.Replace(s, "(<frameLimit>)(\\d{2,3})(?=</frameLimit>)", m => int.Parse(m.Groups[2].Value) < teto ? m.Groups[1].Value + teto : m.Value);
        }
        static IEnumerable<Jogo> Farming(Func<string, int, string> trocar)
        {
            return new[] { 2022, 2025 }.Select(ano => new Jogo { Nome = "Farming Simulator " + ano % 100, Processos = new[] { "FarmingSimulator" + ano + "Game", "FarmingSimulator" + ano }, Trocar = s => trocar(s, ano),
                Arquivos = () => new[] { "game.xml", "gameSettings.xml" }.Select(a => Path.Combine(Docs, @"My Games\FarmingSimulator" + ano, a)) });
        }
        // BeamNG.drive: nomes e valores da tabela de presets do próprio jogo (settingsPresets.json); só desce, nunca sobe. Textura e resolução não mudam.
        static string BeamTeto(string s, string chave, string max)
        {
            var ordem = new[] { "Lowest", "Low", "Normal", "High", "Ultra" };
            return Regex.Replace(s, "(\"" + chave + "\":\\s*\")(\\w+)(?=\")", m => Array.IndexOf(ordem, m.Groups[2].Value) > Array.IndexOf(ordem, max) ? m.Groups[1].Value + max : m.Value);
        }
        static string BeamNumero(string s, string chave, int max)
        {
            return Regex.Replace(s, "(\"" + chave + "\":\\s*)(\\d+(?:\\.\\d+)?)(?=\\s*[,}\\r\\n])", m => double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) > max ? m.Groups[1].Value + max : m.Value);
        }
        static string BeamDesliga(string s, string chaves) { return Regex.Replace(s, "(\"(?:" + chaves + ")\":\\s*)true\\b", "${1}false"); }
        internal static string BeamPerfil(string s, bool fraco)
        {
            if (s.Split('\n').Length < 5) return s; // tudo numa linha só não é o formato do jogo: sem linhas, não daria para desfazer só a parte do app
            string o = s;
            s = BeamDesliga(s, "PostFXMotionBlurEnabled|PostFXDOFGeneralEnabled");
            s = BeamNumero(BeamNumero(s, "GraphicDynReflectionFacesPerupdate", 1), "GraphicDynReflectionTexsize", 1);
            s = BeamNumero(BeamNumero(s, "GraphicDynReflectionDistance", fraco ? 50 : 256), "GraphicDynMirrorsTexsize", 1);
            s = BeamNumero(s, "GraphicDynMirrorsDistance", 256);
            s = BeamTeto(s, "GraphicShadowsQuality", fraco ? "Normal" : "High");
            if (fraco)
            {
                // reflexo dinâmico e retrovisor desenham a cena de novo a cada quadro: é o que mais pesa no processador
                s = BeamDesliga(s, "GraphicDynReflectionEnabled|GraphicDynMirrorsEnabled|PostFXSSAOGeneralEnabled|PostFXLightRaysEnabled|PostFXBloomGeneralEnabled");
                foreach (var k in new[] { "GraphicMeshQuality", "GraphicLightingQuality", "GraphicShaderQuality", "GraphicPostfxQuality" }) s = BeamTeto(s, k, "Low");
                s = BeamNumero(s, "GraphicAnisotropic", 4);
            }
            // o nome do preset só continua valendo se nada mudou
            return s == o ? s : Regex.Replace(s, "(\"GraphicOverallQuality\":\\s*\")\\w+(?=\")", "${1}Custom");
        }
        internal static string BeamLivre(string s) { return s.Split('\n').Length < 5 ? s : BeamDesliga(s, "vsync|fpsLimitEnabled|FPSLimiterEnabled"); }
        static Jogo Beam(Func<string, string> trocar)
        {
            return new Jogo { Nome = "BeamNG.drive", Processos = new[] { "BeamNG.drive.x64", "BeamNG.drive" }, Trocar = trocar, Arquivos = () =>
                // a pasta mudou de lugar com as versões: antes uma por versão, agora "current"
                new[] { Path.Combine(Local, "BeamNG.drive"), Path.Combine(Local, @"BeamNG\BeamNG.drive") }.Where(Directory.Exists).SelectMany(Directory.GetDirectories).Select(p => Path.Combine(p, @"settings\settings.json")) };
        }
        static Jogo Zomboid(Func<string, string> trocar)
        { return new Jogo { Nome = "Project Zomboid", Processos = new[] { "ProjectZomboid64", "ProjectZomboid32" }, Trocar = trocar, Arquivos = () => new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Zomboid\options.ini") } }; }
        static string PorSecao(string s, bool fraco, string[] tetos)
        {
            foreach (var t in tetos) { var p = t.Split(' '); s = NaSecao(s, p[0], p[1], int.Parse(p[fraco ? 2 : 3])); }
            return s;
        }
        // Skyrim e Fallout 4: a física deles é presa a 60 FPS, então a trava fica (iVSyncPresentInterval / iPresentInterval) e o FPS destravado não entra aqui
        internal static string SkyrimPerfil(string s, bool fraco)
        {
            return PorSecao(s, fraco, new[] { "Display fShadowDistance 3000 8000", "Display iShadowMapResolution 1024 2048", "Display iNumFocusShadow 1 4", "Display bVolumetricLightingEnable 0 1", "Display iVolumetricLightingQuality 0 1",
                "Display bScreenSpaceReflectionEnabled 0 1", "Display bSAOEnable 0 1", "Display bEnableImprovedSnow 0 1", "Imagespace bLensFlare 0 1", "Grass fGrassStartFadeDistance 3000 7000",
                "LOD fLODFadeOutMultObjects 5 15", "LOD fLODFadeOutMultItems 3 8", "LOD fLODFadeOutMultActors 6 12" });
        }
        internal static string FalloutPerfil(string s, bool fraco)
        {
            return PorSecao(s, fraco, new[] { "Display fDirShadowDistance 3000 8000", "Display fShadowDistance 3000 8000", "Display iShadowMapResolution 1024 2048", "Display uiOrthoShadowFilter 1 2", "Display uiShadowFilter 1 2", "Display iDirShadowSplits 2 3",
                "Display bVolumetricLightingEnable 0 1", "Display iVolumetricLightingQuality 0 1", "Display bSAOEnable 0 1", "Display bEnableWetnessMaterials 0 1", "Display bEnableRainOcclusion 0 1", "Imagespace bLensFlare 0 1",
                "LightingShader bScreenSpaceReflections 0 1", "Grass fGrassStartFadeDistance 2000 5000", "LOD fLODFadeOutMultObjects 5 15", "LOD fLODFadeOutMultItems 2 6", "LOD fLODFadeOutMultActors 6 10" });
        }
        static Jogo Assetto(Func<string, string> trocar)
        { return new Jogo { Nome = "Assetto Corsa", Processos = new[] { "acs", "AssettoCorsa", "Content Manager" }, Trocar = trocar, Arquivos = () => new[] { Path.Combine(Docs, @"Assetto Corsa\cfg\video.ini") } }; }
        static Jogo WarThunder(Analise an, Func<string, string> trocar)
        {
            return new Jogo { Nome = "War Thunder", Processos = new[] { "aces" }, Trocar = trocar,
                Arquivos = () => Jogos.Pastas(an).Concat(new[] { Path.Combine(Local, "WarThunder") }).Where(p => Regex.IsMatch(Path.GetFileName(p.TrimEnd('\\', '/')), "^War ?Thunder$", RegexOptions.IgnoreCase)).Select(p => Path.Combine(p, "config.blk")).Distinct(StringComparer.OrdinalIgnoreCase) };
        }
        static Jogo Rdr(Func<string, string> trocar)
        {
            return new Jogo { Nome = "Red Dead Redemption 2", Processos = new[] { "RDR2", "PlayRDR2" }, Arquivos = () => new[] { Path.Combine(Docs, @"Rockstar Games\Red Dead Redemption 2\Settings\system.xml") }, Trocar = trocar };
        }

        // memória da maior placa de vídeo, em GB, pelo registro do driver (0 = não deu para ver)
        static int VramGb(Analise an)
        {
            long maior = 0, desta = 0;
            try
            {
                using (var c = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    foreach (var n in c.GetSubKeyNames().Where(x => Regex.IsMatch(x, @"^\d{4}$")))
                        using (var k = c.OpenSubKey(n)) { object v = k.GetValue("HardwareInformation.qwMemorySize"); if (!(v is long)) continue; maior = Math.Max(maior, (long)v); if (string.Equals(k.GetValue("DriverDesc") as string, an.GpuNome, StringComparison.OrdinalIgnoreCase)) desta = Math.Max(desta, (long)v); }
            }
            catch { }
            return (int)Math.Round((desta > 0 ? desta : maior) / 1073741824.0); // o registro também lembra de placa que já saiu do PC
        }
        internal static int NivelGta(bool fraco, int vram) { return (fraco && vram < 12) || (vram > 0 && vram < 4) ? 0 : vram >= 8 ? 2 : 1; }
        // Custo de cada opção: guia da NVIDIA para o GTA V. Grama e distância estendida são as que mais pesam; MSAA e MSAA dos reflexos pesam muito para pouca diferença.
        internal static string GtaPerfil(string s, int nivel, int vram, bool minimo)
        {
            // em todo PC: o que custa e quase não se vê
            if (nivel > 0 && Regex.IsMatch(s, "<MSAA value=\"[1-9]")) s = Xml(s, "FXAA_Enabled", "true"); // sai o MSAA, entra o suavizador leve
            foreach (var k in new[] { "MSAA", "MSAAFragments", "MSAAQuality", "ReflectionMSAA", "VSync" }) s = TetoXml(s, k, 0);
            foreach (var k in new[] { "TXAA_Enabled", "UltraShadows_Enabled", "Shadow_LongShadows", "HdStreamingInFlight", "DoF" }) s = Xml(s, k, "false");
            // Legacy e FiveM: 5 = 1,25x até 9 = 2,5x. O Enhanced conta diferente e é tratado lá
            if (!s.Contains("<ResScalingType ")) s = Regex.Replace(s, "(<SamplingMode value=\")[5-9](?=\")", "${1}0"); // escala de quadro acima de 1x: desenha o jogo maior que a tela. Abaixo de 1x é de quem quer mais FPS, e fica
            s = TetoXml(TetoXml(TetoXml(s, "MaxLodScale", 0), "MotionBlurStrength", 0), "Shadow_Distance", 1);
            //                  opção               fraco medio forte
            foreach (var t in new[] { new[] { "GrassQuality", "0", "1", "2" }, new[] { "ReflectionQuality", "0", "1", "2" }, new[] { "ShadowQuality", "1", "2", "2" }, new[] { "Shadow_SoftShadows", "1", "2", "3" },
                                      new[] { "PostFX", "0", "1", "2" }, new[] { "SSAO", "0", "1", "2" }, new[] { "Tessellation", "0", "0", "1" }, new[] { "ParticleQuality", "0", "1", "2" },
                                      new[] { "WaterQuality", "0", "1", "1" }, new[] { "ShaderQuality", "0", "1", "2" } })
                s = TetoXml(s, t[0], int.Parse(t[nivel + 1]));
            s = TetoXml(s, "CityDensity", new[] { 0.4, 0.75, 1 }[nivel]); s = TetoXml(s, "LodScale", new[] { 0.5, 0.8, 1 }[nivel]);
            if (nivel == 0) { s = Xml(Xml(s, "Shadow_ParticleShadows", "false"), "Lighting_FogVolumes", "false"); s = Xml(s, "Shader_SSA", "false"); }
            // textura não custa FPS, custa memória de vídeo: só baixa quando não cabe (faltando, as ruas somem e o jogo trava)
            if (vram > 0 && vram < 4) { s = TetoXml(s, "TextureQuality", vram < 2 ? 0 : 1); s = TetoXml(TetoXml(s, "PedVarietyMultiplier", 0.3), "VehicleVarietyMultiplier", 0.3); }
            // PC fraco: tudo no menor valor que o menu do jogo aceita, mais a sombra desligada (só dá pelo arquivo). Textura e filtro baixos deixam tudo liso, estilo massinha
            if (nivel == 0 && minimo)
            {
                foreach (var k in new[] { "ShadowQuality", "Shadow_SoftShadows", "TextureQuality", "AnisotropicFiltering", "LodScale", "PedLodBias", "VehicleLodBias", "CityDensity", "PedVarietyMultiplier", "VehicleVarietyMultiplier" }) s = TetoXml(s, k, 0);
                s = Xml(s, "Reflection_MipBlur", "false");
            }
            return s;
        }
        // O Enhanced usa outros nomes: SSAOType no lugar de SSAO, DoF em número e o Ray Tracing em chaves próprias (settings.xml versão 34)
        internal static string GtaEnhanced(string s, int nivel, int vram)
        {
            bool dofNum = Regex.IsMatch(s, "<DoF value=\"\\d") || s.Contains("<SSAOType ");
            s = GtaPerfil(s, nivel, vram, false);
            // aqui SamplingMode 0 é metade da resolução, e quem desliga é o ResScalingType. 4 a 8 = de 1,25x a 2,5x
            if (Regex.IsMatch(s, "<ResScalingType value=\"1\"") && Regex.IsMatch(s, "<SamplingMode value=\"[4-8]\"")) s = Xml(Xml(s, "ResScalingType", "0"), "SamplingMode", "0");
            if (dofNum) s = Xml(s, "DoF", "0"); // até a 5.9.9 o app gravava "false" aqui
            s = TetoXml(s, "SSAOType", nivel);
            if (nivel < 2) foreach (var k in new[] { "Raytracing_Enabled", "RTShadows_Enabled", "RTReflection_Enabled", "RTAmbientOcclusion_Enabled", "RTIndirectDiffuse_Enabled" }) s = Xml(s, k, "false");
            return s;
        }
        static List<Jogo> Gta(Analise an)
        {
            int vram = VramGb(an); return Gta(NivelGta(an.Fraco, vram), vram, true);
        }
        static readonly string[] GTA_ARQ = { Path.Combine(Docs, @"Rockstar Games\GTA V\settings.xml"), Path.Combine(Docs, @"Rockstar Games\GTAV Enhanced\settings.xml") };
        static string FivemArq { get { return Path.Combine(Roaming, @"CitizenFX\gta5_settings.xml"); } }
        public static bool TemGtaLegacy() { return File.Exists(GTA_ARQ[0]); }
        public static string SemGta() { return GTA_ARQ.Concat(new[] { FivemArq }).Any(File.Exists) ? null : "não achei a config do GTA V nem do FiveM neste PC; abra o jogo uma vez e volte aqui"; }
        // o que a 5.0 e a 5.1 faziam no GTA V dentro de "Configs leves": só serve para desfazer certo em quem vem delas
        static string GtaAntigo(string s)
        {
            foreach (var k in new[] { "GrassQuality", "MSAA", "PostFX", "SSAO", "Tessellation" }) s = Xml(s, k, "0");
            return Xml(Xml(s, "MotionBlurStrength", "0.000000"), "AnisotropicFiltering", "16");
        }
        // o nível aplicado fica anotado: desfazer usa o mesmo, mesmo com outra placa ou antes de o exame do PC terminar
        static string NivelArq { get { return Path.Combine(Core.Base, "jogos-original", "gta-nivel.txt"); } }
        static List<Jogo> GtaAplicado(Analise an)
        {
            try { var p = File.ReadAllText(NivelArq).Split(' '); return Gta(int.Parse(p[0]), int.Parse(p[1]), p.Length > 2); } catch { return Gta(an); }
        }
        static List<Jogo> Gta(int nivel, int vram, bool minimo) // minimo = perfil fraco da 5.8.1 em diante
        {
            var fivem = Process.GetProcesses().Select(x => x.ProcessName).Where(n => n.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase)).ToArray(); // FiveM_b3258_GTAProcess: o número muda com o servidor
            return new List<Jogo> {
                new Jogo { Nome = "GTA V", Processos = new[] { "GTA5", "PlayGTAV" }.Concat(fivem).ToArray(),
                    Arquivos = () => new[] { GTA_ARQ[0] }, Trocar = s => GtaPerfil(s, nivel, vram, minimo) },
                new Jogo { Nome = "GTA V Enhanced", Processos = new[] { "GTA5_Enhanced", "PlayGTAV" }, Arquivos = () => new[] { GTA_ARQ[1] }, Trocar = s => GtaEnhanced(s, nivel, vram) }, // o mínimo só foi visto em uso no Legacy e no FiveM
                new Jogo { Nome = "FiveM", Processos = fivem, Arquivos = () => new[] { FivemArq }, Trocar = s => GtaPerfil(s, nivel, vram, minimo) } };
        }
        public static void GtaFiveM(string id, Analise an)
        {
            int vram = VramGb(an), nivel = NivelGta(an.Fraco, vram);
            Core.Log("   perfil " + new[] { "mínimo", "equilibrado", "forte" }[nivel] + (vram > 0 ? " (placa com " + vram + " GB)" : ""));
            Aplicar(id, an, Gta(an));
            if (!Core.Simular) { Directory.CreateDirectory(Path.GetDirectoryName(NivelArq)); File.WriteAllText(NivelArq, nivel + " " + vram + " 2"); } // só depois de aplicar: com o jogo aberto, o nível anotado não bateria com o arquivo
            if (nivel > 0 && TemGtaLegacy() && !Otim.Est.Ativos.Contains("gtasom")) Core.Log("   com mais FPS o GTA V Legacy pode travar por causa do som: ligue também \"GTA V: sem a travada do som\"");
        }
        public static void Cs2Leve(string id, Analise an) { Aplicar(id, an, Cs2(an)); }

        // Medido em 16/12/2026, placa presa em 600 MHz, imagem leve, 3 rodadas: 1080p 266 FPS (1% low 109), 1600x900 303 (119), 1280x960 339 (132).
        static string Valor(string s, string chave) { var m = Regex.Match(s, "\"" + Regex.Escape(chave) + "\"\\s+\"([^\"]*)\""); return m.Success ? m.Groups[1].Value : null; }
        static bool EmJanela(string s)
        {
            int l, a;
            return int.TryParse(Valor(s, "setting.defaultres"), out l) && int.TryParse(Valor(s, "setting.defaultresheight"), out a) && l * a > 1280 * 960 && Valor(s, "setting.fullscreen") != "1";
        }
        static string Res960(string s)
        {
            int l, a;
            if (!int.TryParse(Valor(s, "setting.defaultres"), out l) || !int.TryParse(Valor(s, "setting.defaultresheight"), out a) || l * a <= 1280 * 960) return s; // já é leve
            if (Valor(s, "setting.fullscreen") != "1") { Core.Log("   CS2: o jogo está em janela; a resolução menor só ajuda em tela cheia. Mude em Vídeo > Modo de exibição e ative de novo"); return s; }
            // monitor que não tem 1280x960 na taxa de agora: o CS2 cairia para 60 Hz, e o atraso do mouse sobe muito
            int num, den; int hz = int.TryParse(Valor(s, "setting.refreshrate_numerator"), out num) && int.TryParse(Valor(s, "setting.refreshrate_denominator"), out den) && den > 0 ? (int)Math.Round((double)num / den) : 0;
            int pode = Tela.MaiorHz(1280, 960);
            if (pode > 0 && hz > 0 && pode < hz - 1) { Core.Log("   CS2: o monitor só aceita 1280×960 a " + pode + " Hz (o jogo está a " + hz + " Hz); a resolução ficou como estava para não perder a taxa"); return s; }
            return Kv(Kv(Kv(s, "setting.defaultres", "1280"), "setting.defaultresheight", "960"), "setting.aspectratiomode", "0"); // 0 = 4:3
        }
        static List<Jogo> Cs2Res(Analise an) { return Cs2(an).Select(j => new Jogo { Nome = j.Nome, Processos = j.Processos, Arquivos = j.Arquivos, Trocar = Res960 }).ToList(); }
        // Medido em 16/12/2026, placa presa em 600 MHz, 1080p leve, 3 rodadas: Reflex ligado 257 FPS (1% low 114), desligado 299 (131); repetido: 262 (116) contra 296 (135); 3a vez: 283 (117) contra 292 (139). Em troca, mais atraso.
        static List<Jogo> Cs2Reflex(Analise an) { return Cs2(an).Select(j => new Jogo { Nome = j.Nome, Processos = j.Processos, Arquivos = j.Arquivos, Trocar = s => Kv(s, "setting.r_low_latency", "0") }).ToList(); }
        public static void Cs2SemReflex(string id, Analise an) { Aplicar(id, an, Cs2Reflex(an)); }
        // em tela cheia quem manda na taxa é o próprio CS2: preso em 60 Hz num monitor de 144, cada quadro chega até 10 ms mais tarde na tela
        internal static string Cs2Hz(string s)
        {
            int l, a, num, den;
            if (Valor(s, "setting.fullscreen") != "1" || !int.TryParse(Valor(s, "setting.defaultres"), out l) || !int.TryParse(Valor(s, "setting.defaultresheight"), out a)
                || !int.TryParse(Valor(s, "setting.refreshrate_numerator"), out num) || !int.TryParse(Valor(s, "setting.refreshrate_denominator"), out den) || den <= 0) return s;
            int max = Tela.MaiorHz(l, a); double hz = (double)num / den;
            if (max < 60 || hz >= max - 1) return s; // já está na maior, ou o monitor não diz
            return Kv(Kv(s, "setting.refreshrate_numerator", (max * 1000).ToString()), "setting.refreshrate_denominator", "1000");
        }
        static List<Jogo> Cs2Taxa(Analise an) { return Cs2(an).Select(j => new Jogo { Nome = j.Nome, Processos = j.Processos, Arquivos = j.Arquivos, Trocar = Cs2Hz }).ToList(); }
        // A interface do CS2 custa caro: sem ela, a mesma partida gravada foi de 440 para 519 FPS. Medido em 02/01/2027 (Ryzen 7 5700X, 10 jogadores, 3 trechos):
        // número no lugar das fotos 448,8 -> 464,4 FPS e 5,10 -> 4,71 ms, em duas sessões; o desfoque do radar fica perto de 1%.
        internal static string PlacarLeve(string s) { return Kv(Kv(s, "cl_teamcounter_playercount_instead_of_avatars", "true"), "cl_hud_radar_blur_background", "false"); }
        static List<Jogo> Cs2Hud(Analise an) { return Cs2(an).Select(j => new Jogo { Nome = "CS2 (placar)", Processos = j.Processos, Arquivos = () => j.Arquivos().Select(f => Path.Combine(Path.GetDirectoryName(f), "cs2_machine_convars.vcfg")).ToArray(), Trocar = PlacarLeve }).ToList(); }
        public static void Cs2PlacarLeve(string id, Analise an) { Aplicar(id, an, Cs2Hud(an)); }
        public static void Cs2TaxaMaxima(string id, Analise an) { Aplicar(id, an, Cs2Taxa(an)); }
        public static void Cs2Resolucao(string id, Analise an)
        {
            Aplicar(id, an, Cs2Res(an));
            Encoding e; bool janela = Cs2(an).SelectMany(j => j.Arquivos()).Where(File.Exists).Select(f => Ler(f, out e)).Any(EmJanela);
            if (janela && !Core.Backup.Any(m => m.Item == id || (m.Tambem != null && m.Tambem.Contains(id)))) throw new Exception("nada foi mudado: o CS2 está em janela; passe para tela cheia e ligue de novo");
        }

        // faltando luz no meio da gravação, o jogo fica com o arquivo de antes inteiro, e não com metade do novo
        internal static void Gravar(string f, string texto, Encoding enc)
        {
            Core.Trocar(f, Core.Bytes(texto, enc));
        }
        internal static string Ler(string f, out Encoding enc)
        {
            // sem marca de codificação e fora do UTF-8 (ANSI com acento): a 28591 guarda cada byte como está, e o arquivo volta idêntico
            try { using (var sr = new StreamReader(f, new UTF8Encoding(false, true), true)) { string s = sr.ReadToEnd(); enc = sr.CurrentEncoding; return s; } }
            catch (DecoderFallbackException) { enc = Encoding.GetEncoding(28591); return File.ReadAllText(f, enc); }
        }
        static Analise An() // a pessoa pode desfazer antes de o exame do PC terminar: só a pasta da Steam importa aqui
        {
            if (Otim.An != null) return Otim.An;
            var a = new Analise();
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) a.SteamPath = k == null ? null : k.GetValue("SteamPath") as string; } catch { }
            return a;
        }
        static List<Jogo> Da(string id) { var an = An(); return id == "configjogos" ? ListaAplicada(an) : id == "cs2leve" ? Cs2(an) : id == "gtafivem" ? GtaAplicado(an) : id == "cs2res" ? Cs2Res(an) : id == "cs2reflex" ? Cs2Reflex(an) : id == "cs2hz" ? Cs2Taxa(an) : id == "cs2hud" ? Cs2Hud(an) : id == "fpslivre" ? Destravar(an) : id == "unrealleve" ? UnrealAplicado() : new List<Jogo>(); }
        // nível em que "Configs leves" foi ligada: desfazer e refazer usam o mesmo, mesmo depois de trocar uma peça
        static string ConfigArq { get { return Path.Combine(Core.Base, "jogos-original", "config-nivel.txt"); } }
        static List<Jogo> ListaAplicada(Analise an)
        {
            try { return ListaNivel(an, File.ReadAllText(ConfigArq).Trim() == "fraco"); } catch { return Lista(an); }
        }
        static Jogo DoArquivo(string id, string f)
        {
            if (id == "configjogos" && GTA_ARQ.Contains(f, StringComparer.OrdinalIgnoreCase)) return new Jogo { Nome = "GTA V", Processos = new[] { "GTA5", "GTA5_Enhanced", "PlayGTAV" }, Arquivos = () => GTA_ARQ, Trocar = GtaAntigo };
            // um jogo com caminho estranho não pode impedir de achar o dono entre os outros
            return Da(id).FirstOrDefault(x => { try { return x.Arquivos().Any(y => string.Equals(y, f, StringComparison.OrdinalIgnoreCase)); } catch { return false; } });
        }

        // Troca só as linhas que o app mudou (de -> para) no arquivo de agora: tecla, sensibilidade e o que mais a pessoa mexeu depois ficam.
        // Linha que não está mais como o app deixou foi mudada pela pessoa: também fica. null = não dá para comparar linha a linha.
        // Arquivo do Cyberpunk: dezenas de linhas iguais ("index": 0). Quem diz de qual ajuste é cada uma é o grupo e o nome logo acima.
        // INI com a mesma chave em mais de uma seção (Assetto Corsa: SIZE e FXAA): quem diz de qual é a linha é a seção. Os outros seguem como sempre.
        static string[] Secoes(string[] l, bool sempre = false)
        {
            var r = new string[l.Length]; string sec = ""; var onde = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); bool repete = false;
            for (int i = 0; i < l.Length; i++)
            {
                string t = l[i].Trim(); int q;
                if (t.StartsWith("[", StringComparison.Ordinal) && t.IndexOf(']') > 0) sec = t.Substring(0, t.IndexOf(']') + 1);
                else if (sec != "" && (q = t.IndexOf('=')) > 0)
                {
                    string k = t.Substring(0, q).Trim(), v;
                    if (onde.TryGetValue(k, out v)) { if (v != sec) repete = true; } else onde[k] = sec;
                }
                r[i] = sec;
            }
            return repete || sempre ? r : null;
        }
        // "3000" e "3000.0000" na mesma chave são o mesmo valor: jogo que regrava com outras casas não vira escolha da pessoa
        static bool MesmaLinha(string x, string y)
        {
            if (x == y) return true;
            // JSON: a última linha não tem vírgula e ganha uma quando o jogo grava outra chave depois dela
            if (x.StartsWith("\"", StringComparison.Ordinal) && y.StartsWith("\"", StringComparison.Ordinal)) return x.TrimEnd(',') == y.TrimEnd(',');
            int a = x.IndexOf('='), b = y.IndexOf('='); double m, n; var inv = System.Globalization.CultureInfo.InvariantCulture; const System.Globalization.NumberStyles ns = System.Globalization.NumberStyles.AllowDecimalPoint | System.Globalization.NumberStyles.AllowLeadingSign;
            if (a <= 0 || a != b || string.CompareOrdinal(x, 0, y, 0, a) != 0) return false;
            string vx = x.Substring(a + 1).Trim(), vy = y.Substring(b + 1).Trim(); bool bx, by;
            if (bool.TryParse(vx, out bx) && bool.TryParse(vy, out by)) return bx == by; // "False" e "false"
            return double.TryParse(vx, ns, inv, out m) && double.TryParse(vy, ns, inv, out n) && m == n;
        }
        // XML com dezenas de atributos numa linha só (Far Cry 5): cada atributo vira uma linha na comparação, e depois volta como era
        static readonly char[] BRANCO = { ' ', '\t', '\r' };
        const string EMENDA = "\n\u0001", FECHO = "\n\u0002"; // a marca vai no começo: o atributo fica igual estando no meio ou no fim da tag
        // decide uma vez para todos os textos comparados: um deles cair abaixo do limite não pode deixar só os outros abertos
        static string[] Abrir(params string[] t)
        {
            return t.Any(s => s.Split('\n').Any(x => x.Length > 500 && x.TrimStart().StartsWith("<", StringComparison.Ordinal))) ? t.Select(AbrirLinha).ToArray() : t;
        }
        static string AbrirLinha(string s) { return string.Join("\n", s.Split('\n').Select(x => x.TrimStart().StartsWith("<", StringComparison.Ordinal) ? Regex.Replace(Regex.Replace(x, "(?<=\") (?=[\\w:.-]+=\")", EMENDA), "(?<=\")(?=\\s*[/?]?>\\s*$)", FECHO) : x)); }
        static string FecharLinha(string s) { return s.Replace(EMENDA, " ").Replace(FECHO, ""); }
        static bool MesmoDono(string x, string y) { return string.Equals(x, y, StringComparison.OrdinalIgnoreCase); }
        static string[] DonoDaLinha(string[] l, bool sempre = false)
        {
            if (!l.Any(x => x.IndexOf("\"group_name\"", StringComparison.Ordinal) >= 0)) return Secoes(l, sempre);
            string g = "", n = ""; var r = new string[l.Length];
            for (int i = 0; i < l.Length; i++)
            {
                string t = l[i].Trim();
                if (t.StartsWith("\"group_name\"", StringComparison.Ordinal)) { g = t; n = ""; } else if (t.StartsWith("\"name\"", StringComparison.Ordinal)) n = t;
                r[i] = g + "|" + n;
            }
            return r;
        }
        // Cyberpunk: o app deixa o preset em Custom. Se agora está outro, a pessoa escolheu um preset depois, e os gráficos dele ficam inteiros.
        static string PresetDaPessoa(string atual, string de, string para)
        {
            const string PR = "\"name\": \"QuickPresets\"[^}]*?\"value\": \"([^\"]*)\"";
            // BeamNG: escolheu um preset no menu depois do app? Os valores dele são da pessoa, mesmo os que coincidem com os do app
            const string BEAM = "\"GraphicOverallQuality\":\\s*\"(\\w+)\"";
            Match ba = Regex.Match(atual, BEAM), bd = Regex.Match(de, BEAM);
            if (ba.Success && bd.Success && bd.Groups[1].Value == "Custom" && ba.Groups[1].Value != "Custom")
            {
                string[] xd = de.Split('\n'), xp = para.Split('\n');
                if (xd.Length != xp.Length) return para;
                for (int i = 0; i < xp.Length; i++) if (Regex.IsMatch(xp[i], "^\\s*\"(Graphic|PostFX)")) xp[i] = xd[i];
                return string.Join("\n", xp);
            }
            // Farming Simulator: trocou a qualidade no menu? As escalas passam a ser da pessoa; V-Sync e limite de FPS continuam voltando
            const string FARM = "<performanceClass>([^<]*)</performanceClass>";
            Match fa = Regex.Match(atual, FARM), fd = Regex.Match(de, FARM);
            if (fa.Success && fd.Success && fa.Groups[1].Value != fd.Groups[1].Value)
            {
                string[] xd = de.Split('\n'), xp = para.Split('\n');
                if (xd.Length != xp.Length) return para;
                for (int i = 0; i < xp.Length; i++) if (Regex.IsMatch(xp[i], "<(\\w+DistanceCoeff|maxNumShadowLights)>")) xp[i] = xd[i];
                return string.Join("\n", xp);
            }
            Match a = Regex.Match(atual, PR), d = Regex.Match(de, PR);
            if (!a.Success || !d.Success || d.Groups[1].Value != "Custom" || a.Groups[1].Value == "Custom") return para;
            string[] ld = de.Split('\n'), lp = para.Split('\n'), dono = DonoDaLinha(ld);
            if (dono == null || ld.Length != lp.Length) return para;
            for (int i = 0; i < lp.Length; i++) if (dono[i].IndexOf("\"/graphics", StringComparison.Ordinal) >= 0) lp[i] = ld[i];
            return string.Join("\n", lp);
        }
        static string Costurar(string atual, string de, string para)
        {
            var t = Abrir(atual, de, para);
            string r = CosturarLinhas(t[0], t[1], t[2]);
            return r == null ? null : FecharLinha(r);
        }
        static string CosturarLinhas(string atual, string de, string para)
        {
            string[] a = atual.Split('\n'), d = de.Split('\n'), p = para.Split('\n');
            if (d.Length != p.Length) return null;
            string[] ida = DonoDaLinha(a), idd = DonoDaLinha(d);
            // a chave passou a se repetir (ou deixou) depois do backup: a seção precisa valer para os dois lados
            if (ida == null && idd != null) ida = DonoDaLinha(a, true); else if (idd == null && ida != null) idd = DonoDaLinha(d, true);
            var at = a.Select(x => x.Trim()).ToArray(); var dt = d.Select(x => x.Trim()).ToArray();
            for (int i = 0; i < d.Length; i++)
            {
                if (d[i] == p[i]) continue;
                if (d[i].Length > 500) return null; // arquivo numa linha só
                var c = Enumerable.Range(0, a.Length).Where(k => MesmaLinha(at[k], dt[i]) && (ida == null || idd == null || idd[i] == "" || MesmoDono(ida[k], idd[i])
                    || (idd[i].StartsWith("[", StringComparison.Ordinal) && !ida.Any(x => MesmoDono(x, idd[i])) && !idd.Any(x => MesmoDono(x, ida[k]))))).ToList(); // o jogo renomeou a seção: a de agora não existia // "" = linha guardada no topo por uma versão anterior, sem seção
                if (c.Count > 1 && ida != null && idd != null && idd[i] == "" && c.Any(k => ida[k] == "")) c = c.Where(k => ida[k] == "").ToList();
                if (c.Count > 1 && i > 0) { var viz = c.Where(k => k > 0 && (at[k - 1] == dt[i - 1] || at[k - 1] == p[i - 1].Trim())).ToList(); if (viz.Count > 0) c = viz; }
                // JSON do LoL: a linha "value" sozinha não diz de qual opção é; quem diz é a de cima
                if (ida == null && i > 0 && dt[i].StartsWith("\"value\"", StringComparison.Ordinal)) c = c.Where(k => k > 0 && at[k - 1] == dt[i - 1]).ToList();
                if (c.Count != 1) continue;
                string ponta = a[c[0]].Substring(0, a[c[0]].Length - a[c[0]].TrimStart().Length);
                string nova = p[i].Trim(BRANCO);
                if (nova.StartsWith("\"", StringComparison.Ordinal)) nova = nova.TrimEnd(',') + (at[c[0]].EndsWith(",", StringComparison.Ordinal) ? "," : "");
                a[c[0]] = ponta + nova + (a[c[0]].EndsWith("\r") ? "\r" : "");
            }
            return string.Join("\n", a);
        }

        // Desliga uma otimização de jogo. "donas" = as outras que mexem no mesmo arquivo e continuam ligadas.
        public static bool Voltar(Mudanca m, List<string> donas)
        {
            if (Core.DiscoAusente(m.Alvo)) { Core.Log("   " + m.Nome + ": o disco " + m.Alvo.Substring(0, 2) + " não está ligado agora; conecte e tente de novo"); return false; }
            if (!File.Exists(m.Alvo)) { Core.Log("   " + m.Nome + ": o arquivo não existe mais (jogo removido); nada para voltar"); return true; }
            if (string.IsNullOrEmpty(m.Antes) || !File.Exists(m.Antes)) { Core.Log("   aviso: a cópia do original de " + m.Alvo + " não existe mais; o arquivo ficou como está."); return true; }
            var jogo = new[] { "fpslivre", "configjogos", "cs2leve", "cs2hud", "gtafivem", "unrealleve" }.Select(id => DoArquivo(id, m.Alvo)).FirstOrDefault(x => x != null);
            if (jogo != null && jogo.Processos.Any(p => Process.GetProcessesByName(p).Length > 0)) { Core.Log("   " + jogo.Nome + " está aberto: feche o jogo e tente de novo (ele regrava o arquivo ao sair)"); return false; }
            if (jogo == null && m.Alvo.IndexOf(@"\VALORANT\", StringComparison.OrdinalIgnoreCase) >= 0 && Process.GetProcesses().Any(p => p.ProcessName.StartsWith("VALORANT", StringComparison.OrdinalIgnoreCase)))
            { Core.Log("   o Valorant está aberto: feche e tente de novo"); return false; } // mudado pela 5.2; a 5.3 não escreve mais nele
            foreach (var x in new[] { @"\TslGame\|TslGame|o PUBG", @"\Marvel\|Marvel-Win64-Shipping|o Marvel Rivals" }) // mudados até a 5.3; a 5.4 não escreve mais neles
            {
                var p = x.Split('|');
                if (jogo == null && m.Alvo.IndexOf(p[0], StringComparison.OrdinalIgnoreCase) >= 0 && Process.GetProcessesByName(p[1]).Length > 0) { Core.Log("   " + p[2] + " está aberto: feche e tente de novo"); return false; }
            }
            if (string.Equals(Path.GetFileName(m.Alvo), "fivem.cfg", StringComparison.OrdinalIgnoreCase)) // só as duas opções do app voltam; o resto do console é da pessoa
            {
                if (Process.GetProcesses().Any(p => p.ProcessName.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase))) { Core.Log("   o FiveM está aberto: feche e tente de novo (ele regrava o fivem.cfg ao sair)"); return false; }
                Encoding ef, eo; string hoje = Ler(m.Alvo, out ef); var at = File.GetAttributes(m.Alvo); if ((at & FileAttributes.ReadOnly) != 0) File.SetAttributes(m.Alvo, at & ~FileAttributes.ReadOnly);
                File.WriteAllText(m.Alvo, FivemVolta(hoje, Ler(m.Antes, out eo)), ef); if ((at & FileAttributes.ReadOnly) != 0) File.SetAttributes(m.Alvo, at);
                foreach (var f in new[] { m.Antes, m.Antes + ".app" }) try { File.Delete(f); } catch { }
                return true;
            }
            Encoding enc; string para = Ler(m.Antes, out enc), marca = m.Antes + ".app", s = null;
            foreach (var id in donas) { var j = DoArquivo(id, m.Alvo); if (j != null) para = j.Trocar(para); }
            string de = null; Encoding e2;
            if (File.Exists(marca)) de = Ler(marca, out e2);
            else if (donas.Count == 0 && m.Alvo.IndexOf(@"\Marvel\", StringComparison.OrdinalIgnoreCase) >= 0) // ligada entre a 4.7 e a 5.1; o perfil saiu do app na 5.4
            {
                de = Ler(m.Antes, out e2);
                foreach (var k in new[] { "sg.GlobalIlluminationQuality", "sg.ShadowQuality", "sg.ReflectionQuality", "sg.EffectsQuality", "sg.PostProcessQuality" }) de = Ini(de, k, "0");
                de = Ini(de, "bUseVSync", "False");
            }
            else if (donas.Count == 0) { var dona = DoArquivo(m.Item, m.Alvo); if (dona != null) de = dona.Trocar(Ler(m.Antes, out e2)); } // ligada numa versão antiga do app, que não deixava a marca
            if (de != null) { string agora = Ler(m.Alvo, out enc); s = Costurar(agora, de, PresetDaPessoa(agora, de, para)); }
            // quem trava a config do jogo como somente leitura também consegue desfazer; a trava volta depois
            var atr = File.GetAttributes(m.Alvo); bool travado = (atr & FileAttributes.ReadOnly) != 0;
            if (travado) File.SetAttributes(m.Alvo, atr & ~FileAttributes.ReadOnly);
            try { Gravar(m.Alvo, s ?? para, enc); }
            finally { if (travado) File.SetAttributes(m.Alvo, atr); }
            if (donas.Count > 0) { File.WriteAllText(marca, para, enc); var valem = donas.Where(x => DoArquivo(x, m.Alvo) != null).ToArray(); Core.Log("   " + m.Nome + (valem.Length > 0 ? ": voltou só a parte desta; " + (valem.Length == 1 ? "continua" : "continuam") + " valendo " + string.Join(" e ", valem) : ": voltou ao original")); return true; }
            foreach (var f in new[] { m.Antes, marca }) try { File.Delete(f); } catch { } // já usada: a próxima vez guarda uma nova
            return true;
        }
        // Aplicar de novo por cima: o que a pessoa (ou o jogo) pôs desde a última vez passa a ser o "antes" daquelas linhas,
        // senão a linha que o app troca agora não teria para onde voltar. Chave com mais de uma igual no arquivo fica como estava.
        static string ChaveDe(string x) { int q = x.IndexOf('='); return (q < 0 ? x : x.Substring(0, q)).Trim(); }
        static void Absorver(string bk, string marca, string antes, string depois)
        {
            Encoding eb, em; if (!File.Exists(marca)) return;
            var t = Abrir(antes, depois, Ler(bk, out eb), Ler(marca, out em));
            string[] a = t[0].Split('\n'), d = t[1].Split('\n'), b = t[2].Split('\n'), m = t[3].Split('\n');
            if (a.Length != d.Length || b.Length != m.Length) return;
            var bl = b.ToList(); var ml = m.ToList(); bool mudou = false;
            string[] ida = DonoDaLinha(a), idb = DonoDaLinha(b);
            if (ida == null && idb != null) ida = DonoDaLinha(a, true); else if (idb == null && ida != null) idb = DonoDaLinha(b, true);
            bool ini = ida != null && a.Any(x => x.TrimStart().StartsWith("[", StringComparison.Ordinal)) && Secoes(a, true) != null;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == d[i] || a[i].Length > 500) continue;
                int n = 0; while (n < a[i].Length && n < d[i].Length && a[i][n] == d[i][n]) n++;
                while (n > 0 && "=:\" \t".IndexOf(a[i][n - 1]) < 0) n--;
                string chave = a[i].Substring(0, n).TrimStart(); if (chave.Trim().Length < 3) continue;
                bool noTopo = ida != null && Enumerable.Range(0, a.Length).Any(k => ida[k] == "" && a[k].TrimStart().StartsWith(chave, StringComparison.Ordinal)); // a chave solta no topo é dela mesma, não da seção
                var c = Enumerable.Range(0, bl.Count).Where(k => bl[k].TrimStart().StartsWith(chave, StringComparison.Ordinal) && (ida == null || idb == null || MesmoDono(idb[k], ida[i]) || (idb[k] == "" && !noTopo))).ToList();
                if (ini && idb != null && c.Count == 0 && ida[i] != "")
                {
                    int cab = bl.FindIndex(x => x.Trim().StartsWith(ida[i], StringComparison.Ordinal)); if (cab < 0) { bl.Add(ida[i]); ml.Add(ida[i]); cab = bl.Count - 1; } // seção que nasceu depois do backup
                    bl.Insert(cab + 1, a[i]); ml.Insert(cab + 1, d[i]); idb = DonoDaLinha(bl.ToArray(), true); mudou = true; continue;
                }
                if (ida != null && c.Count != 1) continue;
                int iguais = c.Count;
                if (iguais > 1 && i > 0) c = c.Where(k => k > 0 && bl[k - 1].Trim() == a[i - 1].Trim()).ToList(); // JSON do LoL: quem identifica o valor é a linha de cima
                if (iguais > 0 ? c.Count != 1 : chave.StartsWith("\"value\"", StringComparison.Ordinal)) continue;
                if (c.Count == 0 && a[i].StartsWith("\u0001", StringComparison.Ordinal))
                {
                    // atributo novo numa tag: entra logo depois do vizinho dele; solto no topo, estragaria o XML
                    var viz = i == 0 ? new List<int>() : Enumerable.Range(0, bl.Count).Where(k => ChaveDe(bl[k]) == ChaveDe(a[i - 1])).ToList();
                    if (viz.Count != 1) continue;
                    bl.Insert(viz[0] + 1, a[i]); ml.Insert(viz[0] + 1, d[i]); mudou = true;
                }
                else if (c.Count == 0) { bl.Insert(0, a[i]); ml.Insert(0, d[i]); mudou = true; } // chave nova do jogo: só importa a linha, não o lugar
                else if (!MesmaLinha(ml[c[0]].Trim(), a[i].Trim())) { // igual à marca = foi o próprio app que pôs, e o original já está guardado
                    bl[c[0]] = a[i]; ml[c[0]] = d[i]; mudou = true; }
            }
            if (!mudou) return;
            // os dois ficam prontos ao lado e só então entram no lugar: queda de luz no meio não pode estragar a única cópia do original
            File.WriteAllText(bk + ".tmp", FecharLinha(string.Join("\n", bl)), eb); File.WriteAllText(marca + ".tmp", FecharLinha(string.Join("\n", ml)), em);
            File.Replace(bk + ".tmp", bk, null); File.Replace(marca + ".tmp", marca, null);
        }
        static readonly string[] RENOVA = { "configjogos", "fpslivre", "gtafivem", "unrealleve" };
        // Versão nova do app com ajuste a mais (ou corrigido) para um jogo que já estava ligado: entra só a diferença entre o que o app pôs e o que ele põe hoje.
        // Linha que a pessoa ou o jogo mudou depois fica. Sem diferença, não encosta no arquivo.
        public static void Renovar()
        {
            if (Core.Simular) return;
            // jogo em que a versão anterior não achava nada para mudar (nome ou pasta velhos): volta uma vez para a lista de "jogo sem a otimização"
            string marca = Path.Combine(Core.Base, "vistos_61.txt");
            if (!File.Exists(marca)) try
            {
                lock (DE_JOGOS) if (Vistos().RemoveWhere(v => Regex.IsMatch(v, @"(?i)\\dota\\cfg\\|\\citadel\\cfg\\|\\Rainbow Six - Siege\\|\\(?:Euro|American) Truck Simulator|\\minecraftpe\\|\\ForzaUserConfigSelections\\|\\GTAV Enhanced\\|\\Respawn\\Apex\\")) > 0) File.WriteAllLines(VistosArq, vistos);
                File.WriteAllText(marca, DateTime.Now.ToString("s"));
            }
            catch { }
            string feita = Path.Combine(Core.Base, "configs_versao.txt"); bool falta = false; // uma vez por versão; jogo aberto agora fica para a próxima abertura
            try { if (File.Exists(feita) && File.ReadAllText(feita).Trim() == Janela.Versao) return; } catch { return; }
            foreach (var m in Core.Backup.Where(x => x.Tipo == "arquivo" && (x.Nome ?? "").StartsWith("jogo:", StringComparison.Ordinal)).ToList()) try
            {
                if (string.IsNullOrEmpty(m.Antes) || string.Equals(Path.GetFileName(m.Alvo), "fivem.cfg", StringComparison.OrdinalIgnoreCase) || Core.DiscoAusente(m.Alvo) || !File.Exists(m.Alvo) || !File.Exists(m.Antes) || !File.Exists(m.Antes + ".app")) continue;
                var donas = new List<string> { m.Item }; if (m.Tambem != null) donas.AddRange(m.Tambem); donas = donas.Distinct().ToList();
                if (donas.Any(d => !RENOVA.Contains(d) || !Otim.Est.Ativos.Contains(d))) continue;
                Encoding e; string novo = Ler(m.Antes, out e); bool da = true; var perfis = new List<Func<string, string>>();
                foreach (var d in donas)
                {
                    // mais de um perfil para o mesmo arquivo na mesma opção (ou nenhum): aí só religando o cartão
                    int quantos = string.Equals(d, "configjogos") && GTA_ARQ.Contains(m.Alvo, StringComparer.OrdinalIgnoreCase) ? 1 : Da(d).Count(x => { try { return x.Arquivos().Any(y => string.Equals(y, m.Alvo, StringComparison.OrdinalIgnoreCase)); } catch { return false; } });
                    if (quantos != 1) { da = false; break; }
                    var j = DoArquivo(d, m.Alvo); perfis.Add(j.Trocar); novo = j.Trocar(novo);
                }
                string marcado = Ler(m.Antes + ".app", out e); if (!da || novo == marcado) continue;
                string antes = Ler(m.Alvo, out e), fica = Costurar(antes, marcado, PresetDaPessoa(antes, marcado, novo)); if (fica == null || fica == antes) continue;
                // perfil que depende de outra linha (preset do Rainbow Six, modo avançado do Dota): se o próprio perfil mudaria de novo o que entraria agora, o original guardado é de outro preset, e o arquivo fica como está
                string prova = fica; foreach (var p in perfis) prova = p(prova);
                string[] la = antes.Split('\n'), lf = fica.Split('\n'), lp = prova.Split('\n');
                if (la.Length != lf.Length || lf.Length != lp.Length || Enumerable.Range(0, la.Length).Any(i => la[i] != lf[i] && lf[i] != lp[i])) continue;
                if (!Refazer(m)) { falta = true; continue; }
                if (Ler(m.Alvo, out e) != antes) Core.Log("   " + m.Nome.Substring(5) + ": ajustes desta versão do app somados à config");
            }
            catch (Exception ex) { falta = true; Core.Log("configs de jogos: " + m.Nome + ": " + ex.Message); }
            if (!falta) try { File.WriteAllText(feita, Janela.Versao); } catch { }
        }
        public static bool Refazer(Mudanca m)
        {
            var donas = new List<string> { m.Item }; if (m.Tambem != null) donas.AddRange(m.Tambem);
            return Voltar(m, donas.Distinct().ToList());
        }

        public static void Aplicar(string id, Analise an) { Aplicar(id, an, Lista(an)); }

        // FPS destravado: tira só o V-Sync e o teto de FPS gravados pelo próprio jogo; qualidade, resolução e controles não mudam.
        // Unreal: FrameRateLimit 0 = sem limite (vale para qualquer jogo que use o arquivo padrão da engine).
        static string SemTetoUnreal(string s)
        {
            // Dead by Daylight: o jogo não passa de 120 e os dois valores têm de combinar, como o menu dele grava
            var dbd = Regex.Match(s, @"(?m)^FPSLimitMode=(\d+)[ \t]*\r?$");
            if (dbd.Success)
            {
                int lim; if (int.TryParse(dbd.Groups[1].Value, out lim) && lim > 0 && lim <= 120) s = Ini(Ini(s, "FPSLimitMode", "120"), "FrameRateLimit", "120.000000");
                return Ini(s, "bUseVSync", "False");
            }
            s = Regex.Replace(s, @"(?im)^(FrameRateLimit)=(\d+(?:\.\d+)?)[ \t]*(?=\r?$)", m => double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) > 0 ? m.Groups[1].Value + "=0.000000" : m.Value);
            return Ini(Ini(s, "bUseVSync", "False"), "bFrameRateUncapped", "True");
        }
        static IEnumerable<string> ArquivosUnreal(string pasta)
        {
            foreach (var w in new[] { "Windows", "WindowsClient", "WindowsNoEditor", "WinGDK" }) yield return Path.Combine(pasta, @"Saved\Config\" + w + @"\GameUserSettings.ini");
        }
        static string EmuladorLivre(string s)
        {
            s = Regex.Replace(s, "(?m)^(bst\\.instance\\.[^.=]+\\.enable_vsync=)\"1\"", "$1\"0\"");
            s = Regex.Replace(s, "(?m)^(bst\\.instance\\.[^.=]+\\.enable_high_fps=)\"0\"", "$1\"1\"");
            return Regex.Replace(s, "(?m)^(bst\\.instance\\.[^.=]+\\.max_fps=)\"(\\d+)\"", m => int.Parse(m.Groups[2].Value) < 240 ? m.Groups[1].Value + "\"240\"" : m.Value);
        }
        // BlueStacks 5 e as versões dele com outro nome (MSI App Player)
        static IEnumerable<string> PastasBlueStacks()
        {
            var r = new List<string>();
            foreach (var k in new[] { "BlueStacks_nxt", "BlueStacks_msi5" })
            {
                string tipo, v;
                if (Core.RegGet("HKLM", "SOFTWARE\\" + k, "UserDefinedDir", out tipo, out v) && !string.IsNullOrEmpty(v)) r.Add(v);
                r.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), k));
            }
            return r.Distinct(StringComparer.OrdinalIgnoreCase);
        }
        // o Roblox do site e o da Microsoft Store guardam a config em pastas diferentes
        static IEnumerable<string> ArquivosRoblox() { return new[] { "Roblox", "RobloxPCGDK" }.Select(p => Path.Combine(Local, p, "GlobalBasicSettings_13.xml")); }
        // Path of Exile 1 (vsync=true/false) e 2 (vsync=Off/Adaptive/Locked...): a resolução dinâmica e a qualidade ficam como a pessoa deixou
        internal static string PoeLivre(string s)
        {
            s = Regex.Replace(s, @"(?m)^(vsync=)([A-Za-z]+)(?=\r?$)", m => { string v = m.Groups[2].Value.ToLowerInvariant(); return v == "off" || v == "false" ? m.Value : m.Groups[1].Value + (v == "true" ? "false" : "Off"); });
            return Regex.Replace(s, @"(?m)^(framerate_limit_enabled=)true(?=\r?$)", "${1}false");
        }
        internal static string PoeLeve(string s)
        {
            s = Regex.Replace(s, @"(?m)^(shadow_type=)hardware_(?:3|7)_samples(?=\r?$)", "${1}hardware_2_samples");
            s = Regex.Replace(s, @"(?m)^(shadow_type=)(?:High|Medium)(?=\r?$)", "${1}Low");
            return Regex.Replace(Regex.Replace(s, @"(?m)^((?:water_detail|global_illumination_detail)=)[1-9]\d*(?=\r?$)", "${1}0"), @"(?m)^(use_dynamic_particle_culling2?=)false(?=\r?$)", "${1}true");
        }
        static IEnumerable<Jogo> Poe(Func<string, string> trocar)
        {
            yield return new Jogo { Nome = "Path of Exile", Processos = PROC_POE, Trocar = trocar, Arquivos = () => new[] { Path.Combine(Docs, @"My Games\Path of Exile\production_Config.ini") } };
            yield return new Jogo { Nome = "Path of Exile 2", Processos = PROC_POE, Trocar = trocar, Arquivos = () => new[] { Path.Combine(Docs, @"My Games\Path of Exile 2\poe2_production_Config.ini") } };
        }
        static readonly string[] PROC_POE = { "PathOfExile", "PathOfExileSteam", "PathOfExileEGS", "PathOfExile_x64", "PathOfExile_x64Steam", "PathOfExile_x64EGS", "PathOfExile_KG", "PathOfExile_x64_KG" };
        // World of Warcraft: cada edição (atual, Classic, Era) tem o seu WTF\Config.wtf dentro da pasta do jogo
        internal static string WowLivre(string s) { return Regex.Replace(s, "(?im)^(SET (?:vsync|useMaxFPS) )\"[1-9]\\d*\"", "$1\"0\""); }
        // o Battle.net pode anotar a pasta do jogo ou a da edição (World of Warcraft\_retail_)
        internal static IEnumerable<string> PastasWow(IEnumerable<string> pastas)
        {
            return pastas.Select(p => p.TrimEnd('\\', '/')).Select(p => Regex.IsMatch(Path.GetFileName(p), "^_.+_$") ? Path.GetDirectoryName(p) ?? p : p)
                .Where(p => Path.GetFileName(p).Equals("World of Warcraft", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase);
        }
        static Jogo Wow(Analise an)
        {
            return new Jogo { Nome = "World of Warcraft", Processos = new[] { "Wow", "WowClassic", "WowB", "WowT", "WowClassicB", "WowClassicT" }, Trocar = WowLivre,
                Arquivos = () => PastasWow(Jogos.Pastas(an).Concat(Jogos.PastasOutras())).SelectMany(p => new[] { p }.Concat(Directory.Exists(p) ? Directory.GetDirectories(p, "_*_") : new string[0])).Select(p => Path.Combine(p, @"WTF\Config.wtf")) };
        }
        // console do FiveM: linhas "seta "nome" "valor"" no fivem.cfg (Console.Variables.cpp do próprio FiveM). O que não está no arquivo vale o padrão dele
        internal static string FivemVar(string s, string nome, string valor)
        {
            string linha = "seta \"" + nome + "\" \"" + valor + "\"", re = "(?mi)^[ \\t]*seta?[ \\t]+\"?" + Regex.Escape(nome) + "\"?[ \\t]+\"?[^\"\\r\\n]*\"?";
            if (Regex.IsMatch(s, re)) return Regex.Replace(s, re, linha);
            string nl = s.Contains("\r\n") ? "\r\n" : "\n"; return s + (s.Length > 0 && !s.EndsWith("\n") ? nl : "") + linha + nl;
        }
        internal static string FivemVolta(string hoje, string original)
        {
            foreach (var n in new[] { "game_useAudioFrameLimiter", "game_useSynchronousAudio" })
            {
                string re = "(?mi)^[ \\t]*seta?[ \\t]+\"?" + n + "\"?[ \\t]+[^\\r\\n]*(\\r?\\n)?"; var o = Regex.Match(original, re); var m = Regex.Match(hoje, re);
                if (m.Success && (o.Success || n == "game_useAudioFrameLimiter")) hoje = hoje.Substring(0, m.Index) + (o.Success ? o.Value.TrimEnd() + m.Groups[1].Value : "") + hoje.Substring(m.Index + m.Length);
            }
            return hoje;
        }
        static List<Jogo> Destravar(Analise an)
        {
            var l = Unreal(SemTetoUnreal);
            // Roblox: sai de fábrica em 60 (-1); 240 é o máximo que ele aceita
            l.Add(new Jogo { Nome = "Roblox", Processos = new[] { "RobloxPlayerBeta" }, Arquivos = ArquivosRoblox,
                Trocar = s => Regex.Replace(s, "(<int name=\"FramerateCap\">)(-?\\d+)(</int>)", m => int.Parse(m.Groups[2].Value) < 240 ? m.Groups[1].Value + "240" + m.Groups[3].Value : m.Value) });
            l.Add(new Jogo { Nome = "Minecraft Java", Processos = new[] { "javaw" }, Arquivos = () => new[] { Path.Combine(Roaming, @".minecraft\options.txt") },
                Trocar = s => Dois(Dois(s, "enableVsync", "false"), "maxFps", "260") }); // 260 = ilimitado no menu do jogo
            l.Add(new Jogo { Nome = "Minecraft Bedrock", Processos = new[] { "Minecraft.Windows" }, Arquivos = () => {
                    var r = new List<string> { Path.Combine(Local, @"Packages\Microsoft.MinecraftUWP_8wekyb3d8bbwe\LocalState\games\com.mojang\minecraftpe\options.txt") };
                    string u = Path.Combine(Roaming, @"Minecraft Bedrock\Users");
                    if (Directory.Exists(u)) r.AddRange(Directory.GetDirectories(u).Select(x => Path.Combine(x, @"games\com.mojang\minecraftpe\options.txt")));
                    return r; },
                Trocar = s => Regex.Replace(Dois(s, "gfx_vsync", "0"), @"(?m)^(gfx_max_framerate(?:_advanced)?):([1-9]\d*)", m => m.Groups[1].Value + ":0") }); // 0 = ilimitado (faixa 0-250, Minecraft Wiki)
            // emulador de Android (Free Fire): as mesmas opções de Configurações > Desempenho, em cada instância
            l.Add(new Jogo { Nome = "BlueStacks", Processos = new[] { "HD-Player", "HD-MultiInstanceManager" }, Arquivos = () => PastasBlueStacks().Select(p => Path.Combine(p, "bluestacks.conf")), Trocar = EmuladorLivre });
            l.AddRange(Gta(an).Select(j => new Jogo { Nome = j.Nome, Processos = j.Processos, Arquivos = j.Arquivos, Trocar = s => { s = Xml(s, "VSync", "0"); return j.Nome == "GTA V Enhanced" ? Xml(s, "FrameLimit", "0") : s; } })); // o Enhanced tem limite próprio: 0 = desligado
            // GameAudioState.cpp: o motor de som do GTA segura o jogo em 188 FPS e, sem o modo síncrono, trava a tela em FPS alto. Só muda em PC que chega lá
            if (!an.Fraco) l.Add(new Jogo { Nome = "FiveM, teto de 188 FPS", Processos = Gta(an).Last().Processos, Arquivos = () => new[] { Path.Combine(Roaming, @"CitizenFX\fivem.cfg") },
                Trocar = s => { s = FivemVar(s, "game_useAudioFrameLimiter", "false"); return Regex.IsMatch(s, "(?i)game_useSynchronousAudio") ? FivemVar(s, "game_useSynchronousAudio", "true") : s; } });
            l.Add(Cyberpunk(s => SimNaoCp(Regex.Replace(s, "(\"name\": \"VSync\",\\s*\"type\": \"string_list\",\\s*\"is_dynamic\": true,\\s*\"value\": )\"[^\"]*\"(,\\s*\"index\": )[1-9]\\d*", "${1}\"UI-Settings-Video-QualitySetting-Off\"${2}0"), "MaximumFPS_OnOff")));
            // Rust é Unity: o limite aceita > 0 ou -1 (= sem limite, documentação da Unity); 0 não é valor válido (a versão anterior gravava 0)
            l.Add(Rust(an, s => Regex.Replace(Regex.Replace(s, "(?m)^(graphics\\.vsync \")[1-9]\\d*(?=\")", "${1}0"), "(?m)^(fps\\.limit \")\\d+(?=\")", "${1}-1")));
            l.Add(Assetto(s => NaSecao(NaSecao(s, "VIDEO", "VSYNC", 0), "VIDEO", "FPS_CAP_MS", 0))); // 0 = sem limite, como o próprio jogo grava
            l.Add(Zomboid(ZomboidLivre));
            l.Add(Beam(BeamLivre));
            l.AddRange(Farming((s, ano) => FarmLivre(s, ano == 2022 ? 240 : 120)));
            l.AddRange(Assassins(s => NaSecao(NaSecao(s, "Graphics", "VSyncMode", 0), "Graphics", "IsFpsLimitEnabled", 0)));
            // a qualidade deste fica de fora: os índices de [Scalability_Custom] não são documentados
            l.Add(new Jogo { Nome = "Assassin's Creed Black Flag Resynced", Processos = new[] { "ACBlackFlag", "ACBlackFlag_plus" }, Trocar = s => NaSecao(NaSecao(s, "Feature", "framerate_limiter", 0), "Display", "VSyncMode", 0),
                Arquivos = () => new[] { Path.Combine(Docs, @"Assassin's Creed Black Flag Resynced\ACBlackFlag.ini") } });
            l.Add(new Jogo { Nome = "Far Cry 5", Processos = new[] { "FarCry5" }, Trocar = FarCryLivre, Arquivos = () => new[] { Path.Combine(Docs, @"My Games\Far Cry 5\gamerprofile.xml") } });
            // MTA vem com V-Sync ligado e limite 100. Acima disso a física do San Andreas quebra e o servidor corta de novo: só desfaz limite menor.
            l.Add(Mta(s => TagMta(TagMta(s, "vsync", v => 0), "fps_limit", v => v > 0 && v < 100 ? 100 : v)));
            // SA-MP vem em 50 FPS de fábrica e aceita até 90 (documentação do open.mp)
            l.Add(new Jogo { Nome = "GTA San Andreas (SA-MP)", Processos = new[] { "gta_sa", "samp" }, Arquivos = () => new[] { Path.Combine(Docs, @"GTA San Andreas User Files\SAMP\sa-mp.cfg") },
                Trocar = s => Regex.Replace(s, @"(?im)^(fpslimit\s*=\s*)(\d{1,4})(?=\s*$)", m => m.Groups[1].Value + Math.Max(90, int.Parse(m.Groups[2].Value))) });
            l.Add(Siege(s => Ini(Ini(s, "VSync", "0"), "FPSLimit", "0"))); // o próprio arquivo explica: abaixo de 30 = sem limite
            l.AddRange(Caminhao(s => Regex.Replace(s, "(?m)^(uset r_vsync )\"[^\"]*\"", "$1\"0\"")).Select(j => { var t = j.Trocar; // limite próprio do jogo: 1000 já foi visto em uso e não segura ninguém; 0 fica como está
                j.Trocar = s => Regex.Replace(t(s), "(?m)^(uset t_limit_fps \")(\\d{1,3})(?:\\.\\d+)?(?=\")", m => int.Parse(m.Groups[2].Value) > 0 ? m.Groups[1].Value + "1000" : m.Value); return j; }));
            l.Add(Dota(an, s => Kv(s, "setting.mat_vsync", "0")));
            l.Add(Rdr(s => Xml(s, "vSync", "0")));
            // V-Sync e limite fora (0 = sem limite); as cenas e replays saem da metade dos quadros
            l.Add(EaFc(s => Regex.Replace(Regex.Replace(s, @"(?m)^((?:WAITFORVSYNC|MAX_FRAME_RATE)\s*=\s*)\d+(?=\s*$)", "${1}0"), @"(?m)^(NIS_AT_FULL_FPS\s*=\s*)0(?=\s*$)", "${1}1")));
            l.Add(Forza(ForzaLivre)); // o PresentInterval acompanha a geração de quadros (2 = 2x): não é trava
            l.Add(WarThunder(an, s => Regex.Replace(s, @"(?m)^(\s*(?:adaptive_)?vsync:b=)yes", "${1}no")));
            // The Witcher 3: um arquivo para o DX11 e outro para o DX12; LimitFPS=0 é "ilimitado" no menu
            l.Add(new Jogo { Nome = "The Witcher 3", Processos = new[] { "witcher3" }, Arquivos = () => new[] { "user.settings", "dx12user.settings" }.Select(x => Path.Combine(Docs, "The Witcher 3", x)),
                Trocar = s => Ini(Ini(s, "VSync", "false"), "LimitFPS", "0") });
            // Black Ops 3: o próprio arquivo explica ("Frame rate cap (0 for none)")
            l.Add(new Jogo { Nome = "Call of Duty: Black Ops 3", Processos = new[] { "BlackOps3" }, Arquivos = () => Jogos.Pastas(an).Where(p => Path.GetFileName(p.TrimEnd('\\', '/')).Equals("Call of Duty Black Ops III", StringComparison.OrdinalIgnoreCase)).Select(p => Path.Combine(p, @"players\config.ini")),
                Trocar = s => Regex.Replace(s, "(?m)^((?:MaxFPS|Vsync|SmoothFramerate)\\s*=\\s*\")[^\"]*\"", "${1}0\"") });
            l.AddRange(Cs2(an).Select(j => new Jogo { Nome = j.Nome, Processos = j.Processos, Arquivos = j.Arquivos, Trocar = s => Kv(s, "setting.mat_vsync", "0") }));
            l.AddRange(Source1(an, s => Kv(s, "setting.mat_vsync", "0")));
            l.AddRange(Poe(PoeLivre)); l.Add(Wow(an));
            foreach (var j in Lista(an))
            {
                if (j.Nome == "Apex Legends") j.Trocar = s => Kv(s, "setting.mat_vsync_mode", "0");
                else if (j.Nome == "League of Legends") j.Trocar = s => Lol(Lol(s, "WaitForVerticalSync", v => 0), "FrameCapType", v => v >= 3 && v <= 9 ? 10 : v); // 3 a 9 = 25 a 200 FPS, 2 = 240, 10 = sem limite
                else if (j.Nome == "Rocket League") j.Trocar = s => Ini(s, "UseVsync", "False");
                else if (j.Nome == "Deadlock") {
                    // o limite do jogo fica na lista de opções do motor (vem em 400); video.txt só em instalações antigas
                    var video = j.Arquivos; j.Arquivos = () => video().Concat(NaContaSteam(an, @"1422450\local\cfg\machine_convars.vcfg"));
                    j.Trocar = s => Kv(Kv(Kv(s, "setting.mat_vsync", "0"), "setting.fps_max", "0"), "fps_max", "0");
                }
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
                if (nome.Equals("TslGame", StringComparison.OrdinalIgnoreCase) || nome.Equals("Marvel", StringComparison.OrdinalIgnoreCase)) continue; // PUBG e Marvel Rivals: as regras proíbem mexer no .ini: só dica (DicasRegra)
                if (nome.Equals("EpicGamesLauncher", StringComparison.OrdinalIgnoreCase)) continue; // a loja, não um jogo
                if (nome.Equals("VALORANT", StringComparison.OrdinalIgnoreCase)) continue; // a Riot não diz se aceita programa mexendo na config: só dica (DicasConta)
                try { if (!ArquivosUnreal(p).Any(File.Exists)) continue; } catch { continue; }
                string raiz = nome.Replace(" ", ""); if (raiz == "FortniteGame") raiz = "FortniteClient";
                // o processo nem sempre começa com o nome da pasta (Tekken 8 = Polaris-Win64-Shipping): qualquer jogo Unreal aberto conta, senão
                // o jogo regravaria o arquivo ao fechar e o original se perderia no desfazer
                var abertos = Process.GetProcesses().Select(x => x.ProcessName).Where(n => n.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)
                    || ((n.EndsWith("-Win64-Shipping", StringComparison.OrdinalIgnoreCase) || n.EndsWith("-WinGDK-Shipping", StringComparison.OrdinalIgnoreCase)) && !n.StartsWith("EOSOverlayRenderer", StringComparison.OrdinalIgnoreCase))).Distinct().ToArray();
                l.Add(new Jogo { Nome = nome, Processos = abertos, Arquivos = () => ArquivosUnreal(p), Trocar = trocar });
            }
            return l;
        }

        // Qualidade da imagem em qualquer jogo feito na Unreal: só baixa o que mais pesa, e só se estiver acima do nível.
        // Textura, distância de visão, suavização e resolução ficam como a pessoa deixou. Fortnite tem perfil próprio em "Configs leves".
        internal static string UnrealMenor(string s, int nivel)
        {
            return Regex.Replace(s, @"(?im)^(sg\.(?:Shadow|GlobalIllumination|Reflection|PostProcess|Effects|Foliage|Shading|Volumetrics|Raytracing\w*)Quality)=(\d+)(?=[ \t]*\r?$)",
                m => int.Parse(m.Groups[2].Value) > nivel ? m.Groups[1].Value + "=" + nivel : m.Value);
        }
        static string UnrealArq { get { return Path.Combine(Core.Base, "jogos-original", "unreal-nivel.txt"); } }
        static bool TemSg(string f) { try { Encoding e; return Regex.IsMatch(Ler(f, out e), @"(?im)^sg\.\w+Quality="); } catch { return false; } }
        static List<Jogo> UnrealLeve(int nivel)
        {
            return Unreal(s => UnrealMenor(s, nivel)).Where(j => j.Nome != "FortniteGame" && j.Nome != "Marvel" && j.Nome != "EpicGamesLauncher" && j.Arquivos().Where(File.Exists).Any(TemSg)).ToList();
        }
        static List<Jogo> UnrealAplicado()
        {
            int n = 1; try { n = int.Parse(File.ReadAllText(UnrealArq).Trim()); } catch { }
            return UnrealLeve(n);
        }
        public static string SemUnreal() { return UnrealLeve(1).Count > 0 ? null : "não achei jogo feito na Unreal que eu possa ajustar neste PC (PUBG, Marvel Rivals e Valorant ficam de fora); abra o jogo uma vez e volte aqui"; }
        public static void UnrealLeve(string id, Analise an)
        {
            int nivel = an.Fraco ? 0 : 2;
            Core.Log("   nível " + (nivel == 0 ? "baixo" : "alto") + " no que mais pesa");
            Aplicar(id, an, UnrealLeve(nivel));
            if (!Core.Simular) { Directory.CreateDirectory(Path.GetDirectoryName(UnrealArq)); File.WriteAllText(UnrealArq, nivel.ToString()); }
        }

        internal static string RobloxLeve(string s)
        {
            s = Regex.Replace(s, "(<token name=\"GraphicsOptimizationMode\">)[12](</token>)", "${1}0$2");
            // a qualidade manual fica em dois campos (1 a 10 e 1 a 21), e o segundo é o que vale com ela ligada: os dois descem juntos
            if (Regex.IsMatch(s, "<token name=\"SavedQualityLevel\">[1-9]")) s = Regex.Replace(s, "(<int name=\"GraphicsQualityLevel\">)(\\d+)(</int>)", m => int.Parse(m.Groups[2].Value) > 5 ? m.Groups[1].Value + "5" + m.Groups[3].Value : m.Value);
            return Regex.Replace(s, "(<token name=\"SavedQualityLevel\">)(\\d+)(</token>)", m => int.Parse(m.Groups[2].Value) > 3 ? m.Groups[1].Value + "3" + m.Groups[3].Value : m.Value);
        }

        // Diablo IV: o contrato da Blizzard proíbe programa que muda o jogo, e aqui não deu para testar com a conta de ninguém: só dica
        internal static string DicaDiablo(string s)
        {
            if (s == null) return null;
            var l = new List<string>(); var t = Regex.Match(s, "(?m)^MaxForegroundFPS \"(\\d+)\""); int q;
            if (Regex.IsMatch(s, "(?m)^Vsync \"1\"")) l.Add("desligue o V-Sync");
            if (Regex.IsMatch(s, "(?m)^LimitForegroundFPS \"1\"") && t.Success && int.TryParse(t.Groups[1].Value, out q) && q < 240) l.Add("tire o limite de " + q + " FPS em primeiro plano");
            return l.Count == 0 ? null : "Diablo IV: para FPS máximo, nos gráficos do jogo, " + string.Join(" e ", l) + ". O app não muda esse arquivo.";
        }
        // Valorant e Overwatch: config ligada à conta e anti-cheat. O app só lê e diz o que mudar no menu do próprio jogo.
        static string Solto(string s, string chave) { var m = Regex.Match(s, @"(?m)^[ \t]*" + Regex.Escape(chave) + "[ \\t]*=[ \\t]*\"?([^\"\\r\\n]*)"); return m.Success ? m.Groups[1].Value.Trim() : ""; }
        internal static List<string> Dicas(string valorant, string overwatch, bool fraco)
        {
            var r = new List<string>(); var inv = System.Globalization.CultureInfo.InvariantCulture; double n; int q;
            if (valorant != null)
            {
                const string B = "EAresBoolSettingName::", I = "EAresIntSettingName::";
                if (Solto(valorant, B + "LimitFramerateAlways").Equals("True", StringComparison.OrdinalIgnoreCase) && double.TryParse(Solto(valorant, "EAresFloatSettingName::MaxFramerateAlways"), System.Globalization.NumberStyles.Float, inv, out n) && n > 1)
                    r.Add("O Valorant está preso em " + (int)n + " FPS. Para FPS máximo, no jogo: Configurações > Vídeo, desligue o limite de FPS \"sempre\".");
                if (fraco && new[] { "MaterialQuality", "DetailQuality", "UIQuality" }.Any(k => int.TryParse(Solto(valorant, I + k), out q) && q > 0))
                    r.Add("O Valorant está com gráficos acima do baixo. Neste PC, no jogo: Configurações > Vídeo > Qualidade gráfica, deixe material, detalhe e interface no Baixo.");
            }
            if (overwatch != null)
            {
                bool vs = Solto(overwatch, "VerticalSyncEnabled") == "1", teto = int.TryParse(Solto(overwatch, "FrameRateCap"), out q) && q > 0 && q < 240 && Solto(overwatch, "UseCustomFrameRates") == "1";
                if (vs || teto) r.Add("O Overwatch está com " + (teto ? "limite de " + Solto(overwatch, "FrameRateCap") + " FPS" : "") + (vs && teto ? " e " : "") + (vs ? "V-Sync ligado" : "") + ". Para FPS máximo, no jogo: Opções > Vídeo, " + (teto ? "suba o limite de FPS para 600" : "") + (vs && teto ? " e " : "") + (vs ? "desligue o V-Sync" : "") + ".");
            }
            return r;
        }
        // Call of Duty (de 2019 para cá), PUBG, Marvel Rivals e Tarkov: as regras falam em banir quem usa programa para mudar arquivo do jogo. Aqui o app só lê e diz o que mudar no menu.
        static string LerCod(string s, string chave) { var m = Regex.Match(s, "(?m)^" + chave + "(?:@\\S*)? = \"?([^\"/\\r\\n]*)"); return m.Success ? m.Groups[1].Value.Trim() : ""; }
        internal static List<string> DicasRegra(string cod, string tarkov, string pubg, string rivals, bool fraco)
        {
            var r = new List<string>(); int q;
            if (cod != null)
            {
                var l = new List<string>(); string vs = LerCod(cod, "VSync");
                if (vs != "" && vs != "disabled") l.Add("desligue o V-Sync");
                if (LerCod(cod, "CapFps") == "true" && int.TryParse(LerCod(cod, "MaxFpsInGame"), out q) && q < 240) l.Add("tire o limite de " + q + " FPS na partida");
                if (LerCod(cod, "DxrMode") != "" && Regex.IsMatch(cod, @"(?m)^DxrMode(?:@\S*)? = (?!Off)\w")) l.Add("desligue o Ray Tracing");
                var alto = new[] { "ShadowQuality sombras", "ScreenSpaceShadowQuality sombras_em_espaço_de_tela", "SSRQuality reflexos", "AmbientLightingQuality iluminação_ambiente", "WeatherGridVolumesQuality clima_volumétrico", "VolumetricQuality qualidade_volumétrica", "TerrainQuality terreno", "ParticleQuality partículas" }
                    .Select(x => x.Split(' ')).Where(x => Regex.IsMatch(cod, "(?mi)^" + x[0] + "(?:@\\S*)? = (?:QUALITY_)?(?:very[_ ]?)?(?:high|ultra)")).Select(x => x[1].Replace('_', ' ')).ToArray();
                if (alto.Length > 0) l.Add((fraco ? "deixe no mínimo: " : "baixe um ou dois níveis: ") + string.Join(", ", alto));
                if (l.Count > 0) r.Add("Call of Duty: para FPS máximo, nos gráficos do jogo, " + string.Join("; ", l) + ". O app não muda esse arquivo porque as regras da Activision não deixam.");
            }
            if (tarkov != null)
            {
                var l = new List<string>(); var g = Regex.Match(tarkov, "\"GameFramerate\": (\\d+)");
                if (tarkov.IndexOf("\"DisableGameFramerateLimit\": false", StringComparison.Ordinal) >= 0) l.Add("desligue o limite de FPS na partida" + (g.Success ? " (está em " + g.Groups[1].Value + ")" : ""));
                if (tarkov.IndexOf("\"VSync\": true", StringComparison.Ordinal) >= 0) l.Add("desligue o V-Sync");
                if (Regex.IsMatch(tarkov, "\"ShadowsQuality\": [" + (fraco ? "1" : "2") + "-9]")) l.Add("baixe as sombras");
                if (Regex.IsMatch(tarkov, "\"SSR\": \"(?:" + (fraco ? "Low|Medium|" : "") + "High|Ultra)\"")) l.Add(fraco ? "desligue os reflexos (SSR)" : "baixe os reflexos (SSR)");
                if (l.Count > 0) r.Add("Escape from Tarkov: para FPS máximo, nos gráficos do jogo, " + string.Join("; ", l) + ". O app não muda esse arquivo por causa das regras do jogo.");
            }
            if (pubg != null)
            {
                var l = new List<string>(); string tipo = Solto(pubg, "InGameFrameRateLimitType");
                double teto; bool alto = tipo == "Customizable" && double.TryParse(Solto(pubg, "InGameCustomFrameRateLimit"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out teto) && teto >= 240;
                if (tipo != "" && tipo != "Unlimited" && !alto) l.Add("deixe o limite de FPS na partida em Ilimitado");
                if (Solto(pubg, "bUseVSync").Equals("True", StringComparison.OrdinalIgnoreCase)) l.Add("desligue o V-Sync");
                if (l.Count > 0) r.Add("PUBG: para FPS máximo, nos gráficos do jogo, " + string.Join("; ", l) + ". O app não muda esse arquivo porque as regras do PUBG não deixam.");
            }
            if (rivals != null)
            {
                var l = new List<string>(); double n;
                if (double.TryParse(Solto(rivals, "FrameRateLimit"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n) && n > 0 && n < 240) l.Add("tire o limite de " + (int)n + " FPS");
                if (Solto(rivals, "bUseVSync").Equals("True", StringComparison.OrdinalIgnoreCase)) l.Add("desligue o V-Sync");
                var alto = new[] { "GlobalIllumination iluminação_global", "Shadow sombras", "Reflection reflexos", "Effects efeitos", "PostProcess pós-processamento" }.Select(x => x.Split(' '))
                    .Where(x => int.TryParse(Solto(rivals, "sg." + x[0] + "Quality"), out q) && q > (fraco ? 0 : 1)).Select(x => x[1].Replace('_', ' ')).ToArray();
                if (alto.Length > 0) l.Add((fraco ? "deixe no mínimo: " : "baixe um pouco: ") + string.Join(", ", alto));
                if (l.Count > 0) r.Add("Marvel Rivals: para FPS máximo, nos gráficos do jogo, " + string.Join("; ", l) + ". O app não muda esse arquivo porque as regras da NetEase não deixam.");
            }
            return r;
        }
        static string MaisNovo(IEnumerable<string> arqs) { try { Encoding e; var f = arqs.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault(); return f == null ? null : Ler(f, out e); } catch { return null; } }
        // só leitura, com as mesmas regras do "FPS destravado": se ele mudaria o arquivo, o jogo está com V-Sync ou limite ligado
        static bool TemLimite(string s, string n)
        {
            if (n == null || n == s) return false;
            string[] a = s.Split('\n'), b = n.Split('\n');
            // estas duas não são limite por si só: uma é só o botão "ilimitado" da Unreal, a outra vale para cenas do EA FC
            return a.Length != b.Length || a.Where((x, i) => x != b[i]).Any(x => !Regex.IsMatch(x, @"^\s*(bFrameRateUncapped|NIS_AT_FULL_FPS)\s*=", RegexOptions.IgnoreCase));
        }
        internal static List<string> Presos(Analise an)
        {
            var r = new List<string>();
            foreach (var j in Destravar(an))
                try
                {
                    Encoding e;
                    // arquivo travado como somente leitura foi escolha de alguém, e o app não mexe nele: sem aviso
                    if (j.Arquivos().Where(f => File.Exists(f) && (File.GetAttributes(f) & FileAttributes.ReadOnly) == 0).Select(f => Ler(f, out e)).Any(s => TemLimite(s, j.Trocar(s)))) r.Add(j.Nome);
                }
                catch { } // arquivo em uso ou estranho: fica sem aviso
            try { if (ValheimPerfil("fpslivre", an.Fraco, ValheimAtual()).Count > 0) r.Add("Valheim"); } catch { }
            return r.Distinct().OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal static string DicaPresos(List<string> jogos, bool ligado)
        {
            if (jogos.Count == 0) return null;
            string n = jogos.Count == 1 ? jogos[0] : jogos.Count <= 6 ? string.Join(", ", jogos.Take(jogos.Count - 1)) + " e " + jogos.Last() : string.Join(", ", jogos.Take(5)) + " e mais " + (jogos.Count - 5);
            return "Com V-Sync ou limite de FPS ligado neste PC: " + n + ". " + (ligado ? "Para tirar, desligue e ligue de novo o \"FPS destravado\"." : "O \"FPS destravado\" tira e guarda o original.");
        }
        public static List<string> DicasConta(Analise an)
        {
            string v = null, o = null; Encoding e;
            try
            {
                string cfg = Path.Combine(Local, @"VALORANT\Saved\Config"), ow = Path.Combine(Docs, @"Overwatch\Settings\Settings_v0.ini");
                // uma pasta por conta: vale a que jogou por último
                string f = !Directory.Exists(cfg) ? null : Directory.GetDirectories(cfg).SelectMany(c => new[] { Path.Combine(c, @"Windows\RiotUserSettings.ini"), Path.Combine(c, @"WindowsClient\RiotUserSettings.ini") }).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (f != null) v = Ler(f, out e);
                if (File.Exists(ow)) o = Ler(ow, out e);
            }
            catch { }
            var pastas = new[] { Path.Combine(Local, @"Activision\Call of Duty\players"), Path.Combine(Docs, @"Call of Duty\players") }.Where(Directory.Exists);
            string cod = MaisNovo(pastas.SelectMany(p => Directory.GetFiles(p, "s.1.0.cod*.txt*"))), pub = MaisNovo(ArquivosUnreal(Path.Combine(Local, "TslGame"))), riv = MaisNovo(ArquivosUnreal(Path.Combine(Local, "Marvel")));
            string preso = null; try { preso = DicaPresos(Presos(an), Core.Backup.Any(m => m.Item == "fpslivre" || (m.Tambem != null && m.Tambem.Contains("fpslivre")))); } catch { }
            return (preso == null ? new string[0] : new[] { preso }).Concat(Dicas(v, o, an.Fraco)).Concat(DicasRegra(cod, MaisNovo(new[] { Path.Combine(Roaming, @"Battlestate Games\Escape from Tarkov\Settings\Graphics.ini") }), pub, riv, an.Fraco)).Concat(new[] { DicaDiablo(MaisNovo(new[] { Path.Combine(Docs, @"Diablo IV\LocalPrefs.txt") })) }.Where(x => x != null)).ToList();
        }

        public static void FpsLivre(string id, Analise an) { Aplicar(id, an, Destravar(an)); }
        // Valheim guarda os gráficos no registro, com o nome do ajuste mais um código ("VSync_h223806132"). Os números só valem no modo personalizado (100).
        public const string VALHEIM = @"Software\IronGate\Valheim";
        internal static Dictionary<string, int> ValheimPerfil(string id, bool fraco, Dictionary<string, int> atual)
        {
            var r = new Dictionary<string, int>(); int modo;
            foreach (var a in atual)
            {
                string nome = Regex.Replace(a.Key, @"_h\d+$", "");
                if (id == "fpslivre") { if (nome == "VSync" && a.Value > 0) r[a.Key] = 0; if (nome == "FPSLimit" && a.Value > 0) r[a.Key] = -1; continue; } // -1 = sem limite no próprio menu
                if (!atual.TryGetValue("GraphicsQualityMode_h1143830910", out modo) || modo != 100) continue;
                //                        ajuste, fraco, outros
                foreach (var t in new[] { "DOF 0 0", "MotionBlur 0 0", "ChromaticAberration 0 0", "PointLightShadows 0 2", "SSAO_2 0 1", "ShadowQuality 0 9", "DistantShadows 0 9", "PointLights 1 9", "Lights 1 9",
                    "ClutterQuality 1 9", "ClothQuality 1 9", "SunShafts 0 9", "SoftPart 0 9", "Tesselation 0 9" })
                { var p = t.Split(' '); int max = int.Parse(p[fraco ? 1 : 2]); if (p[0] == nome && a.Value > max) r[a.Key] = max; }
            }
            return r;
        }
        static Dictionary<string, int> ValheimAtual()
        {
            var atual = new Dictionary<string, int>();
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(VALHEIM))
                if (k != null) foreach (var n in k.GetValueNames()) if (k.GetValueKind(n) == Microsoft.Win32.RegistryValueKind.DWord) atual[n] = (int)k.GetValue(n);
            return atual;
        }
        static int Valheim(string id, Analise an, List<string> abertos)
        {
            var atual = ValheimAtual();
            var novo = ValheimPerfil(id, an.Fraco, atual); int modo;
            if (id == "configjogos" && atual.TryGetValue("GraphicsQualityMode_h1143830910", out modo) && modo != 100) Core.Log("   Valheim está num preset pronto do menu; escolha Personalizado nos gráficos do jogo se quiser que o app ajuste");
            if (novo.Count == 0) return 0;
            if (Process.GetProcessesByName("valheim").Length > 0) { Core.Log("   Valheim está aberto: feche o jogo e ative de novo (ele regrava os ajustes ao sair)"); abertos.Add("Valheim"); return 0; }
            Core.Log("   Valheim:");
            foreach (var n in novo)
            {
                // a pessoa mudou no menu depois do app: o original passa a ser a escolha dela
                var ja = Core.Find("reg", "HKCU\\" + VALHEIM, n.Key); string k, v;
                if (!Core.Simular && ja != null && ja.Depois != null && Core.RegGet("HKCU", VALHEIM, n.Key, out k, out v) && !Reverter.MesmoValor(k, v, ja.Depois)) { ja.Antes = v; ja.Existia = true; }
                Core.SetReg(id, "HKCU", VALHEIM, n.Key, "DWord", n.Value.ToString(), false);
            }
            return 1;
        }
        // Arquivos por onde cada otimização já passou, mesmo sem nada a mudar: se um deles ganhar V-Sync depois, foi a pessoa que quis
        static string VistosArq { get { return Path.Combine(Core.Base, "jogos-vistos.txt"); } }
        static HashSet<string> vistos; static string vistosDe;
        static HashSet<string> Vistos()
        {
            if (vistos == null || vistosDe != VistosArq)
            {
                vistosDe = VistosArq; vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try { if (File.Exists(vistosDe)) foreach (var l in File.ReadAllLines(vistosDe)) vistos.Add(l); } catch { }
            }
            return vistos;
        }
        internal static bool Visto(string id, string q) { lock (DE_JOGOS) return Vistos().Contains(id + "|" + q); }
        internal static void Ver(string id, string q)
        {
            lock (DE_JOGOS)
                if (Vistos().Add(id + "|" + q)) try { Directory.CreateDirectory(Core.Base); File.WriteAllLines(VistosArq, vistos); } catch { }
        }
        static void Esquecer(string id, string q)
        {
            lock (DE_JOGOS)
                if (Vistos().Remove(id + "|" + q)) try { File.WriteAllLines(VistosArq, vistos); } catch { }
        }
        public static void Dispensar(List<string> ativos) { foreach (var id in DE_JOGOS.Where(ativos.Contains)) foreach (var f in Novos(id).SelectMany(j => j.Arquivos())) Ver(id, f); }
        // Jogo instalado depois (ou que entrou no app numa versão nova) ainda sem a otimização que a pessoa já ligou.
        // Arquivo que já passou pelo app fica de fora: se está diferente agora, foi escolha da pessoa.
        static readonly string[] DE_JOGOS = { "configjogos", "fpslivre", "unrealleve", "cs2hz" }; // cs2hz: no PC em que já está certo fica ligado vigiando
        static List<Jogo> Novos(string id)
        {
            var r = new List<Jogo>();
            foreach (var j in Da(id))
                try
                {
                    Encoding e; var dela = j;
                    var arq = j.Arquivos().Where(f => File.Exists(f) && (File.GetAttributes(f) & FileAttributes.ReadOnly) == 0 && !Visto(id, f)
                        && !Core.Backup.Any(m => m.Tipo == "arquivo" && string.Equals(m.Alvo, f, StringComparison.OrdinalIgnoreCase) && (m.Item == id || (m.Tambem != null && m.Tambem.Contains(id))))
                        && TemLimite(Ler(f, out e), dela.Trocar(Ler(f, out e)))).ToList();
                    if (arq.Count > 0) r.Add(new Jogo { Nome = j.Nome, Processos = j.Processos, Trocar = j.Trocar, Arquivos = () => arq });
                }
                catch { } // arquivo em uso ou estranho: fica para a próxima vez
            return r;
        }
        public static List<string> NomesNovos(List<string> ativos) { return DE_JOGOS.Where(ativos.Contains).SelectMany(Novos).Select(j => j.Nome).Distinct().ToList(); }
        static bool soNovos; // só os jogos da lista: o Valheim (registro) e o nível já gravado não entram
        public static void AplicarNovos(List<string> ativos, Analise an)
        {
            foreach (var id in DE_JOGOS.Where(ativos.Contains).ToList())
            {
                var l = Novos(id); if (l.Count == 0) continue;
                soNovos = true;
                try { Aplicar(id, an, l); }
                catch (Exception e) { Core.Log("   " + e.Message); } // jogo aberto, por exemplo: a faixa continua aparecendo
                finally { soNovos = false; }
            }
        }
        static void Aplicar(string id, Analise an, List<Jogo> jogos)
        {
            var abertos = new List<string>();
            int feitos = !soNovos && (id == "configjogos" || id == "fpslivre") ? Valheim(id, an, abertos) : 0, iguais = 0;
            bool segura = false; string falhou = null; // um arquivo preso ou bloqueado não pode impedir os outros jogos
            foreach (var j in jogos)
            {
                List<string> arquivos; try { arquivos = j.Arquivos().Where(File.Exists).ToList(); } catch (Exception e) { Core.Log("   " + j.Nome + ": não deu para procurar a config (" + e.Message + "); pulado"); continue; }
                foreach (var f in arquivos) { Mudanca nasceu = null; try
                {
                    string antes; Encoding enc; // grava na mesma codificação: jogos em Unreal usam UTF-16 às vezes
                    antes = Ler(f, out enc);
                    string depois = j.Trocar(antes);
                    // o mesmo arquivo pode ter dois nomes (Fortnite e FortniteGame): procura pelo arquivo, senão a segunda otimização guardaria uma cópia já mudada como original
                    var ja = Core.Backup.FirstOrDefault(m => m.Tipo == "arquivo" && (m.Nome ?? "").StartsWith("jogo:") && string.Equals(m.Alvo, f, StringComparison.OrdinalIgnoreCase));
                    if (depois == antes)
                    {
                        Ver(id, f);
                        Core.Log("   = " + j.Nome + ": nada para mudar (já está leve, ou o jogo está num preset pronto do menu)"); iguais++;
                        // quem deixou assim foi outra otimização do app: esta também passa a segurar o arquivo, senão desligar a outra levaria junto o que esta garante
                        if (ja != null && File.Exists(ja.Antes ?? "") && j.Trocar(Ler(ja.Antes, out enc)) != Ler(ja.Antes, out enc)) { Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = ja.Alvo, Nome = ja.Nome, Antes = ja.Antes, Existia = true }); segura = true; }
                        continue;
                    }
                    if (j.Processos.Any(p => Process.GetProcessesByName(p).Length > 0)) { Core.Log("   " + j.Nome + " está aberto: feche o jogo e ative de novo (ele regrava o arquivo ao sair)"); abertos.Add(j.Nome); Esquecer(id, f); continue; }
                    // arquivo travado como somente leitura (dica comum no GTA V e no FiveM): destrava, muda e trava de novo
                    var atr = File.GetAttributes(f); bool trava = !Core.Simular && (atr & FileAttributes.ReadOnly) != 0;
                    if (trava) File.SetAttributes(f, atr & ~FileAttributes.ReadOnly);
                    try {
                    // abre para escrita antes de anotar qualquer coisa: pasta protegida pelo Windows ou arquivo em uso param aqui, sem deixar rastro
                    if (!Core.Simular) using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) { }
                    bool pendente = ja != null;
                    string bk = pendente && !string.IsNullOrEmpty(ja.Antes) ? ja.Antes : Path.Combine(Core.Base, "jogos-original", Regex.Replace(j.Nome, @"\W", "") + "_" + Math.Abs(f.ToLowerInvariant().GetHashCode()) + Path.GetExtension(f));
                    if (!Core.Simular && (!pendente || !File.Exists(bk)))
                        try { Directory.CreateDirectory(Path.GetDirectoryName(bk)); if (File.Exists(bk)) File.SetAttributes(bk, FileAttributes.Normal); File.Copy(f, bk, true); File.SetAttributes(bk, FileAttributes.Normal); }
                        catch (Exception e) { Core.Log("   " + j.Nome + ": não deu para guardar o original (" + e.Message + "); pulado"); continue; }
                    var donas = new List<string>(); if (pendente) { donas.Add(ja.Item); if (ja.Tambem != null) donas.AddRange(ja.Tambem); }
                    Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = pendente ? ja.Alvo : f, Nome = pendente ? ja.Nome : "jogo:" + j.Nome, Antes = bk, Existia = true });
                    if (!pendente) nasceu = Core.Find("arquivo", f, "jogo:" + j.Nome);
                    if (Core.Simular) { Core.Log("   [simulação] " + j.Nome + ": config de desempenho em " + f); feitos++; continue; }
                    // a marca é o original com tudo que o app mudou: é ela que diz, na hora de desfazer, quais linhas são do app
                    string marca = bk + ".app"; Encoding e1; bool soma = pendente && File.Exists(marca);
                    if (soma) Absorver(bk, marca, antes, depois);
                    string mudado = Ler(soma ? marca : bk, out e1);
                    if (!soma) foreach (var o in donas) { var d = DoArquivo(o, f); if (d != null) mudado = d.Trocar(mudado); }
                    File.WriteAllText(marca, j.Trocar(mudado), enc);
                    Gravar(f, depois, enc); nasceu = null;
                    Core.Log("   " + j.Nome + ": config de desempenho aplicada (original guardado" + (trava ? "; o arquivo continua travado como somente leitura" : "") + ")"); feitos++; Ver(id, f);
                    } finally { if (trava) File.SetAttributes(f, atr); }
                }
                catch (Exception e) { Esquecer(id, f); Core.Log("   aviso: " + j.Nome + ": não deu para mudar (" + e.Message + "); segui para o próximo"); falhou = j.Nome + ": " + e.Message;
                    // não gravou nada: sai do backup, senão o cartão apareceria ligado sem ter mudado o jogo
                    try { if (nasceu != null && File.ReadAllBytes(f).SequenceEqual(File.ReadAllBytes(nasceu.Antes))) { Core.Backup.Remove(nasceu); Core.SalvarBackup(); } } catch { }
                } }
            }
            if ((feitos > 0 || segura) && id == "configjogos" && (!soNovos || !File.Exists(ConfigArq)) && !Core.Simular) try { Directory.CreateDirectory(Path.GetDirectoryName(ConfigArq)); File.WriteAllText(ConfigArq, an.Fraco ? "fraco" : "normal"); } catch { }
            // item que já vale em outros jogos não vira erro por causa de um arquivo que sempre falha; o aviso fica no registro
            if (feitos == 0 && falhou != null && !Core.Backup.Any(m => m.Item == id || (m.Tambem != null && m.Tambem.Contains(id)))) throw new Exception("nada foi mudado: " + falhou);
            // não mudou nada porque o jogo está aberto ou o arquivo está travado: não pode aparecer como ativada
            if (!soNovos && ((feitos > 0 && abertos.Count > 0) || falhou != null)) Otim.Parcial = Otim.PARCIAL + (abertos.Count > 0 ? (abertos.Distinct().Count() == 1 ? "faltou " : "faltaram ") + string.Join(", ", abertos.Distinct()) + (abertos.Distinct().Count() == 1 ? ", que estava aberto" : ", que estavam abertos") + ". Feche e otimize de novo, ou desligue e ligue aqui" : "faltou " + falhou);
            if (feitos == 0 && abertos.Count > 0) throw new Exception("nada foi mudado: feche " + string.Join(", ", abertos.Distinct()) + " e ligue de novo");
            // os de "todos os jogos" ficam ligados esperando o jogo aparecer; os de um jogo só não podem dizer que estão ativos
            if (feitos == 0 && iguais == 0 && !soNovos && !Core.Simular && !DE_JOGOS.Contains(id)) throw new Exception("nada foi mudado: não achei a config do jogo. Abra o jogo uma vez, feche e ligue de novo");
            if (feitos == 0 && iguais == 0) Core.Log("   nenhum dos jogos suportados tem config para mudar neste PC (o arquivo aparece depois de abrir o jogo uma vez)");
            if (id != "gtafivem") return;
            // aviso: mods no GTA V (ASI, scripts) dão ban no GTA Online
            foreach (var p in Jogos.Pastas(an).Where(p => Regex.IsMatch(Path.GetFileName(p), "(?i)^Grand Theft Auto V")))
                if (File.Exists(Path.Combine(p, "dinput8.dll")) || Directory.GetFiles(p, "*.asi").Length > 0)
                    Core.Log("   ATENÇÃO: o GTA V tem mods (ASI/dinput8). Não entre no GTA Online com eles: dá ban.");
        }
    }
}
