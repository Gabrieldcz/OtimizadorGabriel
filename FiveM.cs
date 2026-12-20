// FiveM: citizen massinha (luz chapada, sem brilho, imagem limpa) para PC fraco. O app não traz arquivo de jogo nenhum: baixa os originais do GTA V de um repositório público,
// confere cada um e só muda números neles. Vai em FiveM.app\citizen\common, a pasta que o FiveM põe por cima dos arquivos do jogo.
// Servidor com modo puro (sv_pureLevel) ignora essa pasta: lá o jogo fica igual ao normal, sem erro e sem punição.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace REIOtimizador
{
    public static class FiveM
    {
        const string FONTE = "https://raw.githubusercontent.com/robi29/VisualV/5807891caadc0b3054d276918b9621580c5902a9/original%20files/update.rpf/common/data/";
        // arquivo, SHA-256 do original
        static readonly string[][] ORIGINAIS = {
            new[] { "materials/procedural.meta", "08733423b0b4823733c6d69f3085b7c76c6fa884f3a82d204358df075d24e40d" },
            new[] { "visualsettings.dat", "017339f8483ff2a75f62468de107a1f973f237044b7850c209d59059f90c3fc3" },
            new[] { "timecycle/w_blizzard.xml", "a7fa957874a99f335d678f4e9b20de9f0b5e5933eb5933981033d9f3e7a4f334" },
            new[] { "timecycle/w_clear.xml", "ecee0c37356c5209eb2178a7e12409e9395ba743bd1d8a72d5575bc92092954b" },
            new[] { "timecycle/w_clearing.xml", "547acc8b004c22f2bd110698b7a33348da239c50e34f6b9a9caaa0501bb7e4cc" },
            new[] { "timecycle/w_clouds.xml", "3c6de411b47d0450da35daf2fad7aae03eaa300463da68e206c5985a216fc095" },
            new[] { "timecycle/w_extrasunny.xml", "2cdfd7b479707d86887c801f8cb0305c560553d278bd14139c0d4bcb075153a3" },
            new[] { "timecycle/w_foggy.xml", "4e0da9b844f79c63603745f28fcb729b03342a64c44a90975db68e0e1d54a8c0" },
            new[] { "timecycle/w_halloween.xml", "793284ece5f8dfd33a3a53cb38ecc716d1efb0d82cd76d2a278139d5a43b2046" },
            new[] { "timecycle/w_neutral.xml", "5829357920ad4825646c435ae6d1c5be6ae1f442d77341d0094e9e68a7d83009" },
            new[] { "timecycle/w_overcast.xml", "69b20dde3108cd1ec15f215d8f9f8d09a17574d006d2e1f2d6d7ff6210b6962b" },
            new[] { "timecycle/w_rain.xml", "b7744cc5dcf9ef4a089b8712e522d5a9afe0bd3c7953641dba92254634bc861f" },
            new[] { "timecycle/w_rainhalloween.xml", "a38045abd038b67d2851761444da5ee157e2ecb04c5210baa45d12e58628c99b" },
            new[] { "timecycle/w_smog.xml", "165351566c8dbf8330a3dbd659cc74e2d9ab275c8bee5f46150cb83d8ecaabf2" },
            new[] { "timecycle/w_snow.xml", "bd1104bbbf998fdd32c3d9c118ff381ce8520a20912fdef3c121d1b57c8fc3f6" },
            new[] { "timecycle/w_snowhalloween.xml", "31bc71815010de42751de7b12372f23356ca04a0ceaa64032e7801a2fd26621f" },
            new[] { "timecycle/w_snowlight.xml", "29fe7592c4f6b815b8108a82bea6a1379e0f28145877440896e374fed15e7687" },
            new[] { "timecycle/w_thunder.xml", "4ba66864225ddfbde862641057d227d0f451cbd138359ab76767f8d57ec72e26" },
            new[] { "timecycle/w_xmas.xml", "77181b3da70d50ccf4850f642ff41de2e90f68741df2f2317cc3a5123c218315" }
        };

        // onde o FiveM está: o endereço que ele mesmo grava ao instalar e ao abrir, e o padrão
        internal static string PastaTeste; // só nos testes
        internal static string App()
        {
            if (PastaTeste != null) return PastaTeste;
            string tipo, v; var r = new List<string>();
            if (Core.RegGet("HKCU", @"SOFTWARE\CitizenFX\FiveM", "Last Run Location", out tipo, out v)) r.Add(v);
            if (Core.RegGet("HKCU", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\CitizenFX_FiveM", "InstallLocation", out tipo, out v)) r.Add(v);
            r.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM"));
            foreach (var p in r.Where(x => !string.IsNullOrEmpty(x)).Select(x => x.Trim('"', ' ').TrimEnd('\\', '/')))
                foreach (var c in new[] { p, Path.Combine(p, "FiveM.app") })
                    try { if (Directory.Exists(Path.Combine(c, @"citizen\common\data"))) return c; } catch { }
            return null;
        }
        public static string Motivo() { return App() == null ? "o FiveM não está neste PC (ou nunca foi aberto)" : null; }
        static bool Aberto() { return Process.GetProcesses().Any(p => p.ProcessName.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase)); }

        static double N(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
        static string F(double v) { return v.ToString("0.0000", CultureInfo.InvariantCulture); }

        // ciclo do dia: 13 horários por linha. Os valores novos ficam dentro do que o próprio jogo usa em algum clima ou interior.
        internal static string Clima(string s)
        {
            Action<string, Func<double, double>> m = (tag, f) =>
                s = Regex.Replace(s, "(<" + tag + ">)([^<]*)(</" + tag + ">)", x => x.Groups[1].Value + " " + string.Join(" ", x.Groups[2].Value.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(v => F(f(N(v))))) + x.Groups[3].Value);
            foreach (var t in new[] { "light_ray_mult", "fogray_intensity", "fogvolume_density_scalar", "cloud_shadow_opacity", "Lensflare_visibility", "postfx_noise", "dof_blur_far", "dof_blur_mid", // raios de luz, neblina volumétrica, reflexo da lente e desfoque
                "postfx_intensity_bloom", "lens_artefacts_intensity", "postfx_vignetting_intensity", "hh_minIntensity", "hh_maxIntensity", // brilho estourado, borda escura e ar tremendo de calor
                "water_reflection", "water_foam_intensity_mult", "cloud_shadow_density" }) m(t, v => 0);
            foreach (var t in new[] { "no_rain", "no_gpu_fx" }) m(t, v => 1); // chuva e neve caindo: o clima muda, as gotas não são desenhadas
            m("dir_shadow_num_cascades", v => Math.Min(v, 2)); foreach (var t in new[] { "dir_shadow_distance_multiplier", "shadow_distance_mult" }) m(t, v => Math.Min(v, 0.1));
            // lod_mult fica como é: ele dá mais FPS, mas encurta até onde se vê jogador. Só muda pelos cartões de visão (Visao, abaixo), que a pessoa escolhe.
            // Os lod_mult_hd, orphanhd, lod e slod não mudam nada na tela nem no FPS (medido no FiveM, build 3258).
            m("far_clip", v => Math.Min(v, 1500)); m("lodlight_range_mult", v => v * 0.4);
            m("water_reflection_far_clip", v => Math.Min(v, 250)); m("water_specular_intensity", v => Math.Min(v, 3));
            foreach (var t in new[] { "reflection_lod_range_end", "reflection_slod_range_start", "reflection_slod_range_end", "reflection_interior_range" }) m(t, v => Math.Min(v, 0)); // o mapa não é desenhado de novo só para o reflexo
            m("reflection_hdr_mult", v => Math.Min(v, 0.4));
            // o visual de massinha: menos sol direto e mais luz por igual, então nada fica preto na sombra nem estourado na claridade. A lua fica como é
            m("light_dir_mult", v => v > 1 ? Math.Max(1, v * 0.7) : v); foreach (var t in new[] { "light_natural_amb_down_intensity", "light_natural_amb_up_intensity" }) m(t, v => v < 0.1 ? v * 3 : Math.Max(v, Math.Min(v * 1.25, 8.5))); // à noite a sombra clareia mais
            m("light_ped_rim_mult", v => Math.Min(v, 0.3)); m("postfx_desaturation", v => v < 0.9 ? v : Math.Max(v, 1.08)); // 1 = cor normal
            return s;
        }

        // grama e entulho que o jogo espalha no chão
        internal static string Vegetacao(string s)
        {
            s = Regex.Replace(s, "(<(Density|DensityRange) value=\")([\\d.]+)(\")", x => x.Groups[1].Value + (N(x.Groups[3].Value) * 0.1).ToString("0.000000", CultureInfo.InvariantCulture) + x.Groups[4].Value);
            return Regex.Replace(s, "(<MinDistance value=\")([\\d.]+)(\" />\\s*<MaxDistance value=\")([\\d.]+)(\")", x =>
            {
                double min = N(x.Groups[2].Value), max = N(x.Groups[4].Value);
                return x.Groups[1].Value + x.Groups[2].Value + x.Groups[3].Value + Math.Min(max, Math.Max(min + 5, max / 3)).ToString("0.000000", CultureInfo.InvariantCulture) + x.Groups[5].Value;
            });
        }

        static readonly string[][] LUZES = {
            // carro e pessoa detalhados só de perto. Menos que isto rende ~1% e arrisca roupa e carro de servidor sem modelo simples
            new[] { "car.lod.distance.high", "15" }, new[] { "car.lod.distance.low", "80" }, new[] { "ped.lod.distance.high", "10" }, new[] { "ped.lod.distance.medium", "20" }, new[] { "ped.lod.distance.low", "50" },
            // a luz continua chegando longe (dá para ver gente à noite); só a sombra, o brilho e o volume dela saem
            new[] { "lights.cutoff.shadow.distance", "1" }, new[] { "lights.cutoff.specular.distance", "1" }, new[] { "lights.cutoff.volumetric.distance", "1" },
            // sombra e brilho das sirenes, lanternas e holofotes: o que derruba o FPS em perseguição com muita polícia
            new[] { "car.sirens.ShadowFade", "1" }, new[] { "car.sirens.SpecularFade", "1" }, new[] { "pedlight.shadowFade", "1" }, new[] { "pedFpslight.shadowFade", "1" }, new[] { "pedlight.specularFade", "1" }, new[] { "pedFpslight.specularFade", "1" },
            new[] { "defaultsearchlight.mainLightInfo.shadow", "0" }, new[] { "helisearchlight.mainLightInfo.shadow", "0" }, new[] { "boatsearchlight.mainLightInfo.shadow", "0" },
            new[] { "car.headlights.volume.intensityscale", "0" },
            new[] { "car.coronas.BeginEnd", "100" }, new[] { "car.coronas.CutoffStart", "90" }, new[] { "car.coronas.CutoffEnd", "100" }, new[] { "trafficLight.farFadeStart", "70" }, new[] { "trafficLight.farFadeEnd", "85" },
            new[] { "rain.NumberParticles", "1024" }
        };
        internal static string Luzes(string s)
        {
            foreach (var l in LUZES) s = Regex.Replace(s, @"(?im)^([ \t]*" + Regex.Escape(l[0]) + @"[ \t]+)(-?[\d.]+)", x => N(x.Groups[2].Value) > N(l[1]) ? x.Groups[1].Value + l[1] : x.Value);
            return s;
        }

        // até onde se vê jogador: o jogo desenha gente até 300 m x lod_mult e carro até 500 m x lod_mult. O original é 1.0 em todo clima, então voltar é pôr 1.0 de novo
        internal static string ComVisao(string s, double v)
        {
            return Regex.Replace(s, "(<lod_mult>)([^<]*)(</lod_mult>)", x => x.Groups[1].Value + Regex.Replace(x.Groups[2].Value, @"[\d.]+", F(v)) + x.Groups[3].Value);
        }
        static Mudanca Ligada(string tipo, string app) { return Core.Backup.FirstOrDefault(x => x.Tipo == tipo && string.Equals(x.Alvo, app, StringComparison.OrdinalIgnoreCase)); }
        // a pessoa mudou o FiveM de pasta com os arquivos do app dentro: os registros vão junto, senão desligar não desfaz e religar guarda a massinha como se fosse a original
        static void Seguir(Mudanca c)
        {
            if (Core.Simular || c == null || string.IsNullOrEmpty(c.Antes) || Directory.Exists(Path.Combine(c.Alvo, @"citizen\common\data"))) return;
            string app = App(); if (app == null || string.Equals(app, c.Alvo, StringComparison.OrdinalIgnoreCase)) return;
            string dados = Path.Combine(app, @"citizen\common\data");
            if (!LerIndice(c.Antes).Any(p => { string f = Path.Combine(dados, p.Key); return File.Exists(f) && p.Value.Shas.Contains(Sha(File.ReadAllBytes(f))); })) return; // FiveM novo, sem nada do app
            Core.Log("   o FiveM mudou de " + c.Alvo + " para " + app + " com os arquivos do app dentro; sigo na pasta nova");
            foreach (var v in Core.Backup.Where(x => x.Tipo == "fivemvisao" && string.Equals(x.Alvo, c.Alvo, StringComparison.OrdinalIgnoreCase))) v.Alvo = app;
            c.Alvo = app; Core.SalvarBackup();
        }
        static void SeguirTudo() { foreach (var c in Core.Backup.Where(x => x.Tipo == "citizen").ToList()) Seguir(c); }
        static double VisaoLigada(string app) { var m = Ligada("fivemvisao", app); return m == null ? 1 : N(m.Depois) / 300; }

        public static void Visao(string id, int metros)
        {
            string app = App(); if (app == null) throw new Exception("o FiveM não está neste PC");
            if (!Core.Simular)
            {
                if (Aberto()) throw new Exception("feche o FiveM e ligue de novo");
                SeguirTudo();
                var c = Ligada("citizen", app); if (c == null && Core.Backup.Any(x => x.Tipo == "citizen")) throw new Exception("o FiveM mudou de pasta; desligue e ligue de novo \"FiveM: citizen massinha\" e depois este cartão");
                if (c == null || string.IsNullOrEmpty(c.Antes)) throw new Exception("ligue antes \"FiveM: citizen massinha\": a distância vai nos arquivos dela");
                int meus = PorVisao(c, 1, true), total = ORIGINAIS.Count(o => o[0].StartsWith("timecycle")); if (meus == 0) throw new Exception("os arquivos da citizen massinha foram trocados; desligue e ligue ela de novo antes");
                SemVisao(id); Core.Registrar(new Mudanca { Item = id, Tipo = "fivemvisao", Alvo = c.Alvo, Nome = "visão de " + metros + " m", Depois = metros.ToString(), Existia = true });
                if (Otim.Est != null) { if (!Otim.Est.Ativos.Contains(id)) Otim.Est.Ativos.Add(id); Core.SalvarEstado(Otim.Est); } // antes dos arquivos: fechando o app no meio, o cartão certo continua ligado
                PorVisao(c, metros / 300.0, false); Core.Log("   jogadores aparecem até " + metros + " m: " + meus + " de " + total + " climas" + (meus < total ? "; os outros foram trocados por outra citizen e ficaram como estão" : ""));
                return;
            }
            SemVisao(id); Core.Registrar(new Mudanca { Item = id, Tipo = "fivemvisao", Alvo = app, Nome = "visão de " + metros + " m", Depois = metros.ToString(), Existia = true });
            Core.Log("   [simulação] jogadores apareceriam até " + metros + " m");
        }
        // uma distância por vez: ligar uma tira a outra, e sem a citizen não fica nenhuma
        public static void SemVisao(string menos)
        {
            foreach (var m in Core.Backup.Where(x => x.Tipo == "fivemvisao" && x.Item != menos).ToList()) { Core.Log("   saiu: " + m.Nome); Core.Backup.Remove(m); if (Otim.Est != null) Otim.Est.Ativos.Remove(m.Item); }
            Core.SalvarBackup();
        }
        // só mexe no que ainda é do app. Devolve quantos arquivos de clima são dele
        static int PorVisao(Mudanca c, double v, bool soConta)
        {
            string dados = Path.Combine(c.Alvo, @"citizen\common\data"); var ind = LerIndice(c.Antes); var novos = new Dictionary<string, byte[]>(); var latin = Encoding.GetEncoding(28591); int meus = 0;
            foreach (var p in ind.Where(x => x.Key.StartsWith("timecycle", StringComparison.OrdinalIgnoreCase)))
            {
                string f = Path.Combine(dados, p.Key); if (!File.Exists(f)) continue;
                var b = File.ReadAllBytes(f); if (!p.Value.Shas.Contains(Sha(b))) continue;
                meus++; if (soConta) continue;
                var n = latin.GetBytes(ComVisao(latin.GetString(b), v)); string sha = Sha(n);
                if (!p.Value.Shas.Contains(sha)) p.Value.Shas.Add(sha);
                novos[f] = n;
            }
            if (novos.Count == 0) return meus;
            GravarIndice(c.Antes, ind); foreach (var n in novos) Por(n.Key, n.Value); // o índice primeiro: parando no meio, o app ainda sabe o que é dele
            return meus;
        }
        public static bool DesfazerVisao(Mudanca m)
        {
            if (Aberto()) { Core.Log("   o FiveM está aberto: feche e tente de novo"); return false; }
            SeguirTudo();
            if (Core.DiscoAusente(m.Alvo)) { Core.Log("   o disco do FiveM não está ligado: conecte e tente de novo"); return false; }
            var c = Ligada("citizen", m.Alvo); if (c != null && !string.IsNullOrEmpty(c.Antes)) PorVisao(c, 1, false);
            return true;
        }

        static string Sha(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        public static void CitizenLeve(string id)
        {
            string app = App(); if (app == null) throw new Exception("o FiveM não está neste PC");
            if (Core.Simular) { Core.Registrar(new Mudanca { Item = id, Tipo = "citizen", Alvo = app, Nome = "citizen", Existia = false }); Core.Log("   [simulação] poria a citizen massinha em " + app); return; }
            if (Aberto()) throw new Exception("feche o FiveM e ligue de novo");
            SeguirTudo();
            string dados = Path.Combine(app, @"citizen\common\data");
            // tudo é baixado, conferido e gerado antes de encostar no FiveM
            var novos = new Dictionary<string, byte[]>(); var latin = Encoding.GetEncoding(28591); // ida e volta byte a byte
            string tmp = Path.Combine(Core.Base, "fivem-baixado.tmp");
            foreach (var o in ORIGINAIS)
            {
                NvidiaExtra.BaixarArquivo(FONTE + o[0], tmp, o[0]);
                var b = File.ReadAllBytes(tmp); File.Delete(tmp);
                if (Sha(b) != o[1]) throw new Exception("o arquivo " + o[0] + " baixado não é o original (SHA-256 diferente); nada foi mudado");
                string s = latin.GetString(b), n = o[0].StartsWith("timecycle") ? ComVisao(Clima(s), VisaoLigada(app)) : o[0].StartsWith("materials") ? Vegetacao(s) : Luzes(s);
                novos[o[0].Replace('/', '\\')] = latin.GetBytes(n);
            }
            // cada vez que liga tem a própria pasta de guarda; ligar de novo com ela já ligada usa a mesma
            var ja = Core.Backup.FirstOrDefault(x => x.Tipo == "citizen" && string.Equals(x.Alvo, app, StringComparison.OrdinalIgnoreCase));
            string guarda = ja != null && !string.IsNullOrEmpty(ja.Antes) ? ja.Antes : Path.Combine(Core.Base, "fivem-original", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var ind = LerIndice(guarda); int tinha = 0;
            foreach (var n in novos)
            {
                string alvo = Path.Combine(dados, n.Key), bk = Path.Combine(guarda, n.Key); Posto p;
                if (!ind.TryGetValue(n.Key, out p)) ind[n.Key] = p = new Posto();
                if (File.Exists(alvo) && !p.Shas.Contains(Sha(File.ReadAllBytes(alvo)))) // arquivo da pessoa: fica guardado e volta ao desligar
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(bk)); Destravar(bk); File.Copy(alvo, bk, true); p.Travado = Destravar(bk); tinha++;
                }
                string sha = Sha(n.Value); if (!p.Shas.Contains(sha)) p.Shas.Add(sha);
            }
            Directory.CreateDirectory(guarda);
            GravarIndice(guarda, ind);
            Core.Registrar(new Mudanca { Item = id, Tipo = "citizen", Alvo = ja != null ? ja.Alvo : app, Nome = "citizen", Antes = guarda, Existia = tinha > 0 });
            foreach (var n in novos) Por(Path.Combine(dados, n.Key), n.Value);
            Core.Log("   citizen massinha pronta: " + novos.Count + " arquivos" + (tinha > 0 ? " (" + tinha + " da sua citizen anterior ficaram guardados)" : ""));
        }

        // o que o app pôs em cada arquivo (SHA-256): ao desligar, só mexe no que ainda é dele
        const string INDICE = "indice.txt";
        class Posto { public bool Travado; public List<string> Shas = new List<string>(); }
        static Dictionary<string, Posto> LerIndice(string guarda)
        {
            var r = new Dictionary<string, Posto>(StringComparer.OrdinalIgnoreCase); string f = Path.Combine(guarda, INDICE);
            if (File.Exists(f)) foreach (var l in File.ReadAllLines(f).Select(x => x.Split('|')).Where(x => x.Length == 3)) r[l[0]] = new Posto { Travado = l[1] == "1", Shas = l[2].Split(',').ToList() };
            return r;
        }
        static void GravarIndice(string guarda, Dictionary<string, Posto> ind) { Por(Path.Combine(guarda, INDICE), Encoding.UTF8.GetBytes(string.Join("\r\n", ind.Select(x => x.Key + "|" + (x.Value.Travado ? "1" : "0") + "|" + string.Join(",", x.Value.Shas))) + "\r\n")); }
        static bool Destravar(string f)
        {
            if (!File.Exists(f)) return false; var a = File.GetAttributes(f); if ((a & FileAttributes.ReadOnly) == 0) return false;
            File.SetAttributes(f, a & ~FileAttributes.ReadOnly); return true;
        }
        // troca o arquivo de uma vez: faltando disco ou luz no meio, fica o de antes inteiro
        static void Por(string alvo, byte[] b)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(alvo)); string tmp = alvo + ".otimizador";
            try { File.WriteAllBytes(tmp, b); Destravar(alvo); if (File.Exists(alvo)) File.Replace(tmp, alvo, null); else File.Move(tmp, alvo); }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        // cópia dos mapas, carros e roupas de cada servidor visitado; o FiveM baixa de novo ao entrar. game-storage (o jogo) e nui-storage (logins) ficam.
        public static void LimparCache(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] apagaria o cache de servidores do FiveM"); return; }
            string app = App(); if (app == null) { Core.Log("   o FiveM não está neste PC; nada para limpar"); return; }
            if (Aberto()) throw new Exception("feche o FiveM e limpe de novo");
            long t = 0; string dados = Path.Combine(app, "data");
            if (Directory.Exists(dados)) foreach (var p in Directory.GetDirectories(dados, "server-cache*")) t += Core.LimparConteudo(p);
            Core.Log("   cache de servidores do FiveM: " + Core.MB(t) + " liberados"); Otim.Resumo(id, t);
        }

        public static bool Desfazer(Mudanca m)
        {
            if (Aberto()) { Core.Log("   o FiveM está aberto: feche e tente de novo"); return false; }
            Seguir(m);
            if (Core.DiscoAusente(m.Alvo)) { Core.Log("   o disco do FiveM não está ligado: conecte e tente de novo"); return false; }
            string dados = Path.Combine(m.Alvo, @"citizen\common\data");
            if (!Directory.Exists(dados)) { Core.Log("   o FiveM não está mais em " + m.Alvo + "; nada para voltar"); return true; }
            bool sobrou = false; var ind = m.Antes == null ? new Dictionary<string, Posto>() : LerIndice(m.Antes);
            if (ind.Count == 0 && m.Antes != null && Directory.Exists(m.Antes)) // índice perdido: devolve o que foi guardado e não apaga a guarda
                foreach (var bk in Directory.GetFiles(m.Antes, "*", SearchOption.AllDirectories).Where(x => !Path.GetFileName(x).StartsWith(INDICE, StringComparison.OrdinalIgnoreCase)))
                { Por(Path.Combine(dados, bk.Substring(m.Antes.Length).TrimStart('\\')), File.ReadAllBytes(bk)); sobrou = true; }
            foreach (var p in ind)
            {
                string alvo = Path.Combine(dados, p.Key), bk = Path.Combine(m.Antes, p.Key); bool tem = File.Exists(bk);
                if (File.Exists(alvo))
                {
                    string sha = Sha(File.ReadAllBytes(alvo));
                    if (!p.Value.Shas.Contains(sha)) // outra citizen instalada depois, ou já voltou numa tentativa anterior
                    {
                        if (!tem || Sha(File.ReadAllBytes(bk)) != sha) { Core.Log("   " + p.Key + " foi trocado depois por outra citizen: ficou como está"); sobrou |= tem; }
                        continue;
                    }
                }
                if (tem) { Por(alvo, File.ReadAllBytes(bk)); if (p.Value.Travado) File.SetAttributes(alvo, File.GetAttributes(alvo) | FileAttributes.ReadOnly); }
                else if (File.Exists(alvo)) { Destravar(alvo); File.Delete(alvo); }
            }
            foreach (var p in new[] { "timecycle", "materials" }) { string d = Path.Combine(dados, p); if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); }
            if (sobrou) Core.Log("   os arquivos da sua citizen de antes continuam guardados em " + m.Antes);
            else try { if (m.Antes != null && Directory.Exists(m.Antes)) Directory.Delete(m.Antes, true); } catch { } // sobra de cópia não impede de desligar
            return true;
        }
    }
}
