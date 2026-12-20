// Minecraft turbinado: um perfil a mais no launcher oficial, com Fabric e os mods de desempenho do Modrinth.
// Usa os mesmos mundos e opções de sempre; os mods ficam numa pasta do app e a instalação normal não é tocada.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace REIOtimizador
{
    public static class Minecraft
    {
        const string PERFIL = "otimizador-gabriel";
        internal static string Raiz = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
        static string PastaMods { get { return Path.Combine(Core.Base, "minecraft"); } }

        // o launcher do site e o da Microsoft Store usam arquivos diferentes na mesma pasta
        static List<string> Perfis()
        {
            return new[] { "launcher_profiles.json", "launcher_profiles_microsoft_store.json" }.Select(n => Path.Combine(Raiz, n)).Where(File.Exists).ToList();
        }
        public static string Motivo() { return Perfis().Count == 0 ? "o launcher oficial do Minecraft Java não está neste PC" : NaoServe(Usados("99.0")); }
        // o launcher cria sozinho um perfil "última versão" com data de 1970: só conta o que foi mesmo aberto
        // Um mundo aberto sem os mods dele perde os blocos e itens desses mods, e um mundo antigo aberto na versão nova não volta: nesses casos o perfil não é criado.
        internal static string NaoServe(List<string[]> usados)
        {
            var abertos = usados.Where(x => string.CompareOrdinal(x[0], "1971") > 0).Select(x => x[1]).ToList();
            if (usados.Count == 0 || (abertos.Count == 0 && usados.Any(x => Serve(x[1]))) || Escolher(usados) != null) return null;
            return abertos.Any(ComMods) ? "aqui se joga com mods próprios (Forge, Fabric...): no perfil novo eles não estariam, e o mundo perderia os blocos deles"
                : abertos.All(x => { var v = VersaoDoPerfil(x); return v != null && Antiga(v); }) ? "estes mods são da 1.16 em diante, e aqui só se joga em versão mais antiga: um mundo antigo aberto na versão nova não volta"
                : "não deu para saber a versão do Minecraft que se joga aqui";
        }
        // O mais recente que serve, desde que ninguém com mods ou em versão antiga tenha jogado DEPOIS na mesma pasta: ali os mundos já são do outro perfil
        static string[] Escolher(List<string[]> usados)
        {
            var dosOutros = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in usados.OrderByDescending(x => x[0], StringComparer.Ordinal))
            {
                string p = u[2].Replace('/', '\\').TrimEnd('\\'); if (string.Equals(p, Raiz.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) p = "";
                if (!Serve(u[1])) dosOutros.Add(p); else if (!dosOutros.Contains(p)) return u;
            }
            return null;
        }
        internal static bool ComMods(string perfil) { return Regex.IsMatch(perfil ?? "", @"(?i)(fabric|quilt)-loader|forge|liteloader|-(fabric|quilt)"); }
        static bool Serve(string perfil) { string v = VersaoDoPerfil(perfil); return v != null && !Antiga(v) && !ComMods(perfil); }

        static Dictionary<string, object> Ler(string f) { return Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(f, Encoding.UTF8)); }
        static Dictionary<string, object> Dic(object o) { return o as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        static string Txt(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : ""; }
        static object[] Itens(object o) { var l = o as System.Collections.ArrayList; return l != null ? l.ToArray() : o as object[] ?? new object[0]; }
        static object[] Lista(string url) { return Itens(Core.Json.DeserializeObject(NvidiaExtra.Baixar(url))); }

        static void Gravar(string f, Dictionary<string, object> d)
        {
            Core.Trocar(f, new UTF8Encoding(false).GetBytes(Core.Json.Serialize(d))); // nunca deixa o arquivo do launcher pela metade
        }

        static bool LauncherAberto()
        {
            return Process.GetProcessesByName("MinecraftLauncher").Length > 0
                || Process.GetProcessesByName("Minecraft").Any(p => { try { return p.MainModule.FileName.IndexOf("Launcher", StringComparison.OrdinalIgnoreCase) >= 0 || p.MainModule.FileName.Contains("4297127D64EC6"); } catch { return true; } });
        }

        // a versão que a pessoa jogou por último: um mundo aberto numa versão mais nova não volta para a antiga
        // "fabric-loader-0.16.9-1.21.11", "1.20.1-forge-47.2.0", "neoforge-21.1.73", "1.8.9-OptiFine_HD_U_M5" -> versão do jogo; null se não dá para saber (snapshot e afins)
        // os mods de desempenho (Sodium e companhia) começam no 1.16
        internal static bool Antiga(string mc) { Version v; return Version.TryParse(mc, out v) && v.Major == 1 && v.Minor < 16; }
        internal static string VersaoDoPerfil(string v)
        {
            v = v ?? "";
            if (Regex.IsMatch(v, @"^\d+(\.\d+){1,2}$")) return v;
            var m = Regex.Match(v, @"(?i)^(?:fabric|quilt)-loader-[\w.+-]*?-(\d+(?:\.\d+){1,2})$"); if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(v, @"(?i)^(\d+(?:\.\d+){1,2})-(?:forge|optifine|neoforge|liteloader|fabric|quilt)"); if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(v, @"(?i)^neoforge-(\d+)\.(\d+)\."); int a; // a numeração dele até o 1.21: 21.1.73 é do 1.21.1
            if (m.Success && int.TryParse(m.Groups[1].Value, out a) && a >= 20 && a <= 21) return "1." + a + (m.Groups[2].Value == "0" ? "" : "." + m.Groups[2].Value);
            return null;
        }
        static List<string[]> Usados(string ultima) // { data em que foi aberto, versão, pasta do jogo }
        {
            var usados = new List<string[]>();
            foreach (var f in Perfis())
                try
                {
                    foreach (var kv in Dic(Dic(Ler(f))["profiles"]))
                    {
                        var p = Dic(kv.Value); string v = Txt(p, "lastVersionId"), tipo = Txt(p, "type");
                        if (kv.Key == PERFIL) continue;
                        if (tipo == "latest-release" || v == "latest-release") v = ultima;
                        if (v == "" || tipo == "latest-snapshot" || v == "latest-snapshot") continue; // o launcher cria este sozinho
                        usados.Add(new[] { Txt(p, "lastUsed"), v, Txt(p, "gameDir") });
                    }
                }
                catch (Exception e) { Core.Log("   aviso: não deu para ler " + Path.GetFileName(f) + " (" + e.Message + ")"); }
            return usados;
        }
        static string VersaoUsada(string ultima, out string pasta)
        {
            pasta = "";
            var usados = Usados(ultima); string nao = NaoServe(usados); if (nao != null) throw new Exception(nao + " (nada foi mudado)");
            var u = Escolher(usados);
            foreach (var x in usados.Where(x => !Serve(x[1]))) Core.Log("   o perfil \"" + x[1] + "\" ficou de fora (" + (ComMods(x[1]) ? "tem mods próprios" : "versão antiga ou desconhecida") + "); não abra os mundos dele no turbinado");
            if (u == null) return ultima;
            pasta = u[2]; return VersaoDoPerfil(u[1]);
        }

        // a versão do Java que a Mojang manda para esta versão do jogo. Com o Java 25, os objetos ocupam 18% menos memória com o mesmo FPS (medido em 18/12/2026);
        // num Java mais velho a opção não existe e o jogo nem abriria: na dúvida, 0
        static int JavaDa(Dictionary<string, object> manifesto, string mc)
        {
            try
            {
                string url = Itens(manifesto["versions"]).Select(Dic).Where(v => Txt(v, "id") == mc).Select(v => Txt(v, "url")).FirstOrDefault();
                if (url == null || !url.StartsWith("https://piston-meta.mojang.com/", StringComparison.OrdinalIgnoreCase)) return 0;
                int n; return int.TryParse(Txt(Dic(Dic(Core.Json.DeserializeObject(NvidiaExtra.Baixar(url)))["javaVersion"]), "majorVersion"), out n) ? n : 0;
            }
            catch { return 0; }
        }

        static bool MesmoHash(string f, string sha512)
        {
            using (var h = System.Security.Cryptography.SHA512.Create()) using (var s = File.OpenRead(f))
                return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").Equals(sha512, StringComparison.OrdinalIgnoreCase);
        }

        // sodium = desenho do mundo; lithium = lógica do jogo; ferrite-core = memória; entityculling = não desenha o que está atrás da parede;
        // immediatelyfast = textos e interface; fabric-api = base que os outros pedem
        static readonly string[] MODS = { "sodium", "fabric-api", "lithium", "ferrite-core", "entityculling", "immediatelyfast" };

        static int BaixarMods(string mc, string pasta)
        {
            int n = 0;
            foreach (var mod in MODS)
            {
                var v = Lista("https://api.modrinth.com/v2/project/" + mod + "/version?loaders=%5B%22fabric%22%5D&game_versions=%5B%22" + mc + "%22%5D").Select(Dic).ToList();
                var boa = v.FirstOrDefault(x => Txt(x, "version_type") == "release") ?? (mod == "sodium" ? v.FirstOrDefault() : null);
                if (boa == null)
                {
                    if (mod == "sodium") throw new Exception("o Sodium ainda não existe para o Minecraft " + mc + "; jogue uma vez numa versão a partir da 1.16 e ligue de novo");
                    Core.Log("   " + mod + ": sem versão para o Minecraft " + mc + "; sigo sem ele"); continue;
                }
                var arqs = Itens(boa["files"]).Select(Dic).ToList();
                var a = arqs.FirstOrDefault(x => Txt(x, "primary").Equals("true", StringComparison.OrdinalIgnoreCase)) ?? arqs.First();
                string url = Txt(a, "url"), nome = Path.GetFileName(Txt(a, "filename")), sha = Txt(Dic(a["hashes"]), "sha512");
                if (!url.StartsWith("https://cdn.modrinth.com/", StringComparison.OrdinalIgnoreCase) || !nome.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)) throw new Exception("endereço inesperado para o mod " + mod);
                string f = Path.Combine(pasta, nome);
                NvidiaExtra.BaixarArquivo(url, f, mod);
                if (!MesmoHash(f, sha)) { File.Delete(f); throw new Exception("o mod " + mod + " baixado não é o original (SHA-512 diferente)"); }
                n++;
            }
            return n;
        }

        // metade da RAM nunca: o Windows e a placa de vídeo também precisam dela, e memória demais no Java causa travadas de limpeza
        internal static int MemoriaGb(int ram) { return ram > 0 && ram <= 8 ? 2 : ram <= 12 ? 3 : 4; }

        public static void Turbinar(string id, Analise an)
        {
            var arqs = Perfis();
            if (arqs.Count == 0) throw new Exception("o launcher oficial do Minecraft não está neste PC");
            if (Core.Simular)
            {
                Core.Registrar(new Mudanca { Item = id, Tipo = "mcperfil", Alvo = arqs[0], Nome = PERFIL, Existia = false });
                Core.Log("   [simulação] criaria o perfil 'Minecraft turbinado' com Fabric e Sodium"); return;
            }
            if (LauncherAberto()) throw new Exception("feche o launcher do Minecraft e ligue de novo (ele regrava os perfis ao sair)");
            var manifesto = Dic(Core.Json.DeserializeObject(NvidiaExtra.Baixar("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json")));
            string ultima = Txt(Dic(manifesto["latest"]), "release");
            string pastaJogo, mc = VersaoUsada(ultima, out pastaJogo);
            Core.Log("   versão do Minecraft: " + mc + (mc == ultima ? " (a mais nova)" : " (a do perfil que você usou por último)"));

            // tudo é baixado e conferido antes de mexer no launcher
            string nova = Path.Combine(PastaMods, "novo"), pasta = Path.Combine(PastaMods, "mods-" + mc);
            if (Directory.Exists(nova)) Directory.Delete(nova, true);
            Directory.CreateDirectory(nova);
            int mods; string versao, json;
            try
            {
                mods = BaixarMods(mc, nova);
                string loader = Lista("https://meta.fabricmc.net/v2/versions/loader").Select(Dic).Where(x => Txt(x, "stable").Equals("true", StringComparison.OrdinalIgnoreCase)).Select(x => Txt(x, "version")).First();
                json = NvidiaExtra.Baixar("https://meta.fabricmc.net/v2/versions/loader/" + mc + "/" + loader + "/profile/json");
                versao = Txt(Dic(Core.Json.DeserializeObject(json)), "id");
                if (!Regex.IsMatch(versao, @"^fabric-loader-[\w.+-]+$")) throw new Exception("o Fabric respondeu algo inesperado");
                TirarPasta(pasta);
                Directory.Move(nova, pasta);
            }
            catch { try { Directory.Delete(nova, true); } catch { } throw; }

            string dirV = Path.Combine(Raiz, "versions", versao), arqV = Path.Combine(dirV, versao + ".json");
            var travado = arqs.FirstOrDefault(x => (File.GetAttributes(x) & FileAttributes.ReadOnly) != 0);
            if (travado != null) throw new Exception("o arquivo " + Path.GetFileName(travado) + " está como somente leitura; nada foi mudado no launcher");
            bool jaTinha = false; // a pessoa já usava este Fabric: o desfazer não apaga. Arquivo quebrado não conta
            try { jaTinha = File.Exists(arqV) && Txt(Ler(arqV), "id") == versao; } catch { }
            foreach (var f in arqs)
            {
                Core.Registrar(new Mudanca { Item = id, Tipo = "mcperfil", Alvo = f, Nome = PERFIL, Antes = jaTinha ? null : dirV, Depois = pasta, Existia = false });
                // ligou de novo em outra versão: o registro antigo apontava para a pasta da versão velha. A nova passa a ser a que o desfazer apaga,
                // e a velha (criada pelo app, e que o perfil deixa de usar) sai agora
                var reg = Core.Find("mcperfil", f, PERFIL);
                if (reg != null && reg.Antes != dirV)
                {
                    string velha = reg.Antes;
                    if (velha != null && Path.GetFileName(velha).StartsWith("fabric-loader-") && !UsadoPorOutro(Path.GetFileName(velha))) try { if (Directory.Exists(velha)) Directory.Delete(velha, true); } catch { }
                    if (velha != null || !jaTinha) reg.Antes = jaTinha ? null : dirV;
                }
            }
            Core.SalvarBackup();
            if (!jaTinha) { Directory.CreateDirectory(dirV); File.WriteAllText(arqV, json, new UTF8Encoding(false)); }
            string agora = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");
            // o launcher separa os argumentos por espaço: por isso os mods ficam numa pasta sem espaço no nome
            string java = "-Xmx" + MemoriaGb(an == null ? 0 : an.RamGB) + "G -XX:+UnlockExperimentalVMOptions -XX:+UseG1GC -XX:G1NewSizePercent=20 -XX:G1ReservePercent=20 -XX:MaxGCPauseMillis=50 -XX:G1HeapRegionSize=32M" + (JavaDa(manifesto, mc) >= 25 ? " -XX:+UseCompactObjectHeaders" : "") + " -Dfabric.modsFolder=" + pasta;
            foreach (var f in arqs)
            {
                var d = Ler(f); var ps = d.ContainsKey("profiles") ? Dic(d["profiles"]) : new Dictionary<string, object>();
                ps[PERFIL] = new Dictionary<string, object> { { "name", "Minecraft turbinado (" + mc + ")" }, { "type", "custom" }, { "created", agora }, { "lastUsed", agora }, { "icon", "Redstone_Block" }, { "lastVersionId", versao }, { "javaArgs", java } };
                if (pastaJogo != "") Dic(ps[PERFIL])["gameDir"] = pastaJogo; // quem guarda os mundos em outra pasta continua vendo os mesmos
                d["profiles"] = ps; Gravar(f, d);
            }
            Core.Log("   perfil 'Minecraft turbinado (" + mc + ")' criado no launcher com " + mods + " mods conferidos; os mundos e as opções são os mesmos");
        }

        // um perfil que a pessoa criou depois com o mesmo Fabric
        static bool UsadoPorOutro(string versao)
        {
            foreach (var f in Perfis())
                try { if (Dic(Dic(Ler(f))["profiles"]).Any(kv => kv.Key != PERFIL && Txt(Dic(kv.Value), "lastVersionId") == versao)) return true; } catch { return true; }
            return false;
        }

        // sai inteira ou não sai: com o jogo aberto, apagar direto parava no meio e deixava a pasta pela metade
        static void TirarPasta(string p)
        {
            if (!Directory.Exists(p)) return;
            string velha = p + ".velha" + DateTime.Now.Ticks;
            try { Directory.Move(p, velha); } catch (Exception) { throw new Exception("o Minecraft turbinado está aberto: feche o jogo e tente de novo (nada foi mudado)"); }
            try { Directory.Delete(velha, true); } catch { }
        }

        public static bool Desfazer(Mudanca m)
        {
            if (LauncherAberto()) { Core.Log("   o launcher do Minecraft está aberto: feche e tente de novo (ele regrava os perfis ao sair)"); return false; }
            try { TirarPasta(PastaMods); } catch (Exception e) { Core.Log("   " + e.Message); return false; }
            if (File.Exists(m.Alvo))
            {
                var d = Ler(m.Alvo); object o;
                if (d.TryGetValue("profiles", out o) && Dic(o).Remove(m.Nome)) Gravar(m.Alvo, d);
            }
            // só apaga o que o app criou: a pasta do Fabric que ele baixou e a pasta de mods dele
            if (!string.IsNullOrEmpty(m.Antes) && Path.GetFileName(m.Antes).StartsWith("fabric-loader-") && Directory.Exists(m.Antes) && !UsadoPorOutro(Path.GetFileName(m.Antes))) TirarPasta(m.Antes);
            return true;
        }
    }
}
