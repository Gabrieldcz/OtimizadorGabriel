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
        const int NAO_COMPACTADO = 342;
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
            var riot = new HashSet<string>(Jogos.PastasRiot().Select(x => x.TrimEnd('\\')), StringComparer.OrdinalIgnoreCase);
            return Jogos.Pastas(an).Where(p =>
            {
                string eu = p.TrimEnd('\\') + "\\";
                if (riot.Any(x => eu.StartsWith(x + "\\", StringComparison.OrdinalIgnoreCase) || (x + "\\").StartsWith(eu, StringComparison.OrdinalIgnoreCase))) return false;
                try { if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return false; } catch { return false; } // atalho para outro disco: as contas seriam do disco errado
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

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int acesso, bool herda, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder nome, ref int tam);
        // algum processo rodando de dentro da pasta? Pede só o nome do arquivo (não lê a memória do jogo, o que anticheat corta);
        // processo que nem isso deixa ver conta como aberto se um .exe com o nome dele estiver na pasta
        internal static bool EmUso(string pasta)
        {
            string raiz = pasta.TrimEnd('\\') + "\\";
            foreach (var p in Process.GetProcesses())
                using (p)
                    try
                    {
                        if (p.Id <= 4) continue;
                        IntPtr h = OpenProcess(0x1000, false, p.Id); // PROCESS_QUERY_LIMITED_INFORMATION
                        if (h != IntPtr.Zero)
                            try { var sb = new StringBuilder(1024); int t = sb.Capacity; if (QueryFullProcessImageName(h, 0, sb, ref t) && sb.ToString().StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) return true; }
                            finally { CloseHandle(h); }
                        else if (Directory.Exists(pasta) && Directory.EnumerateFiles(pasta, p.ProcessName + ".exe", SearchOption.AllDirectories).Any()) return true;
                    }
                    catch { }
            return false;
        }

        public static void Aplicar(string id, Analise an)
        {
            var pastas = Alvos(an); double total = 0; int feitos = 0; var abertos = new List<string>();
            semEspaco = 0;
            if (Core.Simular) { Core.Log("   [simulação] compactaria " + pastas.Count + (pastas.Count == 1 ? " jogo" : " jogos")); return; }
            foreach (var p in pastas)
            {
                if (EmUso(p)) { Core.Log("   " + Path.GetFileName(p) + " está aberto: pulado"); abertos.Add(Path.GetFileName(p)); continue; }
                total += Pasta(id, p); feitos++;
            }
            if (feitos == 0 && abertos.Count > 0) throw new Exception("nada foi mudado: feche " + string.Join(", ", abertos) + " e ligue de novo");
            if (!Core.Backup.Any(m => m.Tipo == "compactado"))
                throw new Exception(semEspaco > 0 ? "falta espaço livre para trabalhar: libere uns " + (int)Math.Ceiling(semEspaco / 1e9 + 1) + " GB (a página Limpeza ajuda) e ligue de novo"
                    : "não há o que ganhar: " + (abertos.Count > 0 ? string.Join(", ", abertos) + (abertos.Count == 1 ? " está aberto" : " estão abertos") + ", e os outros jogos já vêm compactados" : "os seus jogos já vêm compactados de fábrica"));
            Core.Log("   espaço liberado: " + total.ToString("0.0") + " GB. Jogo que atualizar volta a crescer aos poucos; para compactar de novo, desligue e ligue");
        }

        // sem seguir atalhos de pasta (junções, muito usadas por mods) e sem desistir do jogo por causa de uma pasta sem permissão
        static IEnumerable<string> Arquivos(string pasta)
        {
            string[] fs = new string[0], ds = new string[0];
            try { fs = Directory.GetFiles(pasta); ds = Directory.GetDirectories(pasta); } catch (Exception e) { Core.Log("   " + pasta + ": " + e.Message); }
            foreach (var f in fs) yield return f;
            foreach (var d in ds)
            {
                bool atalho = true; try { atalho = (File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0; } catch { }
                if (!atalho) foreach (var f in Arquivos(d)) yield return f;
            }
        }

        static long semEspaco; // o menor arquivo que ficou de fora por falta de espaço para trabalhar
        internal static double Pasta(string id, string pasta)
        {
            string ind = Indice(pasta); long antes = 0, depois = 0; int n = 0, cheio = 0; bool anotado = false; var t = Stopwatch.StartNew();
            Directory.CreateDirectory(Path.GetDirectoryName(ind));
            var ja = new HashSet<string>(File.Exists(ind) ? File.ReadAllLines(ind, Encoding.UTF8) : new string[0], StringComparer.OrdinalIgnoreCase);
            Core.Log("   " + Path.GetFileName(pasta) + ": procurando o que encolhe…");
            foreach (var f in Arquivos(pasta).Select(x => { try { return new { x, t = new FileInfo(x).Length }; } catch { return new { x, t = 0L }; } }).OrderBy(x => x.t).Select(x => x.x).ToList()) // do menor para o maior: cada um abre espaço para o próximo
                try
                {
                    var fi = new FileInfo(f);
                    if (fi.Length < 256 * 1024 || Regex.IsMatch(f, @"(?i)\.(exe|dll|sys|ini|cfg|log|sav)$")) continue;
                    if ((fi.Attributes & (FileAttributes.Compressed | FileAttributes.Encrypted | FileAttributes.SparseFile | FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0) continue;
                    if (Compactado(f) || !Encolhe(f, fi.Length)) continue; // o que a própria pessoa compactou não é do app: não entra na lista
                    var d = Disco(f); if (d == null) continue;
                    if (d.AvailableFreeSpace < fi.Length + (1L << 30)) { cheio++; if (semEspaco == 0 || fi.Length < semEspaco) semEspaco = fi.Length; continue; } // o Windows grava a versão menor antes de soltar a grande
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
            Core.Log("   " + Path.GetFileName(pasta) + ": " + (n == 0 && cheio > 0 ? "falta espaço livre para trabalhar" : n == 0 ? "já vem compactado de fábrica; nada a ganhar" : n + (n == 1 ? " arquivo, " : " arquivos, ") + gb.ToString("0.00") + " GB a menos em " + (int)t.Elapsed.TotalSeconds + " s" + (cheio > 0 ? "; " + cheio + (cheio == 1 ? " arquivo grande ficou" : " arquivos grandes ficaram") + " de fora por falta de espaço livre" : "")));
            return gb;
        }

        public static bool Desfazer(Mudanca m)
        {
            if (string.IsNullOrEmpty(m.Antes) || !File.Exists(m.Antes)) { Core.Log("   " + m.Nome + ": a lista do que foi compactado não existe mais; o jogo continua funcionando normalmente"); return true; }
            if (Disco(m.Alvo) == null) { Core.Log("   " + m.Nome + ": o disco " + m.Alvo.Substring(0, 2) + " não está ligado agora; conecte e tente de novo"); return false; }
            if (!Directory.Exists(m.Alvo)) { Core.Log("   " + m.Nome + " não está mais neste PC; nada para voltar"); try { File.Delete(m.Antes); } catch { } return true; }
            if (EmUso(m.Alvo)) { Core.Log("   " + m.Nome + " está aberto: feche o jogo e tente de novo"); return false; }
            int falhas = 0; var lista = File.ReadAllLines(m.Antes, Encoding.UTF8).Where(x => x.Length > 0).ToList();
            // voltar ao tamanho normal ocupa o espaço que tinha sido liberado: confere antes, para não encher o disco no meio
            long precisa = lista.Select(x => Path.Combine(m.Alvo, x)).Where(x => File.Exists(x) && Compactado(x)).Sum(x => Math.Max(0, new FileInfo(x).Length - NoDisco(x))), livre = Disco(m.Alvo).AvailableFreeSpace;
            if (precisa > 0 && livre < precisa + (1L << 30)) { Core.Log("   " + m.Nome + ": voltar ao tamanho normal precisa de " + (precisa / 1e9 + 1).ToString("0.0") + " GB livres e o disco tem " + (livre / 1e9).ToString("0.0") + "; libere espaço e tente de novo"); return false; }
            foreach (var rel in lista)
            {
                string f = Path.Combine(m.Alvo, rel);
                try
                {
                    if (!File.Exists(f)) continue; // apagado por uma atualização do jogo
                    int erro = Pedir(f, VER, null); if (erro == NAO_COMPACTADO) continue; // regravado pela atualização
                    if (erro == 0) erro = Pedir(f, TIRAR, null); // arquivo em uso lança exceção e conta como falha: a lista fica guardada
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
