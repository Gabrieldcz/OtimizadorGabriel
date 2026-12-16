// FiveM: citizen leve para PC fraco. O app não traz arquivo de jogo nenhum: baixa os originais do GTA V de um repositório público,
// confere cada um e só diminui números neles. Vai em FiveM.app\citizen\common, a pasta que o FiveM põe por cima dos arquivos do jogo.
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
        internal static string App()
        {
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

        // ciclo do dia: 13 horários por linha. Os valores novos ficam dentro do que o próprio jogo usa em algum clima.
        internal static string Clima(string s)
        {
            Action<string, Func<double, double>> m = (tag, f) =>
                s = Regex.Replace(s, "(<" + tag + ">)([^<]*)(</" + tag + ">)", x => x.Groups[1].Value + " " + string.Join(" ", x.Groups[2].Value.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(v => F(f(N(v))))) + x.Groups[3].Value);
            foreach (var t in new[] { "light_ray_mult", "fogray_intensity", "fogvolume_density_scalar", "cloud_shadow_opacity", "Lensflare_visibility", "postfx_noise", "dof_blur_far", "dof_blur_mid" }) m(t, v => 0); // raios de luz, neblina volumétrica, reflexo da lente e desfoque
            m("dir_shadow_num_cascades", v => Math.Min(v, 3)); m("dir_shadow_distance_multiplier", v => Math.Min(v, 0.7));
            foreach (var t in new[] { "lod_mult_hd", "lod_mult_orphanhd" }) m(t, v => v * 0.75); // o objeto detalhado dá lugar ao simples mais perto
            m("lodlight_range_mult", v => v * 0.6);
            m("water_reflection_far_clip", v => Math.Min(v, 2000)); m("reflection_slod_range_end", v => Math.Min(v, 300));
            return s;
        }

        // grama e entulho que o jogo espalha no chão
        internal static string Vegetacao(string s)
        {
            s = Regex.Replace(s, "(<(Density|DensityRange) value=\")([\\d.]+)(\")", x => x.Groups[1].Value + (N(x.Groups[3].Value) * 0.4).ToString("0.000000", CultureInfo.InvariantCulture) + x.Groups[4].Value);
            return Regex.Replace(s, "(<MinDistance value=\")([\\d.]+)(\" />\\s*<MaxDistance value=\")([\\d.]+)(\")", x =>
            {
                double min = N(x.Groups[2].Value), max = N(x.Groups[4].Value);
                return x.Groups[1].Value + x.Groups[2].Value + x.Groups[3].Value + Math.Min(max, Math.Max(min + 5, max / 2)).ToString("0.000000", CultureInfo.InvariantCulture) + x.Groups[5].Value;
            });
        }

        static readonly string[][] LUZES = {
            // carro e pessoa detalhados só de perto
            new[] { "car.lod.distance.high", "25" }, new[] { "car.lod.distance.low", "120" }, new[] { "ped.lod.distance.high", "15" }, new[] { "ped.lod.distance.medium", "30" }, new[] { "ped.lod.distance.low", "60" },
            // sombra e brilho das sirenes, lanternas e holofotes: o que derruba o FPS em perseguição com muita polícia
            new[] { "car.sirens.ShadowFade", "1" }, new[] { "car.sirens.SpecularFade", "5" }, new[] { "pedlight.shadowFade", "1" }, new[] { "pedFpslight.shadowFade", "1" },
            new[] { "defaultsearchlight.mainLightInfo.shadow", "0" }, new[] { "helisearchlight.mainLightInfo.shadow", "0" }, new[] { "boatsearchlight.mainLightInfo.shadow", "0" },
            new[] { "car.headlights.volume.intensityscale", "0" },
            new[] { "car.coronas.BeginEnd", "150" }, new[] { "car.coronas.CutoffStart", "140" }, new[] { "car.coronas.CutoffEnd", "150" }, new[] { "trafficLight.farFadeStart", "70" }, new[] { "trafficLight.farFadeEnd", "85" },
            new[] { "rain.NumberParticles", "6000" }
        };
        internal static string Luzes(string s)
        {
            foreach (var l in LUZES) s = Regex.Replace(s, @"(?im)^([ \t]*" + Regex.Escape(l[0]) + @"[ \t]+)(-?[\d.]+)", x => N(x.Groups[2].Value) > N(l[1]) ? x.Groups[1].Value + l[1] : x.Value);
            return s;
        }

        static string Sha(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        public static void CitizenLeve(string id)
        {
            string app = App(); if (app == null) throw new Exception("o FiveM não está neste PC");
            if (Core.Simular) { Core.Registrar(new Mudanca { Item = id, Tipo = "citizen", Alvo = app, Nome = "citizen", Existia = false }); Core.Log("   [simulação] poria a citizen leve em " + app); return; }
            if (Aberto()) throw new Exception("feche o FiveM e ligue de novo");
            string dados = Path.Combine(app, @"citizen\common\data"), guarda = Path.Combine(Core.Base, "fivem-original");
            // tudo é baixado, conferido e gerado antes de encostar no FiveM
            var novos = new Dictionary<string, byte[]>(); var latin = Encoding.GetEncoding(28591); // ida e volta byte a byte
            string tmp = Path.Combine(Core.Base, "fivem-baixado.tmp");
            foreach (var o in ORIGINAIS)
            {
                NvidiaExtra.BaixarArquivo(FONTE + o[0], tmp, o[0]);
                var b = File.ReadAllBytes(tmp); File.Delete(tmp);
                if (Sha(b) != o[1]) throw new Exception("o arquivo " + o[0] + " baixado não é o original (SHA-256 diferente); nada foi mudado");
                string s = latin.GetString(b), n = o[0].StartsWith("timecycle") ? Clima(s) : o[0].StartsWith("materials") ? Vegetacao(s) : Luzes(s);
                novos[o[0].Replace('/', '\\')] = latin.GetBytes(n);
            }
            // quem já usa uma citizen modificada: os arquivos dela ficam guardados e voltam ao desligar
            int tinha = 0; bool jaLigada = Core.Backup.Any(x => x.Tipo == "citizen" && string.Equals(x.Alvo, app, StringComparison.OrdinalIgnoreCase)); // aplicar de novo não pode guardar a leve como se fosse a original
            if (!jaLigada) foreach (var n in novos.Keys)
            {
                string alvo = Path.Combine(dados, n), bk = Path.Combine(guarda, n);
                if (!File.Exists(alvo)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(bk)); File.Copy(alvo, bk, true); tinha++;
            }
            Core.Registrar(new Mudanca { Item = id, Tipo = "citizen", Alvo = app, Nome = "citizen", Antes = guarda, Existia = tinha > 0 });
            foreach (var n in novos)
            {
                string alvo = Path.Combine(dados, n.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(alvo)); File.WriteAllBytes(alvo, n.Value);
            }
            Core.Log("   citizen leve pronta: " + novos.Count + " arquivos" + (tinha > 0 ? " (" + tinha + " da sua citizen anterior ficaram guardados)" : ""));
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
            string dados = Path.Combine(m.Alvo, @"citizen\common\data");
            if (!Directory.Exists(dados)) { Core.Log("   o FiveM não está mais em " + m.Alvo + "; nada para voltar"); return true; }
            foreach (var o in ORIGINAIS)
            {
                string n = o[0].Replace('/', '\\'), alvo = Path.Combine(dados, n), bk = string.IsNullOrEmpty(m.Antes) ? null : Path.Combine(m.Antes, n);
                if (bk != null && File.Exists(bk)) File.Copy(bk, alvo, true); else if (File.Exists(alvo)) File.Delete(alvo);
            }
            foreach (var p in new[] { "timecycle", "materials" }) { string d = Path.Combine(dados, p); if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); }
            if (!string.IsNullOrEmpty(m.Antes) && Directory.Exists(m.Antes)) Directory.Delete(m.Antes, true);
            return true;
        }
    }
}
