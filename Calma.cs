// Espera o PC assentar antes de medir: programas que abrem com o Windows, Afterburner, disco e jogo em tela cheia.
// Sem isso o teste DEPOIS, logo após ligar, sairia pior (ou melhor) só pela hora em que foi feito.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace REIOtimizador
{
    public static class Calma
    {
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long ocioso, out long kernel, out long usuario);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int estado);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string src, IntPtr user, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr q, string path, IntPtr user, out IntPtr c);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll")] static extern int PdhGetFormattedCounterValue(IntPtr c, uint fmt, IntPtr tipo, out VALOR v);
        [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr q);
        [StructLayout(LayoutKind.Explicit, Size = 16)] struct VALOR { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Num; }

        public class Leitura { public double Cpu, Disco; public bool Assentou; public int Segundos; }

        public const int JANELA = 15;             // segundos seguidos de PC quieto
        const int LOGON = 120;                    // o Afterburner abre 90 s depois do logon e os programas do Windows entram aos poucos: antes disso o PC ainda não é o do dia a dia
        const double CPU_QUIETO = 12, DISCO_QUIETO = 25;

        // quanto de processador pode estar em uso: o mesmo do ANTES com folga, para um programa que fica sempre aberto não segurar o teste
        public static double Limite(double cpuAntes) { return double.IsNaN(cpuAntes) ? CPU_QUIETO : Math.Max(CPU_QUIETO, Math.Min(60, cpuAntes + 5)); }
        public static bool Quieto(List<double> cpu, List<double> disco, double limite)
        {
            if (cpu.Count < JANELA) return false;
            return cpu.Skip(cpu.Count - JANELA).Average() <= limite && (disco.Count < JANELA || disco.Skip(disco.Count - JANELA).Average() <= DISCO_QUIETO);
        }

        // no ANTES não há com o que comparar: programas que ficam sempre abertos (Discord, navegador, papel de parede animado) são o normal deste PC.
        // Vale quando o uso parou de mudar por 30 s; um programa instalando ou carregando sobe e desce
        public static bool Estavel(List<double> cpu, List<double> disco)
        {
            if (cpu.Count < 45) return false;
            var f = Enumerable.Range(0, 3).Select(i => cpu.Skip(cpu.Count - 30 + i * 10).Take(10).Average()).ToArray();
            return f.Max() <= 40 && f.Max() - f.Min() <= 4 && (disco.Count < JANELA || disco.Skip(disco.Count - JANELA).Average() <= DISCO_QUIETO);
        }

        // jogo ou vídeo em tela cheia na frente: medir agora atrapalharia a pessoa e daria número errado
        internal static bool TelaCheia() { int e; try { return SHQueryUserNotificationState(out e) == 0 && (e == 2 || e == 3); } catch { return false; } }

        // há quanto tempo a pessoa entrou no Windows (o Explorer da sessão dela)
        internal static double SegundosDeLogon()
        {
            try
            {
                int s = Process.GetCurrentProcess().SessionId; double v = double.MaxValue;
                foreach (var p in Process.GetProcessesByName("explorer")) using (p) try { if (p.SessionId == s) v = Math.Min(v, (DateTime.Now - p.StartTime).TotalSeconds); } catch { }
                return v < 0 ? double.MaxValue : v; // relógio acertado depois do logon: não segura
            }
            catch { return double.MaxValue; }
        }

        // o que o próprio app usou: a animação da tela de espera não conta como PC ocupado
        static long Meu() { try { using (var p = Process.GetCurrentProcess()) return p.TotalProcessorTime.Ticks; } catch { return 0; } }

        // maximo em segundos; o tempo com jogo em tela cheia não conta. parar() = a pessoa cancelou
        public static Leitura Esperar(double cpuAntes, int maximo, bool esperarTelaCheia, Action<string> status, Func<bool> parar)
        {
            var r = new Leitura { Cpu = double.NaN, Disco = double.NaN }; if (Testes.Falso != null) { r.Assentou = true; r.Cpu = 3; r.Disco = 0; return r; }
            var cpu = new List<double>(); var disco = new List<double>();
            IntPtr q = IntPtr.Zero, c = IntPtr.Zero; bool temDisco = false;
            try { temDisco = PdhOpenQuery(null, IntPtr.Zero, out q) == 0 && PdhAddEnglishCounter(q, @"\PhysicalDisk(_Total)\% Idle Time", IntPtr.Zero, out c) == 0 && PdhCollectQueryData(q) == 0; } catch { }
            long oc0, ke0, us0, eu0 = Meu(); GetSystemTimes(out oc0, out ke0, out us0);
            double limite = Limite(cpuAntes), logon = SegundosDeLogon(); var rel = Stopwatch.StartNew();
            try
            {
                for (int t = 0; t < maximo && !parar(); )
                {
                    for (int i = 0; i < 4 && !parar(); i++) Thread.Sleep(250);
                    if (esperarTelaCheia && TelaCheia()) { status("Esperando você sair da tela cheia para fazer o teste…"); cpu.Clear(); disco.Clear(); GetSystemTimes(out oc0, out ke0, out us0); eu0 = Meu(); if (temDisco) PdhCollectQueryData(q); continue; }
                    t++;
                    long oc, ke, us;
                    if (GetSystemTimes(out oc, out ke, out us)) { long tot = (ke - ke0) + (us - us0); long eu = Meu(); if (tot > 0) cpu.Add(Math.Max(0, Math.Min(100, 100.0 * (tot - (oc - oc0) - (eu - eu0)) / tot))); eu0 = eu; oc0 = oc; ke0 = ke; us0 = us; }
                    VALOR v;
                    if (temDisco && PdhCollectQueryData(q) == 0 && PdhGetFormattedCounterValue(c, 0x200, IntPtr.Zero, out v) == 0 && v.Status <= 1) disco.Add(Math.Max(0, Math.Min(100, 100 - v.Num)));
                    int n = Math.Min(JANELA, cpu.Count); if (n > 0) r.Cpu = cpu.Skip(cpu.Count - n).Average();
                    n = Math.Min(JANELA, disco.Count); if (n > 0) r.Disco = disco.Skip(disco.Count - n).Average();
                    double falta = LOGON - logon - rel.Elapsed.TotalSeconds;
                    if (falta <= 0 && (Quieto(cpu, disco, limite) || (double.IsNaN(cpuAntes) && Estavel(cpu, disco)))) { r.Assentou = true; break; }
                    status(falta > 0 ? "Esperando o Windows terminar de abrir tudo (" + (int)Math.Ceiling(falta) + " s)…"
                        : "Esperando o PC ficar quieto: processador em " + (double.IsNaN(r.Cpu) ? "–" : r.Cpu.ToString("F0") + "%") + (double.IsNaN(r.Disco) ? "" : ", disco em " + r.Disco.ToString("F0") + "%") + "…");
                }
            }
            finally { if (q != IntPtr.Zero) PdhCloseQuery(q); }
            r.Segundos = (int)rel.Elapsed.TotalSeconds;
            return r;
        }
    }
}
