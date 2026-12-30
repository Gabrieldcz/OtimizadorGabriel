// Configurações públicas de profissionais de CS2: a pessoa escolhe a mira de um, o radar de outro, o HUD de outro, e o app grava na config do próprio jogo.
// Os valores vêm do pros.json, com a fonte e a data de cada um. O que era da pessoa fica guardado antes da primeira troca.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Pros
    {
        public const string MINHA = "minha", DPI = "dpi", TECLA = "tecla";
        public static readonly string[] PARTES = { "mira", "radar", "hud", "arma", "mouse" }, NOMES = { "Mira", "Radar", "HUD", "Viewmodel", "Sensibilidade" };
        public class Jogador { public string id, nome, time, pais, info, data, visto, foto; public Dictionary<string, Dictionary<string, string>> partes; }
        public class Posto { public int pos; public string nome, time; }
        public class Top { public int ano; public List<Posto> lista; }
        class Arquivo { public string conferido; public List<Jogador> jogadores; public List<Top> tops; }

        // o que cada parte pode mexer. Qualquer outro nome que apareça no arquivo é ignorado, venha ele de dentro do app ou da internet
        static readonly Dictionary<string, string[]> PODE = new Dictionary<string, string[]>
        {
            { "mira", new[] { "cl_crosshairstyle", "cl_crosshair_recoil", "cl_crosshairdot", "cl_crosshair_t", "cl_crosshair_length", "cl_crosshair_thickness", "cl_crosshair_gap", "cl_crosshair_drawoutline", "cl_crosshaircolor_r", "cl_crosshaircolor_g", "cl_crosshaircolor_b", "cl_crosshaircolor_a", "cl_crosshairoutline_r", "cl_crosshairoutline_g", "cl_crosshairoutline_b", "cl_crosshairoutline_a", "cl_crosshair_dynamic_spread_limit", "cl_crosshair_dynamic_splitdist", "cl_crosshair_dynamic_splitalpha_innermod", "cl_crosshair_dynamic_splitalpha_outermod", "cl_crosshair_dynamic_maxdist_splitratio", "cl_ironsight_usecrosshaircolor", "cl_ironsight_dot_scale", "cl_crosshair_screen_height" } }, // a altura da tela por último: o jogo a troca quando um tamanho muda
            { "radar", new[] { "cl_radar_scale", "cl_hud_radar_scale", "cl_radar_always_centered", "cl_radar_rotate", "cl_radar_icon_scale_min", "cl_radar_square_with_scoreboard" } },
            { "hud", new[] { "cl_hud_color", "hud_scaling", "safezonex", "safezoney" } },
            { "arma", new[] { "viewmodel_fov", "viewmodel_offset_x", "viewmodel_offset_y", "viewmodel_offset_z" } },
            { "mouse", new[] { "sensitivity", "zoom_sensitivity_ratio" } }
        };
        static Arquivo dados;
        static Arquivo Ler(string js)
        {
            var a = Core.Json.Deserialize<Arquivo>(js); if (a == null || a.jogadores == null) throw new Exception("arquivo vazio");
            foreach (var j in a.jogadores) foreach (var p in (j.partes ?? (j.partes = new Dictionary<string, Dictionary<string, string>>())).Keys.ToList())
                { if (!PODE.ContainsKey(p)) { j.partes.Remove(p); continue; } foreach (var c in j.partes[p].Keys.ToList()) if (!(PODE[p].Contains(c) || c == "edpi") || !Regex.IsMatch(j.partes[p][c] ?? "", @"^(true|false|-?\d{1,5}(\.\d{1,6})?)$")) j.partes[p].Remove(c); if (j.partes[p].Count == 0) j.partes.Remove(p); }
            a.jogadores.RemoveAll(j => !Regex.IsMatch(j.id ?? "", "^[a-z0-9]{1,20}$") || string.IsNullOrEmpty(j.nome) || j.partes.Count == 0); if (a.tops == null) a.tops = new List<Top>(); return a;
        }
        static DateTime Dia(string d) { DateTime r; return DateTime.TryParseExact(d ?? "", "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out r) ? r : DateTime.MinValue; }
        static string ArqBaixado { get { return Path.Combine(Core.Base, "pros_novo.json"); } }
        static Arquivo Dados_
        {
            get
            {
                if (dados != null) return dados; Arquivo a = null;
                try { using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("pros.json"), Encoding.UTF8)) a = Ler(r.ReadToEnd()); } catch (Exception e) { Core.Log("aviso: configurações dos profissionais: " + e.Message); a = new Arquivo { jogadores = new List<Jogador>(), tops = new List<Top>() }; }
                try { if (File.Exists(ArqBaixado)) { var b = Ler(File.ReadAllText(ArqBaixado, Encoding.UTF8)); if (Dia(b.conferido) > Dia(a.conferido)) a = b; } } catch { }
                return dados = a;
            }
        }
        // lista mais nova publicada no GitHub do app; só entra se for válida e de data posterior. Devolve se mudou
        public static bool Novo(string js) { var b = Ler(js); if (b.jogadores.Count < 10 || Dia(b.conferido) <= Dia(Conferido)) return false; if (!Core.Simular) File.WriteAllText(ArqBaixado, js, new UTF8Encoding(false)); dados = b; return true; }
        public static List<Jogador> Todos { get { return Dados_.jogadores; } }
        public static List<Top> Tops { get { return Dados_.tops; } }
        public static string Conferido { get { return Dados_.conferido; } }
        public static Jogador Achar(string id) { return Todos.FirstOrDefault(j => j.id == id); }
        static string N(double v, string f = "0.####") { return v.ToString(f, CultureInfo.InvariantCulture); }
        // a sensibilidade do profissional depende do DPI do mouse dele: o que se copia é a distância na mesa
        public static Dictionary<string, string> Valores(string id, string parte, int dpi)
        {
            if (id == MINHA) return Minha(parte); var j = Achar(id); Dictionary<string, string> v; if (j == null || !j.partes.TryGetValue(parte, out v)) return null; var r = new Dictionary<string, string>(v, StringComparer.OrdinalIgnoreCase);
            string e; if (parte == "mouse") { if (!r.TryGetValue("edpi", out e)) return null; r.Remove("edpi"); r["sensitivity"] = N(Math.Max(0.05, Math.Min(8, double.Parse(e, CultureInfo.InvariantCulture) / Math.Max(100, dpi)))); }
            return r;
        }

        static string ArqOriginal { get { return Path.Combine(Core.Base, "pros_original.json"); } }
        static string ArqEscolha { get { return Path.Combine(Core.Base, "pros_escolha.json"); } }
        const string USUARIO = "cs2_user_convars_0_slot0.vcfg", MAQUINA = "cs2_machine_convars.vcfg", CFG = "gabriel.cfg", INI = "// >>> Config escolhida no Otimizador Gabriel", FIM = "// <<< Config escolhida no Otimizador Gabriel";
        public static bool Mexeu { get { return Originais().Count > 0; } }

        // a pasta da conta que está na Steam: quem divide o PC não quer a mira trocada junto
        internal static string Teste; // só nos testes: trabalha numa cópia
        static IEnumerable<string> Cfgs() { return Teste != null ? new List<string> { Teste } : Otim.CS2CfgDirs(); }
        internal static string Pasta()
        {
            if (Teste != null) return Teste;
            string sp = null; int id = 0;
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) sp = k == null ? null : k.GetValue("SteamPath") as string; using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess")) if (k != null) id = Convert.ToInt32(k.GetValue("ActiveUser", 0)); } catch { }
            if (string.IsNullOrEmpty(sp)) return null; string u = Path.Combine(sp.Replace('/', '\\'), "userdata"); Func<string, string> cfg = c => Path.Combine(Path.Combine(u, c), @"730\local\cfg");
            if (id != 0 && File.Exists(Path.Combine(cfg(((uint)id).ToString()), USUARIO))) return cfg(((uint)id).ToString());
            try { return Directory.GetDirectories(u).Select(d => cfg(Path.GetFileName(d))).Where(d => File.Exists(Path.Combine(d, USUARIO))).OrderByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d, USUARIO))).FirstOrDefault(); } catch { return null; }
        }
        public static bool Aberto { get { var l = Process.GetProcessesByName("cs2"); foreach (var p in l) p.Dispose(); return l.Length > 0; } }

        // o jogo guarda alguns nomes com $1, $2 ou $3 no fim
        static Regex Linha(string nome) { return new Regex("(?im)^([ \\t]*\"" + Regex.Escape(nome) + "(?:\\$\\d+)?\"[ \\t]+\")([^\"\\r\\n]*)(\"[ \\t]*\\r?\\n)"); }
        static string Do(string parte) { return parte == "radar" || parte == "hud" ? MAQUINA : USUARIO; }
        // null = o jogo não gravou, está no padrão dele
        static string Valor(string s, string nome) { var m = Linha(nome).Match(s); return m.Success ? m.Groups[2].Value : null; }
        static string Por(string s, string nome, string v)
        {
            var r = Linha(nome); var m = r.Match(s);
            if (v == null) return m.Success ? r.Replace(s, "", 1) : s; // era o padrão: sem a linha, o jogo volta a usar o padrão
            if (m.Success) { string velho = m.Groups[2].Value; if ((velho == "true" || velho == "false") && (v == "0" || v == "1")) v = v == "1" ? "true" : "false"; return s.Substring(0, m.Groups[2].Index) + v + s.Substring(m.Groups[2].Index + m.Groups[2].Length); }
            int fim = s.LastIndexOf('}'); fim = fim > 0 ? s.LastIndexOf('}', fim - 1) : -1; if (fim < 0) throw new Exception("o arquivo do CS2 não está no formato esperado");
            fim = s.LastIndexOf('\n', fim) + 1; return s.Substring(0, fim) + "\t\t\"" + nome + "\"\t\t\"" + v + "\"" + (s.Contains("\r\n") ? "\r\n" : "\n") + s.Substring(fim);
        }

        public static Dictionary<string, string> Minha(string parte)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); string d = Pasta(); if (d == null) return r;
            var o = Original(d); Encoding e; string s; try { s = ConfigJogos.Ler(Path.Combine(d, Do(parte)), out e); } catch { return r; }
            foreach (var n in PODE[parte]) { string v; if (o == null || !o.TryGetValue(n, out v)) v = Valor(s, n); if (v != null) r[n] = v; }
            return r;
        }
        static Dictionary<string, Dictionary<string, string>> Originais() { return Core.LerJson<Dictionary<string, Dictionary<string, string>>>(ArqOriginal) ?? new Dictionary<string, Dictionary<string, string>>(); }
        static Dictionary<string, string> Original(string pasta) { Dictionary<string, string> r; return Originais().TryGetValue(pasta, out r) ? new Dictionary<string, string>(r, StringComparer.OrdinalIgnoreCase) : null; }
        static Dictionary<string, Dictionary<string, string>> Escolhas() { return Core.LerJson<Dictionary<string, Dictionary<string, string>>>(ArqEscolha) ?? new Dictionary<string, Dictionary<string, string>>(); }
        public static Dictionary<string, string> Escolha() { string d = Pasta(); Dictionary<string, string> r; return d != null && Escolhas().TryGetValue(d, out r) ? r : new Dictionary<string, string>(); }

        // perfis: cada um guarda de quem é cada parte. No jogo só vale o que foi aplicado
        public class Perfil { public string nome; public int cor; public Dictionary<string, string> escolha; }
        public class Conjunto { public int ativo; public string tecla, dpi, jogador; public List<Perfil> lista; }
        public const int MAXIMO = 5;
        static string ArqPerfis { get { return Path.Combine(Core.Base, "pros_perfis.json"); } }
        static Conjunto conjunto;
        public static Conjunto Perfis
        {
            get
            {
                if (conjunto != null) return conjunto; var c = Core.LerJson<Conjunto>(ArqPerfis) ?? new Conjunto(); if (c.lista == null) c.lista = new List<Perfil>(); c.lista.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.nome));
                var e = Escolha(); string s; if (c.lista.Count == 0) c.lista.Add(new Perfil { nome = "Principal", escolha = e.Where(x => PARTES.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value) }); if (c.lista.Count > MAXIMO) c.lista.RemoveRange(MAXIMO, c.lista.Count - MAXIMO);
                foreach (var p in c.lista) { if (p.escolha == null) p.escolha = new Dictionary<string, string>(); foreach (var x in PARTES) { string id; if (!p.escolha.TryGetValue(x, out id) || id != MINHA && Achar(id) == null) p.escolha[x] = MINHA; } }
                if (c.ativo < 0 || c.ativo >= c.lista.Count) c.ativo = 0; if (string.IsNullOrEmpty(c.dpi)) c.dpi = e.TryGetValue(DPI, out s) ? s : "800"; if (!TECLAS.Contains(c.tecla)) c.tecla = e.TryGetValue(TECLA, out s) && TECLAS.Contains(s) ? s : TeclaLivre(); return conjunto = c;
            }
        }
        public static void GuardarPerfis() { if (conjunto != null) Core.GravarSeguro(ArqPerfis, Core.Json.Serialize(conjunto)); }
        internal static void EsquecerPerfis() { conjunto = null; }

        // "Atualizar no jogo": uma tecla que manda o CS2 aberto ler a escolha de novo
        const string ARQ_TECLAS = "cs2_user_keys_0_slot0.vcfg", LER_DE_NOVO = "exec gabriel";
        public static readonly string[] TECLAS = { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11" }; // F12 fica de fora: é a tecla de foto da Steam
        static Regex LinhaTecla(string k) { return new Regex("(?im)^([ \\t]*\"" + Regex.Escape(k) + "\"[ \\t]+\")([^\"\\r\\n]*)(\"[ \\t]*\\r?\\n)"); }
        static string ValorTecla(string s, string k) { var m = LinhaTecla(k).Match(s); return m.Success ? m.Groups[2].Value : null; }
        static string PorTecla(string s, string k, string v)
        {
            var r = LinhaTecla(k); var m = r.Match(s); if (v == null) return m.Success ? r.Replace(s, "", 1) : s; if (m.Success) return s.Substring(0, m.Groups[2].Index) + v + s.Substring(m.Groups[2].Index + m.Groups[2].Length);
            string nl = s.Contains("\r\n") ? "\r\n" : "\n", l = "\t\t\"" + k + "\"\t\t\"" + v + "\"" + nl; var b = Regex.Match(s, "(?i)\"bindings\"\\s*\\{[ \\t]*\\r?\\n"); if (b.Success) return s.Insert(b.Index + b.Length, l);
            int i = s.IndexOf('{'); return i < 0 ? s : s.Insert(i + 1, nl + "\t\"bindings\"" + nl + "\t{" + nl + l + "\t}");
        }
        // null = livre (ou já é a do app); senão, o que ela faz hoje no CS2 da pessoa
        public static string UsoDaTecla(string k)
        {
            string v = null; Encoding e; try { string d = Pasta(); if (d != null) v = ValorTecla(ConfigJogos.Ler(Path.Combine(d, ARQ_TECLAS), out e), k); } catch { }
            if (v == null) foreach (var c in Otim.CS2CfgDirs()) try { v = v ?? ValorTecla(ConfigJogos.Ler(Path.Combine(c, "user_keys_default.vcfg"), out e), k); } catch { } return string.IsNullOrEmpty(v) || v == "<unbound>" || v == LER_DE_NOVO ? null : v;
        }
        static string TeclaLivre() { return new[] { "F8", "F9", "F11", "F1", "F2" }.FirstOrDefault(k => UsoDaTecla(k) == null) ?? "F8"; }

        // devolve o que dizer à pessoa. Com o CS2 aberto, ele regravaria tudo ao sair: aí vale o gabriel.cfg, pelo console
        public static string Aplicar(Dictionary<string, string> escolha)
        {
            string d = Pasta(); if (d == null) throw new Exception("abra o CS2 uma vez nesta conta da Steam, para ele criar a configuração, e tente de novo");
            var todos = Originais(); Dictionary<string, string> orig; if (!todos.TryGetValue(d, out orig)) orig = new Dictionary<string, string>(); orig = new Dictionary<string, string>(orig, StringComparer.OrdinalIgnoreCase);
            var textos = new Dictionary<string, string>(); var cods = new Dictionary<string, Encoding>(); foreach (var f in new[] { USUARIO, MAQUINA }) { Encoding e; string c = Path.Combine(d, f); if (!File.Exists(c)) continue; textos[f] = ConfigJogos.Ler(c, out e); cods[f] = e; }
            { Encoding e; string c = Path.Combine(d, ARQ_TECLAS); if (File.Exists(c)) { textos[ARQ_TECLAS] = ConfigJogos.Ler(c, out e); cods[ARQ_TECLAS] = e; } }
            int dpi; string dx; if (!escolha.TryGetValue(DPI, out dx) || !int.TryParse(dx, out dpi)) dpi = 800; bool aberto = Aberto; var velhos = new Dictionary<string, string>(textos); var linhas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var doPro = new List<string>(); var sai = new List<string>(); int n = 0;
            foreach (var parte in PARTES)
            {
                string id; if (!escolha.TryGetValue(parte, out id)) continue; var j = id == MINHA ? null : Achar(id); var quer = j == null ? null : Valores(id, parte, dpi); if (id != MINHA && quer == null) continue; if (!textos.ContainsKey(Do(parte))) throw new Exception("abra o CS2 uma vez nesta conta da Steam, para ele criar a configuração, e tente de novo");
                foreach (var c in PODE[parte])
                {
                    string s = textos[Do(parte)], novo = null, era;
                    if (j == null) { if (!orig.TryGetValue(c, out era)) continue; novo = era; if (!aberto) sai.Add(c); } // sem original guardado, já é o da pessoa
                    else { if (!orig.ContainsKey(c)) orig[c] = Valor(s, c); if (!quer.TryGetValue(c, out novo)) novo = orig[c]; }
                    textos[Do(parte)] = Por(s, c, novo); if (novo != null) linhas[c] = novo; if (j != null) doPro.Add(c); if (textos[Do(parte)] != s) n++;
                }
                if (j != null) Core.Log("CS2: " + NOMES[Array.IndexOf(PARTES, parte)] + " de " + j.nome); else Core.Log("CS2: " + NOMES[Array.IndexOf(PARTES, parte)] + " como estava antes");
            }
            string tecla; if (!escolha.TryGetValue(TECLA, out tecla) || !TECLAS.Contains(tecla) || doPro.Count == 0 || UsoDaTecla(tecla) != null) tecla = null; bool jaTinha = false;
            if (textos.ContainsKey(ARQ_TECLAS))
            {
                string s = textos[ARQ_TECLAS]; jaTinha = tecla != null && ValorTecla(s, tecla) == LER_DE_NOVO;
                foreach (var k in orig.Keys.Where(x => x.StartsWith("tecla:") && x != "tecla:" + tecla).ToList()) { string t = k.Substring(6); s = PorTecla(s, t, orig[k]); linhas[orig[k] == null ? "unbind" : "bind \"" + t + "\""] = orig[k] ?? t; if (!aberto) sai.Add(k); }
                if (tecla != null) { if (!orig.ContainsKey("tecla:" + tecla)) orig["tecla:" + tecla] = ValorTecla(s, tecla); s = PorTecla(s, tecla, LER_DE_NOVO); linhas["bind \"" + tecla + "\""] = LER_DE_NOVO; } if (s != textos[ARQ_TECLAS]) n++; textos[ARQ_TECLAS] = s;
            }
            else tecla = null;
            if (Core.Simular) return "Simulação: nada foi gravado.";
            // primeiro o original, depois a troca; e o original só sai da lista depois que o arquivo do jogo voltou a ele
            if (orig.Count > 0) { todos[d] = orig; if (!Core.GravarSeguro(ArqOriginal, Core.Json.Serialize(todos))) throw new Exception("o Windows não deixou guardar a sua configuração atual, então nada foi trocado"); }
            if (!aberto) foreach (var f in textos.Keys.ToList()) if (textos[f] != velhos[f]) ConfigJogos.Gravar(Path.Combine(d, f), textos[f], cods[f]);
            if (sai.Count > 0) { foreach (var c in sai) orig.Remove(c); if (orig.Count > 0) todos[d] = orig; else todos.Remove(d); Core.GravarSeguro(ArqOriginal, Core.Json.Serialize(todos)); }
            var es = Escolhas(); es[d] = escolha; Core.GravarSeguro(ArqEscolha, Core.Json.Serialize(es)); bool briga = Cfg(linhas, doPro);
            if (aberto) return jaTinha ? "Aperte " + tecla + " no jogo para valer agora." : "O CS2 está aberto. Só desta vez, digite exec gabriel no console do jogo para valer agora." + (tecla == null ? "" : " Nas próximas, basta apertar " + tecla + ".") + "\n\nSe preferir, feche o jogo e clique em Aplicar de novo.";
            return n == 0 ? "O CS2 já estava assim." : "Pronto. Vale na próxima vez que você abrir o CS2." + (briga && Contas() > 1 ? "\n\nO seu autoexec.cfg já definia parte disso, e ele é o mesmo para todas as contas da Steam deste PC. Essa parte vale nas outras contas também, até você clicar em Voltar ao original." : "");
        }

        // gabriel.cfg = para usar com o jogo aberto. O que o autoexec da própria pessoa define venceria a escolha a cada abertura: só isso é repetido no fim dele
        static int Contas() { try { return Directory.GetDirectories(Path.GetFullPath(Path.Combine(Pasta(), @"..\..\..\.."))).Count(c => File.Exists(Path.Combine(c, @"730\local\cfg\" + USUARIO))); } catch { return 1; } }
        static bool Cfg(Dictionary<string, string> v, List<string> doPro)
        {
            bool brigou = false; var linhas = v.Select(x => x.Key + " \"" + x.Value + "\"").ToList();
            foreach (var pasta in Cfgs())
                try
                {
                    File.WriteAllText(Path.Combine(pasta, CFG), "// Escolha feita no Otimizador Gabriel. No console do CS2: exec gabriel\r\n" + string.Join("\r\n", linhas) + "\r\n", new UTF8Encoding(false));
                    string ae = Path.Combine(pasta, "autoexec.cfg"); if (!File.Exists(ae)) continue; Encoding e; string s = ConfigJogos.Ler(ae, out e), dela = SemBloco(s); var defs = Otim.CvarsCs2(dela);
                    var briga = v.Where(x => doPro.Contains(x.Key) && defs.ContainsKey(x.Key)).Select(x => x.Key + " \"" + x.Value + "\"").ToList();
                    string r = briga.Count == 0 ? dela : dela + (dela == "" || dela.EndsWith("\n") ? "" : "\r\n") + INI + "\r\n" + string.Join("\r\n", briga) + "\r\n" + FIM + "\r\n"; if (r != s) ConfigJogos.Gravar(ae, r, e);
                    if (briga.Count > 0) brigou = true;
                    if (briga.Count > 0) Core.Log("   o seu autoexec.cfg já definia parte disso: a escolha foi posta no fim dele e sai quando você voltar ao original");
                }
                catch (Exception e) { Core.Log("aviso: CS2: " + e.Message); }
            return brigou;
        }
        static string SemBloco(string s) { int i = s.IndexOf(INI, StringComparison.Ordinal); if (i < 0) return s; int f = s.IndexOf(FIM, i, StringComparison.Ordinal); f = f < 0 ? s.Length : f + FIM.Length; while (f < s.Length && (s[f] == '\r' || s[f] == '\n')) f++; return s.Substring(0, i) + s.Substring(f); }

        // tudo como estava antes da primeira troca, em toda conta que o app mexeu
        public static string Voltar()
        {
            if (!Mexeu) return "Você ainda não trocou nada por aqui."; if (Core.Simular) return "Simulação: nada foi gravado.";
            if (Aberto) return "Feche o CS2 e tente de novo: ele regrava a configuração ao sair.";
            foreach (var conta in Originais()) foreach (var f in new[] { USUARIO, MAQUINA })
            {
                string c = Path.Combine(conta.Key, f); if (!File.Exists(c)) continue; Encoding e; string s = ConfigJogos.Ler(c, out e), o = s;
                foreach (var parte in PARTES.Where(p => Do(p) == f)) foreach (var n in PODE[parte]) { string v; if (new Dictionary<string, string>(conta.Value, StringComparer.OrdinalIgnoreCase).TryGetValue(n, out v)) s = Por(s, n, v); }
                if (s != o) ConfigJogos.Gravar(c, s, e);
            }
            foreach (var conta in Originais()) { string c = Path.Combine(conta.Key, ARQ_TECLAS); if (!File.Exists(c) || !conta.Value.Keys.Any(k => k.StartsWith("tecla:"))) continue; Encoding e; string s = ConfigJogos.Ler(c, out e), o = s; foreach (var k in conta.Value.Where(k => k.Key.StartsWith("tecla:"))) s = PorTecla(s, k.Key.Substring(6), k.Value); if (s != o) ConfigJogos.Gravar(c, s, e); }
            foreach (var pasta in Cfgs()) try { File.Delete(Path.Combine(pasta, CFG)); string ae = Path.Combine(pasta, "autoexec.cfg"); if (File.Exists(ae)) { Encoding e; string s = ConfigJogos.Ler(ae, out e), r = SemBloco(s); if (r != s) ConfigJogos.Gravar(ae, r, e); } } catch (Exception e) { Core.Log("aviso: CS2: " + e.Message); }
            foreach (var a in new[] { ArqEscolha, ArqOriginal }) { File.Delete(a); File.Delete(a + ".bak"); } Core.Log("CS2: mira, radar, HUD, viewmodel e sensibilidade voltaram ao que eram"); return "A sua configuração original voltou.";
        }
    }
}
