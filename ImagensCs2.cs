// Lê imagens oficiais direto do CS2 instalado no PC: o autógrafo de cada profissional, o radar do mapa e o fundo da prévia da mira.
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
        // do Major mais novo para o mais antigo: o autógrafo muda a cada um
        static readonly string[] MAJORS = { "singapore2026", "cologne2026", "bud2025", "aus2025", "sha2024", "cph2024", "paris2023", "rio2022", "antwerp2022", "stockh2021", "berlin2019", "katowice2019", "london2018", "boston2018", "krakow2017", "atlanta2017", "cologne2016", "columbus2016", "cluj2015", "cologne2015" };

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
                            bool quero = e == "vtex_c" && (p.StartsWith("panorama/images/econ/stickers/") || p == "panorama/images/crosshair" || p == "panorama/images/overheadmaps");
                            for (;;)
                            {
                                if (!quero) { int j = Array.IndexOf(d1, (byte)0, i); if (j == i) { i++; break; } i = j + 1; i += 18 + BitConverter.ToUInt16(d1, i + 4); continue; }
                                string n = s(); if (n == "") break; int antes = BitConverter.ToUInt16(d1, i + 4); var a = new Parte { Arquivo = BitConverter.ToUInt16(d1, i + 6), Inicio = BitConverter.ToUInt32(d1, i + 8), Tamanho = BitConverter.ToUInt32(d1, i + 12) }; i += 18;
                                if (antes > 0) { a.Antes = new byte[antes]; Buffer.BlockCopy(d1, i, a.Antes, 0, antes); i += antes; } if (p.Contains("/stickers/") && (n.StartsWith("sig_") ? n.Contains("_gold") || n.Contains("_holo") || n.Contains("_foil") || n.Contains("_glitter") || n.Contains("1355") : n.IndexOf('_') != n.Length - 4)) continue; indice[p.Substring(16) + "/" + n] = a;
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

        public static BitmapSource Autografo(string nome) { if (!Abrir()) return null; foreach (var m in MAJORS) { var b = Ler("econ/stickers/" + m + "/sig_" + nome + "_png"); if (b != null) return b; } return null; }
        // o escudo do time, do adesivo do Major mais recente em que ele esteve
        internal static readonly Dictionary<string, string> TIMES = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "MOUZ", "mouz" }, { "FURIA", "furi" }, { "Vitality", "vita" }, { "BETBOOM", "bbt" }, { "Spirit", "spir" }, { "Aurora", "aura" }, { "Natus Vincere", "navi" }, { "NAVI", "navi" }, { "Falcons", "fal" }, { "The MongolZ", "mngz" }, { "FUT", "fut" }, { "G2", "g2" }, { "Nemiga", "nemi" }, { "1win", "one" }, { "Ninjas in Pyjamas", "nip" }, { "PARIVISION", "pvis" }, { "Legacy", "lgcy" }, { "Astralis", "astr" }, { "100 Thieves", "thv" }, { "Liquid", "liq" }, { "BIG", "big" }, { "MIBR", "mibr" }, { "fnatic", "fntc" }, { "B8", "b8" }, { "HEROIC", "hero" }, { "FlyQuest", "fq" }, { "Eternal Fire", "eter" }, { "M80", "m80" }, { "SINNERS", "sinn" }, { "FaZe", "faze" }, { "Virtus.pro", "vp" }, { "DENDELE", "dend" }, { "Imperial", "imp" }, { "GamerLegion", "gl" }, { "Wildcard", "wcrd" }, { "9z", "nine" }, { "Lynn Vision", "lynn" }, { "Metizport", "meti" }, { "NRG", "nrg" }, { "Chinggis Warriors", "chin" }, { "paiN", "pain" }, { "Monte", "mont" }, { "OG", "og" }, { "Complexity", "cplx" }, { "Cloud9", "c9" }, { "SAW", "saw" }, { "TYLOO", "tyl" }, { "Sharks", "shrk" }, { "RED Canids", "redc" }, { "Fluxo", "flux" }, { "The Huns", "huns" }, { "3DMAX", "3dm" }, { "Passion UA", "psnu" }, { "Rare Atom", "ratm" } };
        public static BitmapSource Escudo(string time) { string c; if (time == null || !TIMES.TryGetValue(time, out c) || !Abrir()) return null; foreach (var m in MAJORS.Take(8)) { var b = Ler("econ/stickers/" + m + "/" + c + "_png"); if (b != null) return b; } return null; }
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
