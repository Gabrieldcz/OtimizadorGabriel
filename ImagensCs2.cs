// Lê imagens oficiais direto do CS2 instalado no PC: o escudo de cada time, o radar do mapa e o fundo da prévia da mira.
// Nada disso vai dentro do app. Só leitura; se a Valve mudar o formato, a tela usa as imagens do próprio app no lugar.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace REIOtimizador
{
    public static class ImagensCs2
    {
        struct Parte { public ushort Arquivo; public uint Inicio, Tamanho; public byte[] Antes; }
        static Dictionary<string, Parte> indice; static string dir; static long depois; static readonly object cadeado = new object();

        static bool Abrir()
        {
            lock (cadeado)
            {
                if (indice != null) return indice.Count > 0; indice = new Dictionary<string, Parte>();
                try
                {
                    dir = Otim.CS2CfgDirs().Select(d => Path.Combine(Path.GetDirectoryName(d), "pak01_dir.vpk")).FirstOrDefault(File.Exists); if (dir == null) return false;
                    byte[] d1; using (var f = new FileStream(dir, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new BinaryReader(f)) { if (r.ReadUInt32() != 0x55aa1234) return false; uint v = r.ReadUInt32(); int tam = r.ReadInt32(); if (v == 2) r.ReadBytes(16); d1 = r.ReadBytes(tam); depois = f.Position; }
                    int i = 0; Func<string> s = () => { int j = Array.IndexOf(d1, (byte)0, i); var x = Encoding.UTF8.GetString(d1, i, j - i); i = j + 1; return x; };
                    for (string e; (e = s()) != "";) for (string p; (p = s()) != "";)
                        {
                            bool quero = e == "vsvg_c" ? p == "panorama/images/tournaments/teams" : e == "vtex_c" && (p == "panorama/images/crosshair" || p == "panorama/images/overheadmaps");
                            for (;;)
                            {
                                if (!quero) { int j = Array.IndexOf(d1, (byte)0, i); if (j == i) { i++; break; } i = j + 1; i += 18 + BitConverter.ToUInt16(d1, i + 4); continue; }
                                string n = s(); if (n == "") break; int antes = BitConverter.ToUInt16(d1, i + 4); var a = new Parte { Arquivo = BitConverter.ToUInt16(d1, i + 6), Inicio = BitConverter.ToUInt32(d1, i + 8), Tamanho = BitConverter.ToUInt32(d1, i + 12) }; i += 18;
                                if (antes > 0) { a.Antes = new byte[antes]; Buffer.BlockCopy(d1, i, a.Antes, 0, antes); i += antes; } indice[p.Substring(16) + "/" + n] = a;
                            }
                        }
                }
                catch (Exception e) { Core.Log("aviso: imagens do CS2: " + e.Message); indice.Clear(); }
                return indice.Count > 0;
            }
        }
        static byte[] Bytes(Parte a)
        {
            string f = a.Arquivo == 0x7fff ? dir : dir.Replace("_dir.vpk", "_" + a.Arquivo.ToString("000") + ".vpk"); int n = a.Antes == null ? 0 : a.Antes.Length; if (a.Tamanho > 40000000) return null; var r = new byte[n + a.Tamanho]; if (n > 0) Buffer.BlockCopy(a.Antes, 0, r, 0, n);
            using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { s.Position = a.Inicio + (a.Arquivo == 0x7fff ? depois : 0); int p = n; while (p < r.Length) { int k = s.Read(r, p, r.Length - p); if (k <= 0) return null; p += k; } } return r;
        }

        // o nome de cada time nos arquivos do jogo
        internal static readonly Dictionary<string, string> TIMES = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "MOUZ", "mouz" }, { "FURIA", "furi" }, { "Vitality", "vita" }, { "BETBOOM", "bbt" }, { "Spirit", "spir" }, { "Aurora", "aura" }, { "Natus Vincere", "navi" }, { "NAVI", "navi" }, { "Falcons", "fal" }, { "The MongolZ", "mngz" }, { "FUT", "fut" }, { "G2", "g2" }, { "Nemiga", "nemi" }, { "1win", "one" }, { "Ninjas in Pyjamas", "nip" }, { "PARIVISION", "pvis" }, { "Legacy", "lgcy" }, { "Astralis", "astr" }, { "100 Thieves", "thv" }, { "Liquid", "liq" }, { "BIG", "big" }, { "MIBR", "mibr" }, { "fnatic", "fntc" }, { "B8", "b8" }, { "HEROIC", "hero" }, { "FlyQuest", "fq" }, { "Eternal Fire", "eter" }, { "M80", "m80" }, { "SINNERS", "sinn" }, { "FaZe", "faze" }, { "Virtus.pro", "vp" }, { "DENDELE", "dend" }, { "Imperial", "imp" }, { "GamerLegion", "gl" }, { "Wildcard", "wcrd" }, { "9z", "nine" }, { "Lynn Vision", "lynn" }, { "Metizport", "meti" }, { "NRG", "nrg" }, { "Chinggis Warriors", "chin" }, { "paiN", "pain" }, { "Monte", "mont" }, { "OG", "og" }, { "Complexity", "cplx" }, { "Cloud9", "c9" }, { "SAW", "saw" }, { "TYLOO", "tyl" }, { "Sharks", "shrk" }, { "RED Canids", "redc" }, { "Fluxo", "flux" }, { "The Huns", "huns" }, { "3DMAX", "3dm" }, { "Passion UA", "psnu" }, { "Rare Atom", "ratm" } };
        // o escudo oficial em vetor, limpo e nítido em qualquer tamanho; o jogo usa este nas telas de campeonato
        public static ImageSource Vetor(string time)
        {
            string c; Parte a; if (time == null || !TIMES.TryGetValue(time, out c) || !Abrir() || !indice.TryGetValue("tournaments/teams/" + c, out a)) return null;
            try { var d = Bytes(a); if (d == null) return null; string t = Encoding.UTF8.GetString(d); int i = t.IndexOf("<svg", StringComparison.Ordinal), f = t.LastIndexOf("</svg>", StringComparison.Ordinal); return i < 0 || f < i ? null : Desenho(t.Substring(i, f - i)); } catch (Exception e) { Core.Log("aviso: escudo de " + time + ": " + e.Message); return null; }
        }
        static string At(string s, string n) { var m = Regex.Match(s, "(?<![\\w:-])" + n + "=\"([^\"]*)\""); if (m.Success) return m.Groups[1].Value; m = Regex.Match(At_(s), "(?:^|;)\\s*" + n + "\\s*:\\s*([^;]+)"); return m.Success ? m.Groups[1].Value.Trim() : null; }
        static string At_(string s) { var m = Regex.Match(s, "(?<![\\w:-])style=\"([^\"]*)\""); return m.Success ? m.Groups[1].Value : ""; }
        static double Nu(string s, double p = 0) { double v; return s != null && double.TryParse(s.Replace("px", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : p; }
        static Color Cor(string s, double op) { Color c = s == null ? Colors.Black : (Color)ColorConverter.ConvertFromString(s); c.A = (byte)Math.Round(255 * op); return c; }
        // só o que os escudos usam: formas com cor chapada ou degradê. O que está em <defs> não é desenhado
        static ImageSource Desenho(string s)
        {
            var vb = (At(s.Substring(0, s.IndexOf('>')), "viewBox") ?? "0 0 64 64").Split(' '); double W = Nu(vb[2], 64), H = Nu(vb[3], 64); var tintas = new Dictionary<string, Brush>();
            foreach (Match m in Regex.Matches(s, "<(linear|radial)Gradient([^>]*)>(.*?)</", RegexOptions.Singleline))
            {
                var ps = new GradientStopCollection(); foreach (Match p in Regex.Matches(m.Groups[3].Value, "<stop([^>]*)>")) ps.Add(new GradientStop(Cor(At(p.Groups[1].Value, "stop-color"), Nu(At(p.Groups[1].Value, "stop-opacity"), 1)), Nu(At(p.Groups[1].Value, "offset")))); if (ps.Count == 0) continue; string g = m.Groups[2].Value;
                tintas[At(g, "id") ?? ""] = m.Groups[1].Value == "linear" ? (Brush)new LinearGradientBrush(ps, new System.Windows.Point(Nu(At(g, "x1")), Nu(At(g, "y1"))), new System.Windows.Point(Nu(At(g, "x2")), Nu(At(g, "y2")))) { MappingMode = BrushMappingMode.Absolute } : new SolidColorBrush(ps[0].Color);
            }
            s = Regex.Replace(s, "<defs.*?</defs>|<clipPath.*?</clipPath>", "", RegexOptions.Singleline); var todos = new DrawingGroup { ClipGeometry = new RectangleGeometry(new System.Windows.Rect(0, 0, W, H)) }; todos.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new System.Windows.Rect(0, 0, W, H)))); double claro = 0, area = 0;
            foreach (Match m in Regex.Matches(s, "<(path|rect|ellipse|circle)\\b([^>]*)>", RegexOptions.Singleline))
            {
                string q = m.Groups[2].Value, cor = At(q, "fill"); if (cor == "none") continue; Geometry g;
                if (m.Groups[1].Value == "path") { string d = At(q, "d"); if (string.IsNullOrEmpty(d)) continue; g = Geometry.Parse((At(q, "fill-rule") == "evenodd" ? "F0 " : "F1 ") + d); }
                else if (m.Groups[1].Value == "rect") g = new RectangleGeometry(new System.Windows.Rect(Nu(At(q, "x")), Nu(At(q, "y")), Nu(At(q, "width")), Nu(At(q, "height")))); else g = new EllipseGeometry(new System.Windows.Point(Nu(At(q, "cx")), Nu(At(q, "cy"))), Nu(At(q, "rx") ?? At(q, "r")), Nu(At(q, "ry") ?? At(q, "r")));
                Brush b; if (cor != null && cor.StartsWith("url(#")) { if (!tintas.TryGetValue(cor.Substring(5).TrimEnd(')'), out b)) continue; } else b = new SolidColorBrush(Cor(cor, Nu(At(q, "fill-opacity"), 1)));
                var sb = b as SolidColorBrush; double ar = g.Bounds.Width * g.Bounds.Height; area += ar; claro += ar * (sb == null ? 150 : 0.3 * sb.Color.R + 0.59 * sb.Color.G + 0.11 * sb.Color.B); todos.Children.Add(new GeometryDrawing(b, null, g));
            }
            if (area > 0 && claro / area < 42) { var br = new SolidColorBrush(Color.FromRgb(0xEB, 0xEB, 0xEC)); foreach (GeometryDrawing x in todos.Children.OfType<GeometryDrawing>().Skip(1).ToList()) { var k = x.Brush as SolidColorBrush; if (k != null && 0.3 * k.Color.R + 0.59 * k.Color.G + 0.11 * k.Color.B < 60) x.Brush = br; } } // escudo preto sumiria no fundo escuro
            var im = new DrawingImage(todos); im.Freeze(); return im;
        }
        public static BitmapSource Menor(BitmapSource b, double f) { if (b == null) return null; var r = new WriteableBitmap(new TransformedBitmap(b, new ScaleTransform(f, f))); r.Freeze(); return r; }
        public static BitmapSource FundoDaMira(string mapa) { return Abrir() ? Ler("crosshair/xhair_" + mapa + "_png") : null; }
        public static BitmapSource Radar(string mapa) { return Abrir() ? Ler("overheadmaps/" + mapa + "_radar_psd") : null; }

        static BitmapSource Ler(string nome)
        {
            Parte a; if (!indice.TryGetValue(nome, out a)) return null;
            try
            {
                var d = Bytes(a); if (d == null) return null; int fim = BitConverter.ToInt32(d, 0), pos = 8 + BitConverter.ToInt32(d, 8), blocos = BitConverter.ToInt32(d, 12);
                for (int i = 0; i < blocos; i++, pos += 12)
                {
                    if (Encoding.ASCII.GetString(d, pos, 4) != "DATA") continue; int o = pos + 4 + BitConverter.ToInt32(d, pos + 4), w = BitConverter.ToUInt16(d, o + 20), h = BitConverter.ToUInt16(d, o + 22), fmt = d[o + 26]; if (w < 1 || h < 1 || w > 4096 || h > 4096) return null;
                    if (fmt >= 16 && fmt <= 19) { var g = new BitmapImage(); g.BeginInit(); g.CacheOption = BitmapCacheOption.OnLoad; g.StreamSource = new MemoryStream(d, fim, d.Length - fim); if (w > 1280) g.DecodePixelWidth = 1280; g.EndInit(); g.Freeze(); return g; } // PNG ou JPEG inteiro
                    if (fmt != 28 && fmt != 4) return null; int extras = o + 32 + BitConverter.ToInt32(d, o + 32), ne = BitConverter.ToInt32(d, o + 36); int bruto = w * h * 4; byte[] px = null;
                    for (int k = 0; k < ne; k++)
                    {
                        int x = extras + k * 12; if (BitConverter.ToInt32(d, x) != 4) continue; int c = x + 4 + BitConverter.ToInt32(d, x + 4); if (BitConverter.ToInt32(d, c) == 0) break; // 4 = tamanho de cada nível, comprimido em LZ4
                        int lista = c + 4 + BitConverter.ToInt32(d, c + 4), n = BitConverter.ToInt32(d, c + 8), ini = fim; for (int m = 1; m < n; m++) ini += BitConverter.ToInt32(d, lista + m * 4); int tam = BitConverter.ToInt32(d, lista); px = tam == bruto ? d.Skip(ini).Take(bruto).ToArray() : Lz4(d, ini, tam, bruto);
                    }
                    if (px == null) { if (d.Length - fim < bruto) return null; px = new byte[bruto]; Buffer.BlockCopy(d, d.Length - bruto, px, 0, bruto); }
                    if (fmt == 4) for (int k = 0; k < bruto; k += 4) { byte t = px[k]; px[k] = px[k + 2]; px[k + 2] = t; }
                    var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4); b.Freeze(); return b;
                }
            }
            catch (Exception e) { Core.Log("aviso: imagem do CS2 (" + nome + "): " + e.Message); }
            return null;
        }
        static byte[] Lz4(byte[] d, int i, int tam, int n)
        {
            var o = new byte[n]; int p = 0, fim = i + tam;
            while (i < fim)
            {
                int t = d[i++], l = t >> 4, x; if (l == 15) do { x = d[i++]; l += x; } while (x == 255);
                Buffer.BlockCopy(d, i, o, p, l); i += l; p += l; if (i >= fim) break; int f = d[i] | d[i + 1] << 8; i += 2; int m = t & 15; if (m == 15) do { x = d[i++]; m += x; } while (x == 255);
                for (m += 4; m > 0; m--, p++) o[p] = o[p - f];
            }
            return p == n ? o : null;
        }
    }
}
