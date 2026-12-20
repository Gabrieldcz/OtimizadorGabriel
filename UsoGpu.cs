// Uso da placa de vídeo (motor 3D) em qualquer marca, pelo contador "GPU Engine" do Windows (o mesmo do Gerenciador de Tarefas).
// Usa o nome em inglês do contador (PdhAddEnglishCounter), então funciona com o Windows em português.
// Serve para dizer, no teste de FPS, se quem limita é o processador ou a placa de vídeo.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace REIOtimizador
{
    public sealed class UsoGpu : IDisposable
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string src, IntPtr user, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr q, string path, IntPtr user, out IntPtr c);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr c, uint fmt, ref uint size, out uint count, IntPtr buf);
        [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr q);
        const uint PDH_FMT_DOUBLE = 0x200, PDH_FMT_NOCAP100 = 0x8000;

        IntPtr q, c; Thread t; volatile bool vivo; readonly List<double> amostras = new List<double>();

        // só abre o contador; quem chama lê quando quiser
        internal bool Abrir()
        {
            try
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out q) != 0) return false;
                if (PdhAddEnglishCounter(q, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out c) != 0) { PdhCloseQuery(q); q = IntPtr.Zero; return false; }
                PdhCollectQueryData(q); return true;
            }
            catch { return false; }
        }

        // começa a amostrar a cada 500 ms numa thread separada
        public bool Iniciar()
        {
            try
            {
                if (!Abrir()) return false;
                vivo = true; t = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.Start();
                return true;
            }
            catch { return false; }
        }

        void Loop()
        {
            while (vivo)
            {
                Thread.Sleep(500);
                double v = Ler();
                if (!double.IsNaN(v)) lock (amostras) amostras.Add(v);
            }
        }

        // soma do motor 3D de todos os processos (é o que o Gerenciador de Tarefas mostra), limitada a 100
        internal double Ler()
        {
            try
            {
                if (PdhCollectQueryData(q) != 0) return double.NaN;
                uint size = 0, n;
                PdhGetFormattedCounterArray(c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref size, out n, IntPtr.Zero);
                if (size == 0) return double.NaN;
                IntPtr buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (PdhGetFormattedCounterArray(c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref size, out n, buf) != 0) return double.NaN;
                    // PDH_FMT_COUNTERVALUE_ITEM_W: ponteiro do nome + { CStatus (4) + 4 de alinhamento + double }
                    // cada placa tem as suas instâncias ("pid_1234_luid_0x..._0x..._phys_0_eng_0_engtype_3D"): soma por placa e fica com a mais usada,
                    // senão num notebook híbrido a integrada (copiando os quadros) somaria com a dedicada
                    int item = IntPtr.Size + 16; var porPlaca = new Dictionary<string, double>();
                    for (int i = 0; i < n; i++)
                    {
                        IntPtr p = new IntPtr(buf.ToInt64() + i * item);
                        uint st = (uint)Marshal.ReadInt32(p, IntPtr.Size);
                        if (st != 0 && st != 1) continue; // PDH_CSTATUS_VALID_DATA / NEW_DATA
                        string nome = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)) ?? "";
                        var m = System.Text.RegularExpressions.Regex.Match(nome, @"luid_0x[0-9a-fA-F]+_0x[0-9a-fA-F]+_phys_\d+");
                        string k = m.Success ? m.Value : "";
                        double v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p, IntPtr.Size + 8));
                        double t; porPlaca.TryGetValue(k, out t); porPlaca[k] = t + v;
                    }
                    return porPlaca.Count == 0 ? 0 : Math.Min(100, porPlaca.Values.Max());
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { return double.NaN; }
        }

        // média do uso 3D no período (NaN se não teve amostra)
        public double Parar()
        {
            vivo = false; if (t != null) t.Join(2000);
            lock (amostras) return amostras.Count == 0 ? double.NaN : amostras.Average();
        }

        public void Dispose() { vivo = false; if (q != IntPtr.Zero) { PdhCloseQuery(q); q = IntPtr.Zero; } }
    }
}
