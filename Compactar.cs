// Jogos menores no disco: usa a compactação transparente do próprio Windows 10/11 (a mesma do "compact /exe"), arquivo por arquivo.
// O jogo lê como se nada tivesse mudado. Só vale em HD (menos para ler) ou em SSD quase cheio (espaço): em SSD rápido e folgado, só custaria processador.
// Medido em 16/12/2026 com Sons Of The Forest: 15,99 GB viraram 12,59 GB em 15 s; ler tudo custou 4,7 s de processador; desfazer, 11 s.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace REIOtimizador
{
    public static class Compactar
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint cod, int[] ent, int tamEnt, int[] sai, int tamSai, out int lidos, IntPtr o);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetCompressedFileSizeW(string n, out uint alto);
        const uint POR = 0x9030C, VER = 0x90310, TIRAR = 0x90314; // FSCTL_SET / GET / DELETE_EXTERNAL_BACKING
        static readonly int[] XPRESS16K = { 1, 2, 1, 3, 0 };      // versão, provedor de arquivo, versão, algoritmo, opções
        const int NAO_COMPENSA = 344, SEM_ESPACO = 112;

        static int Pedir(string f, uint cod, int[] ent)
        {
            var atr = File.GetAttributes(f); int r;
            using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                int l; var sai = new int[16];
                r = DeviceIoControl(fs.SafeFileHandle, cod, ent, ent == null ? 0 : ent.Length * 4, cod == VER ? sai : null, cod == VER ? 64 : 0, out l, IntPtr.Zero) ? 0 : Marshal.GetLastWin32Error();
            }
            if (r == 0 && cod != VER && File.GetAttributes(f) != atr) File.SetAttributes(f, atr); // o Windows marca o arquivo como "mexido"
            return r;
        }
        internal static bool Compactado(string f) { try { return Pedir(f, VER, null) == 0; } catch { return false; } }
        static long NoDisco(string f) { uint a, b = GetCompressedFileSizeW(f, out a); return ((long)a << 32) | b; }

        // amostra em 6 pontos do arquivo: a maioria dos jogos já vem compactada, e nesses não há o que ganhar
        static bool Encolhe(string f, long tam)
        {
            var buf = new byte[16384]; long lido = 0, menor = 0;
            using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.RandomAccess))
                for (int i = 0; i < 6; i++)
                {
                    fs.Position = Math.Max(0, tam - buf.Length) * i / 5; int n = fs.Read(buf, 0, buf.Length); if (n <= 0) continue;
                    using (var ms = new MemoryStream()) { using (var d = new DeflateStream(ms, CompressionLevel.Fastest, true)) d.Write(buf, 0, n); lido += n; menor += Math.Min(n, ms.Length); }
                }
            return lido > 0 && menor < lido * 0.85;
        }

        static string Indice(string pasta) { return Path.Combine(Core.Base, "compactados", Regex.Replace(Path.GetFileName(pasta.TrimEnd('\\')), @"\W", "") + "_" + Math.Abs(pasta.ToLowerInvariant().GetHashCode()) + ".txt"); }
        static DriveInfo Disco(string p) { try { var d = new DriveInfo(p.Substring(0, 1)); return d.IsReady && d.DriveFormat == "NTFS" && d.DriveType == DriveType.Fixed ? d : null; } catch { return null; } }

        // Riot fica de fora: o anti-cheat dela trabalha junto do sistema, e o app não mexe nos arquivos desses jogos
        static List<string> Alvos(Analise an)
        {
            return Jogos.Pastas(an).Where(p =>
            {
                if (p.Length < 4 || p[1] != ':' || p.IndexOf("Riot Games", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                var d = Disco(p); if (d == null) return false;
                return PcFraco.EhHd(p[0]) == true || d.AvailableFreeSpace < d.TotalSize * 0.15;
            }).ToList();
        }
        public static string Motivo(Analise an)
        {
            if (Environment.OSVersion.Version.Major < 10) return "precisa do Windows 10 ou 11";
            if (Core.Backup.Any(m => m.Tipo == "compactado")) return null; // já ligado: o disco com folga agora não pode impedir de desligar
            return Alvos(an).Count > 0 ? null : "seus jogos já estão em SSD com espaço livre: compactar só gastaria processador";
        }

        static bool EmUso(string pasta)
        {
            return Process.GetProcesses().Any(p => { try { return p.MainModule.FileName.StartsWith(pasta.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); } catch { return false; } });
        }

        public static void Aplicar(string id, Analise an)
        {
            var pastas = Alvos(an); double total = 0; int feitos = 0; var abertos = new List<string>();
            if (Core.Simular) { Core.Log("   [simulação] compactaria " + pastas.Count + " jogo(s)"); return; }
            foreach (var p in pastas)
            {
                if (EmUso(p)) { Core.Log("   " + Path.GetFileName(p) + " está aberto: pulado"); abertos.Add(Path.GetFileName(p)); continue; }
                total += Pasta(id, p); feitos++;
            }
            if (feitos == 0 && abertos.Count > 0) throw new Exception("nada foi mudado: feche " + string.Join(", ", abertos) + " e ligue de novo");
            Core.Log("   espaço liberado: " + total.ToString("0.0") + " GB. Jogo que atualizar volta a crescer aos poucos; é só ligar de novo");
        }

        internal static double Pasta(string id, string pasta)
        {
            string ind = Indice(pasta); long antes = 0, depois = 0; int n = 0; bool anotado = false; var t = Stopwatch.StartNew();
            Directory.CreateDirectory(Path.GetDirectoryName(ind));
            var ja = new HashSet<string>(File.Exists(ind) ? File.ReadAllLines(ind, Encoding.UTF8) : new string[0], StringComparer.OrdinalIgnoreCase);
            string[] arquivos; try { arquivos = Directory.GetFiles(pasta, "*", SearchOption.AllDirectories); } catch (Exception e) { Core.Log("   " + pasta + ": " + e.Message); return 0; }
            Core.Log("   " + Path.GetFileName(pasta) + ": procurando o que encolhe…");
            foreach (var f in arquivos)
                try
                {
                    var fi = new FileInfo(f);
                    if (fi.Length < 256 * 1024 || Regex.IsMatch(f, @"(?i)\.(exe|dll|sys|ini|cfg|log|sav)$")) continue;
                    if ((fi.Attributes & (FileAttributes.Compressed | FileAttributes.Encrypted | FileAttributes.SparseFile | FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0) continue;
                    if (Compactado(f) || !Encolhe(f, fi.Length)) continue; // o que a própria pessoa compactou não é do app: não entra na lista
                    var d = Disco(f); if (d == null || d.AvailableFreeSpace < fi.Length + (1L << 30)) continue; // o Windows grava a versão menor antes de soltar a grande
                    string rel = f.Substring(pasta.TrimEnd('\\').Length + 1);
                    if (!anotado) Core.Registrar(new Mudanca { Item = id, Tipo = "compactado", Alvo = pasta, Nome = Path.GetFileName(pasta), Antes = ind, Existia = true });
                    anotado = true;
                    if (ja.Add(rel)) File.AppendAllText(ind, rel + "\r\n", new UTF8Encoding(false)); // anota antes: se a luz cair no meio, ainda dá para desfazer
                    int erro = Pedir(f, POR, XPRESS16K);
                    if (erro != 0) { if (erro != NAO_COMPENSA) Core.Log("   " + rel + ": o Windows recusou (erro " + erro + ")"); continue; }
                    antes += fi.Length; depois += NoDisco(f); n++;
                }
                catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException)) Core.Log("   " + f + ": " + e.Message); }
            double gb = (antes - depois) / 1e9;
            Core.Log("   " + Path.GetFileName(pasta) + ": " + (n == 0 ? "já vem compactado de fábrica; nada a ganhar" : n + " arquivo(s), " + gb.ToString("0.00") + " GB a menos em " + (int)t.Elapsed.TotalSeconds + " s"));
            return gb;
        }

        public static bool Desfazer(Mudanca m)
        {
            if (string.IsNullOrEmpty(m.Antes) || !File.Exists(m.Antes)) { Core.Log("   " + m.Nome + ": a lista do que foi compactado não existe mais; o jogo continua funcionando normal"); return true; }
            if (!Directory.Exists(m.Alvo)) { Core.Log("   " + m.Nome + " não está mais neste PC; nada para voltar"); try { File.Delete(m.Antes); } catch { } return true; }
            if (EmUso(m.Alvo)) { Core.Log("   " + m.Nome + " está aberto: feche o jogo e tente de novo"); return false; }
            int falhas = 0;
            foreach (var rel in File.ReadAllLines(m.Antes, Encoding.UTF8).Where(x => x.Length > 0))
            {
                string f = Path.Combine(m.Alvo, rel);
                try
                {
                    if (!File.Exists(f) || !Compactado(f)) continue; // apagado ou trocado por uma atualização do jogo
                    int erro = Pedir(f, TIRAR, null);
                    if (erro == SEM_ESPACO) { Core.Log("   falta espaço no disco para voltar ao tamanho normal: libere espaço e tente de novo"); return false; }
                    if (erro != 0) { falhas++; Core.Log("   " + rel + ": erro " + erro); }
                }
                catch (Exception e) { falhas++; Core.Log("   " + rel + ": " + e.Message); }
            }
            if (falhas == 0) try { File.Delete(m.Antes); } catch { }
            return falhas == 0;
        }
    }
}
