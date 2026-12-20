// Leitura ao vivo de uso de CPU, RAM e GPU para o monitor da tela inicial.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace REIOtimizador
{
    public class Sensores
    {
        public float Cpu, Ram, Gpu = -1; // em %; Gpu = -1 quando o Windows não informa
        public double RamUsadaGB, RamTotalGB;

        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long ocioso, out long kernel, out long usuario);

        [StructLayout(LayoutKind.Sequential)]
        class MEMSTATUS
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMSTATUS));
            public uint dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMSTATUS m);

        long oc0, ke0, us0;
        bool gpuDesligada;
        public bool SemGpu { get { return gpuDesligada; } } // a primeira leitura só marca o começo: -1 nela não quer dizer que falta o contador
        UsoGpu gpu;

        public void Ler()
        {
            // CPU: fração do tempo que não ficou ociosa desde a última leitura (o kernel inclui o ocioso)
            long oc, ke, us;
            if (GetSystemTimes(out oc, out ke, out us))
            {
                long dOc = oc - oc0, dTot = (ke - ke0) + (us - us0);
                if (oc0 != 0 && dTot > 0) Cpu = Math.Max(0, Math.Min(100, 100f * (dTot - dOc) / dTot));
                oc0 = oc; ke0 = ke; us0 = us;
            }
            var m = new MEMSTATUS();
            if (GlobalMemoryStatusEx(m) && m.ullTotalPhys > 0)
            {
                RamTotalGB = m.ullTotalPhys / 1073741824.0;
                RamUsadaGB = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
                Ram = (float)(100 * RamUsadaGB / RamTotalGB);
            }
            LerGpu();
        }

        // GPU: a placa mais usada, somando os motores 3D de todos os processos (é o que o Gerenciador de Tarefas mostra). Uma coleta só para todos:
        // um contador por processo relia a lista inteira a cada um, e num PC de 4 threads isso pesava.
        // Existe no Windows 10 1709 em diante; se não existir ou der erro, o monitor mostra "indisponível".
        void LerGpu()
        {
            if (gpuDesligada) return;
            if (gpu == null)
            {
                gpu = new UsoGpu();
                if (!gpu.Abrir()) { gpuDesligada = true; Gpu = -1; Core.Log("Monitor: uso da GPU indisponível neste Windows."); }
                return; // a primeira leitura só marca o começo
            }
            double v = gpu.Ler(); if (!double.IsNaN(v)) Gpu = (float)v;
        }
    }
}
