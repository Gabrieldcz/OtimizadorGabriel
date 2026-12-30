// Clipes: a parte do app que liga, configura e lista. Quem grava é o tools/REI_Clipes.exe, um processo à parte e sem administrador,
// que continua valendo com o app fechado. Desligado (o padrão), nada disso roda nem fica no PC além do arquivo do programa.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace REIOtimizador
{
    static class Clipes
    {
        public const string TAREFA = "OtimizadorGabriel_Clipes", EXE = "REI_Clipes.exe";
        public class Ajuste { public bool Ligado; public int Segundos = 30, Tecla = 0x78, Mod, Nivel = 1, Som = 1; public string Pasta; }
        public class Clipe { public string Arquivo, Jogo; public DateTime Quando; public long Bytes; public double Segundos; }
        // o tamanho de um clipe é o do vídeo comprimido: Mbps x segundos / 8
        public static readonly int[] MBPS = { 8, 16, 28 };
        public static int Megas(Ajuste a) { return (int)Math.Round(MBPS[a.Nivel] * a.Segundos / 8.0); }

        // ------------------------------------------------------------ a escolha da pessoa fica no mesmo arquivo que o gravador lê
        static string Ini { get { return Path.Combine(Core.Bin, "REI_Clipes.ini"); } }
        static Ajuste cfg; public static Ajuste Cfg { get { return cfg ?? (cfg = Ler()); } }
        public static string PastaPadrao { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Clipes"); } }
        static Ajuste Ler()
        {
            var a = new Ajuste { Pasta = PastaPadrao }; if (Otim.An != null && Otim.An.Fraco) a.Nivel = 0; // PC fraco começa no mais leve
            try
            {
                if (File.Exists(Ini)) foreach (var l in File.ReadAllLines(Ini, Encoding.UTF8))
                {
                    int i = l.IndexOf('='), n; if (i < 1) continue; string k = l.Substring(0, i), v = l.Substring(i + 1).Trim(); int.TryParse(v, out n); if (k == "jogos" || k == "pastas") listas += l + "\r\n";
                    if (k == "ligado") a.Ligado = n == 1; else if (k == "segundos" && n >= 10 && n <= 120) a.Segundos = n; else if (k == "tecla" && n > 0) a.Tecla = n; else if (k == "mod") a.Mod = n & 7; else if (k == "nivel") a.Nivel = Math.Max(0, Math.Min(2, n)); else if (k == "som") a.Som = Math.Max(0, Math.Min(2, n)); else if (k == "pasta" && v != "") a.Pasta = v;
                }
            }
            catch (Exception e) { Core.Log("aviso: os ajustes dos clipes não puderam ser lidos (" + e.Message + ")"); }
            return a;
        }
        static bool pausado;
        static void Gravar()
        {
            var a = Cfg; var s = new StringBuilder("ligado=" + (a.Ligado ? 1 : 0) + "\r\nsegundos=" + a.Segundos + "\r\ntecla=" + a.Tecla + "\r\nmod=" + a.Mod + "\r\nnivel=" + a.Nivel + "\r\nsom=" + a.Som + "\r\npasta=" + a.Pasta + "\r\n");
            if (pausado) s.Append("pausa=" + Process.GetCurrentProcess().Id + "\r\n");
            Directory.CreateDirectory(Core.Bin); File.WriteAllText(Ini, s.Append(listas).ToString(), new UTF8Encoding(true));
        }
        // procurar os jogos do PC leva um tempo: só ao ligar e uma vez por abertura do app, fora da tela
        static string listas = ""; static bool Procurar() { string[] js, ps; Otim.QuemEJogo(out js, out ps); string era = listas; listas = "jogos=" + string.Join(",", js) + "\r\n" + (ps.Length > 0 ? "pastas=" + string.Join("|", ps) + "\r\n" : ""); return era != listas; }
        public static void Renovar() { try { if (!Core.Simular && Cfg.Ligado && Procurar()) { Gravar(); Sinal("Mudou"); } } catch (Exception e) { Core.Log("aviso: a lista de jogos dos clipes não foi renovada (" + e.Message + ")"); } }
        // antes do Windows 11 o sistema só entrega o som do PC inteiro
        public static readonly bool SomDoJogo = Compilacao() >= 20348;
        static int Compilacao() { int n; try { return int.TryParse(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") as string, out n) ? n : 0; } catch { return 0; } }
        public static bool Sinal(string nome) { try { using (var e = EventWaitHandle.OpenExisting(@"Local\REI_Clipes_" + nome)) return e.Set(); } catch { return false; } }

        // devolve o motivo quando não dá; null = ligado
        public static string Ligar()
        {
            if (!Core.Simular)
            {
                if (!Core.TemTool(EXE)) return "O gravador de clipes não está no PC. O antivírus pode ter bloqueado: libere a pasta do app e abra de novo.";
                Core.Run(Core.Tool(EXE), "--testar", 20000); int c = Core.Codigo; if (c != 0) Core.Log("clipes: o teste do gravador devolveu " + c);
                if (c == 3) return "Os clipes precisam do Windows 10 1809 ou mais novo.";
                if (c == 2) return "A placa de vídeo deste PC não tem gravador de vídeo próprio. Sem ele, gravar derrubaria muito o FPS, então os clipes ficam desligados aqui.";
                if (c != 0) return "O gravador de clipes não abriu neste PC (código " + c + ").";
            }
            Cfg.Ligado = true; pausado = false; if (Core.Simular) return null; Procurar(); Gravar(); Core.FecharResidente("REI_Clipes");
            Core.Tarefa("clipes", TAREFA, Core.Tool(EXE), "", 20, "Guarda os últimos segundos do jogo para salvar um clipe", false, true, true); Core.RodarTarefa(TAREFA); Core.Log("clipes ligados: últimos " + Cfg.Segundos + " s"); return null;
        }
        public static void Desligar()
        {
            Cfg.Ligado = false; if (Core.Simular) return; try { Gravar(); } catch { }
            Sinal("Sair"); Core.Run("schtasks.exe", "/Delete /F /TN " + TAREFA, 15000); Core.FecharResidente("REI_Clipes"); Core.Log("clipes desligados");
        }
        public static void Mudar(Action<Ajuste> f) { f(Cfg); if (Core.Simular) return; Gravar(); if (Cfg.Ligado) Sinal("Mudou"); }
        // o app vai medir FPS: o gravador sai do caminho, senão o antes e o depois não seriam justos
        public static void Pausar(bool sim) { if (sim == pausado || (!Cfg.Ligado && sim)) return; pausado = sim; if (Core.Simular) return; try { Gravar(); Sinal("Mudou"); } catch (Exception e) { Core.Log("aviso: os clipes não pararam para a medição (" + e.Message + ")"); } }

        // ------------------------------------------------------------ o que o gravador está fazendo agora
        public static string Estado()
        {
            if (!Cfg.Ligado) return "desligado"; if (Core.Simular) return "parado"; try { var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"OtimizadorGabriel\clipes.estado"); return File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8).Trim() : "parado"; } catch { return "parado"; }
        }

        // ------------------------------------------------------------ tecla
        static readonly Dictionary<int, string> TECLAS = new Dictionary<int, string> { { 0x13, "Pause" }, { 0x21, "Page Up" }, { 0x22, "Page Down" }, { 0x23, "End" }, { 0x24, "Home" }, { 0x2D, "Insert" }, { 0x91, "Scroll Lock" }, { 0x6A, "Num *" }, { 0x6B, "Num +" }, { 0x6D, "Num -" }, { 0x6E, "Num ." }, { 0x6F, "Num /" } };
        public static string NomeTecla(int vk, int mod)
        {
            string n = vk >= 0x70 && vk <= 0x7A ? "F" + (vk - 0x6F) : vk >= 0x60 && vk <= 0x69 ? "Num " + (vk - 0x60) : TECLAS.ContainsKey(vk) ? TECLAS[vk] : mod != 0 && ((vk >= 'A' && vk <= 'Z') || (vk >= '0' && vk <= '9')) ? ((char)vk).ToString() : null; // letra sozinha não serve: é tecla de jogo
            return n == null ? null : ((mod & 2) != 0 ? "Ctrl+" : "") + ((mod & 1) != 0 ? "Alt+" : "") + ((mod & 4) != 0 ? "Shift+" : "") + n;
        }
        public static string TeclaAtual { get { return NomeTecla(Cfg.Tecla, Cfg.Mod) ?? "F9"; } }

        // ------------------------------------------------------------ os clipes salvos
        static readonly Regex NOME = new Regex(@"^(.+) (\d{4}-\d{2}-\d{2} \d{2}h\d{2}m\d{2})\.mp4$", RegexOptions.IgnoreCase);
        public static List<Clipe> Lista()
        {
            var r = new List<Clipe>(); DateTime q; try { if (!Directory.Exists(Cfg.Pasta)) return r; foreach (var f in new DirectoryInfo(Cfg.Pasta).EnumerateFiles("*.mp4")) { var m = NOME.Match(f.Name); if (m.Success && DateTime.TryParseExact(m.Groups[2].Value, "yyyy-MM-dd HH'h'mm'm'ss", null, System.Globalization.DateTimeStyles.None, out q)) r.Add(new Clipe { Arquivo = f.FullName, Jogo = m.Groups[1].Value, Quando = q, Bytes = f.Length }); } } catch (Exception e) { Core.Log("aviso: a pasta dos clipes não abriu (" + e.Message + ")"); }
            return r.OrderByDescending(c => c.Quando).ToList();
        }
        // o índice fica no começo do arquivo: basta ler o primeiro pedaço
        public static double Duracao(string arq)
        {
            try { using (var f = File.Open(arq, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { var b = new byte[4096]; int n = f.Read(b, 0, b.Length); for (int i = 4; i + 24 < n; i++) if (b[i] == 'm' && b[i + 1] == 'v' && b[i + 2] == 'h' && b[i + 3] == 'd' && b[i + 4] == 0) { Func<int, double> u = p => b[p] * 16777216.0 + b[p + 1] * 65536 + b[p + 2] * 256 + b[p + 3]; double e = u(i + 16); return e > 0 ? u(i + 20) / e : 0; } } } catch { }
            return 0;
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItemImageFactory { [PreserveSig] int GetImage(TAM t, int f, out IntPtr b); }
        [StructLayout(LayoutKind.Sequential)] struct TAM { public int cx, cy; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr c, [In] ref Guid i, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        // a mesma miniatura que o Explorer mostra
        public static System.Windows.Media.Imaging.BitmapSource Miniatura(string arq, int larg)
        {
            IntPtr h = IntPtr.Zero; try { var g = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f; SHCreateItemFromParsingName(arq, IntPtr.Zero, ref g, out f); if (f.GetImage(new TAM { cx = larg, cy = larg * 9 / 16 }, 0x1 | 0x8, out h) != 0 || h == IntPtr.Zero) return null; var b = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, System.Windows.Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return b; }
            catch { return null; } finally { if (h != IntPtr.Zero) DeleteObject(h); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct OPERACAO { public IntPtr janela; public int que; public string de, para; public ushort f; public bool parou; public IntPtr mapa; public string titulo; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref OPERACAO o);
        public static bool ParaLixeira(string arq) { var o = new OPERACAO { que = 3, de = arq + "\0", f = 0x40 | 0x10 | 0x4 | 0x400 }; return SHFileOperationW(ref o) == 0 && !o.parou && !File.Exists(arq); }
    }
}
