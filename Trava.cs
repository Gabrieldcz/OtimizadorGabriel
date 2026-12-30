// Trava o mouse e o teclado enquanto o app mede: um movimento no meio do teste muda o FPS e estraga a comparação.
// Saídas, sempre: segurar Esc por 3 segundos cancela o teste; Ctrl+Alt+Del é do Windows e nenhum programa trava; se o app fechar, a trava some junto.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace REIOtimizador
{
    public static class Trava
    {
        delegate IntPtr Gancho(int n, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Gancho f, IntPtr mod, int thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        const int SEGURAR = 3, MAXIMO = 20; // segundos de Esc; minutos até soltar sozinha, aconteça o que acontecer

        static readonly object cadeado = new object();
        static Thread fio; static volatile bool pausa, sair; static Action aoCancelar; static Action<int> aoSegurar; static readonly Stopwatch esc = new Stopwatch();
        public static bool Ligada { get { return fio != null && !pausa; } }

        // Nos jogos, a câmera lê o mouse por outro caminho (raw input), que nenhum programa consegue travar: visto no CS2 em 29/12/2026. O teclado para, o mouse não.
        // Por isso a trava conta quanto o mouse mexeu, e quem mede repete o trecho
        static volatile int mexeu; public static int Mexeu { get { return mexeu; } }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point p);

        // segurando(n) = quantos segundos de Esc faltam para cancelar (0 = soltou a tecla)
        public static void Ligar(Action cancelar, Action<int> segurando)
        {
            lock (cadeado)
            {
                pausa = sair = false; aoCancelar = cancelar; aoSegurar = segurando; if (fio != null) return; var foi = new ManualResetEvent(false); bool ok = false;
                fio = new Thread(() =>
                {
                    Gancho t = Tecla, m = Mouse; IntPtr mod = GetModuleHandle(null), ht = SetWindowsHookEx(13, t, mod, 0), hm = ht == IntPtr.Zero ? IntPtr.Zero : SetWindowsHookEx(14, m, mod, 0);
                    try
                    {
                        if (hm == IntPtr.Zero) { Core.Log("aviso: o Windows não deixou travar o mouse e o teclado (" + Marshal.GetLastWin32Error() + ")"); return; }
                        var c = new ApplicationContext(); ok = true; var rel = Stopwatch.StartNew(); int disse = 0; esc.Reset();
                        using (var r = new System.Windows.Forms.Timer { Interval = 100 })
                        {
                            r.Tick += (s, e) =>
                            {
                                if (sair) { c.ExitThread(); return; }
                                if (rel.Elapsed.TotalMinutes > MAXIMO) { Core.Log("aviso: a trava do mouse e do teclado passou de " + MAXIMO + " minutos e foi solta"); c.ExitThread(); return; }
                                int falta = esc.IsRunning ? Math.Max(1, SEGURAR - (int)esc.Elapsed.TotalSeconds) : 0; if (falta != disse) { disse = falta; Avisar(aoSegurar, falta); }
                                if (esc.IsRunning && esc.Elapsed.TotalSeconds >= SEGURAR) { esc.Reset(); var a = aoCancelar; c.ExitThread(); if (a != null) ThreadPool.QueueUserWorkItem(x => { try { a(); } catch { } }); }
                            };
                            r.Start(); foi.Set(); Application.Run(c);
                        }
                    }
                    catch (Exception e) { Core.Log("aviso: trava do mouse e do teclado: " + e.Message); }
                    finally { if (ht != IntPtr.Zero) UnhookWindowsHookEx(ht); if (hm != IntPtr.Zero) UnhookWindowsHookEx(hm); GC.KeepAlive(t); GC.KeepAlive(m); foi.Set(); if (Thread.CurrentThread == fio) fio = null; }
                }) { IsBackground = true, Priority = ThreadPriority.Highest }; // o Windows ignora o gancho que demora a responder
                fio.SetApartmentState(ApartmentState.STA); fio.Start(); foi.WaitOne(3000); if (ok) Core.Log("Mouse e teclado travados durante o teste (Esc por " + SEGURAR + " s cancela)");
            }
        }
        // a Steam pode perguntar algo ao abrir o jogo: a pessoa precisa conseguir responder
        public static void Pausar() { if (fio != null && !pausa) { pausa = true; esc.Reset(); Core.Log("Mouse e teclado livres por enquanto"); } }
        public static void Retomar() { if (fio != null && pausa) { pausa = false; Core.Log("Mouse e teclado travados de novo"); } }
        public static void Soltar()
        {
            lock (cadeado) { var f = fio; if (f == null) return; sair = true; if (f != Thread.CurrentThread && !f.Join(3000)) Core.Log("aviso: a trava demorou a sair"); fio = null; pausa = false; Core.Log("Mouse e teclado livres"); }
        }
        static void Avisar(Action<int> a, int n) { if (a != null) ThreadPool.QueueUserWorkItem(x => { try { a(n); } catch { } }); }

        static IntPtr Tecla(int n, IntPtr w, IntPtr l)
        {
            if (n < 0 || pausa) return CallNextHookEx(IntPtr.Zero, n, w, l);
            bool solta = (Marshal.ReadInt32(l, 8) & 0x80) != 0; if (Marshal.ReadInt32(l) == 27) { if (solta) esc.Reset(); else if (!esc.IsRunning) esc.Restart(); }
            return solta ? CallNextHookEx(IntPtr.Zero, n, w, l) : (IntPtr)1; // soltar passa: tecla que já estava apertada quando a trava ligou ficaria presa
        }
        static IntPtr Mouse(int n, IntPtr w, IntPtr l)
        {
            int m = (int)w; System.Drawing.Point p; if (n >= 0 && !pausa) { if (m != 0x200) mexeu += 100; else if (GetCursorPos(out p)) mexeu += Math.Max(1, Math.Abs(Marshal.ReadInt32(l) - p.X) + Math.Abs(Marshal.ReadInt32(l, 4) - p.Y)); }
            return n < 0 || pausa || m == 0x202 || m == 0x205 || m == 0x208 || m == 0x20C ? CallNextHookEx(IntPtr.Zero, n, w, l) : (IntPtr)1; // soltar o botão também passa
        }
    }
}
