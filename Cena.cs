// Ranking e notícias de CS2, sempre buscados na fonte: ranking oficial da Valve (GitHub dela), Top 20 e notícias da HLTV, Dust2 Brasil e as atualizações do jogo na Steam.
// Só busca quando a pessoa abre a página, nunca durante um teste. O que já foi visto fica guardado para abrir na hora e sem internet.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace REIOtimizador
{
    public static class Cena
    {
        public class Time { public int pos, pts, mudou; public string nome, jogadores; } // mudou = posições ganhas desde a publicação anterior; 99 = não estava
        public class Noticia { public string titulo, texto, link, fonte, foto; public DateTime quando; }
        public class Guardado
        {
            public string mundo = "", americas = "", dia = ""; public List<Time> times = new List<Time>(), timesAm = new List<Time>(); public List<Noticia> noticias = new List<Noticia>(); public List<Pros.Top> tops = new List<Pros.Top>();
            public DateTime viuTimes = DateTime.MinValue.ToUniversalTime(), viuNoticias = DateTime.MinValue.ToUniversalTime(), viuPros = DateTime.MinValue.ToUniversalTime();
        }
        public static volatile bool Parar; // ligado durante os testes
        static Guardado g; static readonly object cadeado = new object();
        static string Arq { get { return Path.Combine(Core.Base, "cena.json"); } }
        public static Guardado Tudo { get { lock (cadeado) { if (g == null) g = Core.LerJson<Guardado>(Arq) ?? new Guardado(); return g; } } }
        static void Guardar() { if (!Core.Simular) try { lock (cadeado) File.WriteAllText(Arq, Core.Json.Serialize(g), new UTF8Encoding(false)); } catch { } }

        internal static byte[] Bytes(string url, int limite)
        {
            if (Parar || !url.StartsWith("https://")) throw new Exception("não é hora de usar a internet"); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "OtimizadorGabriel/8.0"; q.Timeout = q.ReadWriteTimeout = 12000; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var r = q.GetResponse()) using (var s = r.GetResponseStream()) using (var m = new MemoryStream()) { var b = new byte[16384]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > limite) throw new Exception("resposta grande demais"); } return m.ToArray(); }
        }
        static string Baixar(string url) { return Encoding.UTF8.GetString(Bytes(url, 3000000)); }

        // ------------------------------------------------------------ times: ranking oficial da Valve, publicado todo mês
        const string API = "https://api.github.com/repos/ValveSoftware/counter-strike_regional_standings/contents/live/", CRU = "https://raw.githubusercontent.com/ValveSoftware/counter-strike_regional_standings/main/live/";
        static List<Time> Tabela(string arq, int max)
        {
            var l = new List<Time>(); foreach (Match m in Regex.Matches(Baixar(CRU + Regex.Match(arq, @"\d{4}").Value + "/" + arq), @"(?m)^\|\s*(\d{1,3})\s*\|\s*(\d{1,5})\s*\|\s*([^|\r\n]+?)\s*\|\s*([^|\r\n]*?)\s*\|")) l.Add(new Time { pos = int.Parse(m.Groups[1].Value), pts = int.Parse(m.Groups[2].Value), nome = m.Groups[3].Value, jogadores = m.Groups[4].Value });
            if (l.Count < 5) throw new Exception("o ranking mudou de formato"); return l.Take(max).ToList();
        }
        static List<Time> Comparar(List<string> arqs, int max)
        {
            var l = Tabela(arqs[0], max); if (arqs.Count < 2) return l; try { var v = Tabela(arqs[1], 400).GroupBy(t => t.nome).ToDictionary(t => t.Key, t => t.First().pos); foreach (var t in l) { int p; t.mudou = v.TryGetValue(t.nome, out p) ? p - t.pos : 99; } } catch (WebException) { } return l;
        }
        public static void AtualizarTimes()
        {
            var c = Tudo; if ((DateTime.UtcNow - c.viuTimes).TotalHours < 3 && c.times.Count > 0) return; int ano = DateTime.UtcNow.Year; var nomes = new List<string>();
            for (int a = ano; a >= ano - 1 && nomes.Count(n => n.Contains("_global_")) < 2; a--) try { foreach (Match m in Regex.Matches(Baixar(API + a), "\"name\"\\s*:\\s*\"(standings_(?:global|americas)_\\d{4}_\\d{2}_\\d{2}\\.md)\"")) nomes.Add(m.Groups[1].Value); } catch (WebException e) { var r = e.Response as HttpWebResponse; if (r == null || r.StatusCode != HttpStatusCode.NotFound) throw; } // em janeiro a pasta do ano pode ainda não existir
            Func<string, List<string>> de = t => nomes.Where(n => n.Contains("_" + t + "_")).Distinct().OrderByDescending(n => n, StringComparer.Ordinal).Take(2).ToList(); var mu = de("global"); var am = de("americas"); if (mu.Count == 0) throw new Exception("a Valve não tem ranking publicado");
            if (c.mundo != mu[0] || c.times.Count == 0) { c.times = Comparar(mu, 30); c.mundo = mu[0]; } if (am.Count > 0 && (c.americas != am[0] || c.timesAm.Count == 0)) { c.timesAm = Comparar(am, 20); c.americas = am[0]; }
            var d = Regex.Match(c.mundo, @"(\d{4})_(\d{2})_(\d{2})"); c.dia = d.Groups[3].Value + "/" + d.Groups[2].Value + "/" + d.Groups[1].Value; c.viuTimes = DateTime.UtcNow; Guardar();
        }

        // ------------------------------------------------------------ notícias
        static readonly string[][] FONTES = { new[] { "HLTV", "https://www.hltv.org/rss/news", "hltv.org" }, new[] { "Dust2 Brasil", "https://www.dust2.com.br/rss", "dust2.com.br" }, new[] { "Counter-Strike 2", "https://store.steampowered.com/feeds/news/app/730?l=brazilian", "steampowered.com" } };
        static bool DoSite(string link, string site) { Uri u; return Uri.TryCreate(link, UriKind.Absolute, out u) && u.Scheme == "https" && (u.Host == site || u.Host.EndsWith("." + site)); }
        public static bool Confiavel(string link) { return FONTES.Any(f => DoSite(link, f[2])); }
        static string Limpo(string h, int max)
        {
            h = Regex.Replace(h ?? "", @"(?i)</(p|li|h\d|div)>|<br\s*/?>", " "); h = Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(h, "<[^>]*>", "")), @"\s+", " ").Trim(); if (h.Length <= max) return h; int i = h.LastIndexOf(' ', max); return h.Substring(0, i > 0 ? i : max).TrimEnd(',', '.', ' ') + "…";
        }
        // devolve as fontes que não responderam
        public static List<string> AtualizarNoticias()
        {
            var c = Tudo; var falhou = new List<string>(); if ((DateTime.UtcNow - c.viuNoticias).TotalMinutes < 10 && c.noticias.Count > 0) return falhou; var novas = new List<Noticia>();
            foreach (var f in FONTES)
                try
                {
                    var x = new XmlDocument { XmlResolver = null }; using (var r = XmlReader.Create(new StringReader(Baixar(f[1]).TrimStart('\uFEFF')), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) x.Load(r);
                    foreach (XmlElement i in x.GetElementsByTagName("item").Cast<XmlElement>().Take(25))
                    {
                        Func<string, string> t = n => { var e = i.GetElementsByTagName(n).Cast<XmlNode>().FirstOrDefault(); return e == null ? "" : e.InnerText; }; string link = t("link").Trim(); if (!DoSite(link, f[2])) continue;
                        DateTimeOffset q; if (!DateTimeOffset.TryParse(t("pubDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out q)) continue; var foto = i.GetElementsByTagName("enclosure").Cast<XmlElement>().Where(e => e.GetAttribute("type").StartsWith("image")).Select(e => e.GetAttribute("url")).FirstOrDefault();
                        novas.Add(new Noticia { titulo = Limpo(t("title"), 160), texto = Limpo(t("description"), 210), link = link, fonte = f[0], foto = foto != null && DoSite(foto, "steamstatic.com") ? foto : null, // a HLTV não deixa programas baixarem as fotos dela
                            quando = q.UtcDateTime });
                    }
                }
                catch (Exception e) { falhou.Add(f[0]); Core.Log("notícias (" + f[0] + "): " + e.Message); }
            if (falhou.Count == FONTES.Length) return falhou; Top20(novas); var limite = DateTime.UtcNow.AddDays(-45);
            c.noticias = novas.Concat(c.noticias).GroupBy(n => n.link).Select(n => n.First()).Where(n => n.quando > limite || n.fonte == FONTES[2][0]).GroupBy(n => n.fonte).SelectMany(n => n.OrderByDescending(y => y.quando).Take(30)).OrderByDescending(n => n.quando).ToList(); if (falhou.Count == 0) c.viuNoticias = DateTime.UtcNow; Guardar(); return falhou;
        }

        // ------------------------------------------------------------ jogadores: o Top 20 do ano da HLTV, que ela revela um por dia em dezembro e janeiro
        static void Top20(IEnumerable<Noticia> l)
        {
            lock (cadeado) foreach (var n in l.Where(x => x.fonte == "HLTV")) { var m = Regex.Match(n.titulo, @"(?i)^Top 20 players of (\d{4}): (\S+) \((\d{1,2})\)$"); if (!m.Success) continue; Por(Tudo.tops, int.Parse(m.Groups[1].Value), new Pros.Posto { pos = int.Parse(m.Groups[3].Value), nome = m.Groups[2].Value }); }
        }
        static void Por(List<Pros.Top> onde, int ano, Pros.Posto p) { if (p.pos < 1 || p.pos > 20) return; var t = onde.FirstOrDefault(x => x.ano == ano); if (t == null) onde.Add(t = new Pros.Top { ano = ano, lista = new List<Pros.Posto>() }); t.lista.RemoveAll(x => x.pos == p.pos); t.lista.Add(p); }
        // o que veio com o app, mais o que foi visto nas notícias; os dois anos mais novos
        public static List<Pros.Top> Jogadores()
        {
            var r = new List<Pros.Top>(); lock (cadeado) foreach (var o in new[] { Tudo.tops, Pros.Tops }) foreach (var t in o.ToList()) foreach (var p in t.lista) { if (p.time == null) { var tm = Tudo.times.FirstOrDefault(x => x.jogadores.Split(',').Any(j => string.Equals(j.Trim(), p.nome, StringComparison.OrdinalIgnoreCase))); if (tm != null) p.time = tm.nome; } Por(r, t.ano, p); }
            foreach (var t in r) t.lista = t.lista.OrderBy(p => p.pos).ToList(); return r.OrderByDescending(t => t.ano).Take(2).ToList();
        }

        // configurações dos profissionais corrigidas sem precisar de versão nova do app. Devolve se mudou
        public static bool AtualizarPros()
        {
            var c = Tudo; if ((DateTime.UtcNow - c.viuPros).TotalHours < 12) return false; string js; try { js = Baixar("https://raw.githubusercontent.com/Gabrieldcz/OtimizadorGabriel/main/pros.json"); } catch { return false; }
            c.viuPros = DateTime.UtcNow; Guardar(); try { return Pros.Novo(js); } catch (Exception e) { Core.Log("aviso: lista dos profissionais: " + e.Message); return false; }
        }
    }
}
