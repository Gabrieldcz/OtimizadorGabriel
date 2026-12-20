// Monitor na maior taxa de atualização que ele aceita na resolução atual (ex.: monitor de 144 Hz rodando a 60 Hz).
// Reversível: guarda a taxa de cada monitor (tipo "tela") e volta para ela.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace REIOtimizador
{
    public static class Tela
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string dev, int i, ref DISPLAY_DEVICE dd, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int modo, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr param);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")] static extern int VoltarGravado(string dev, IntPtr dm, IntPtr hwnd, int flags, IntPtr param);

        const int ATTACHED = 1, ENUM_CURRENT = -1, DM_FREQ = 0x400000, CDS_UPDATEREGISTRY = 1, CDS_TEST = 2;

        public class Monitor { public string Device, Nome, Id; public int Atual, Maximo, Largura, Altura; }

        static DEVMODE Novo() { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)); return d; }

        // monitores ligados, com a taxa atual e a maior aceita na MESMA resolução e cor
        public static List<Monitor> Listar()
        {
            var r = new List<Monitor>();
            try
            {
                for (int i = 0; i < 16; i++)
                {
                    var dd = new DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(dd);
                    if (!EnumDisplayDevices(null, i, ref dd, 0)) break;
                    if ((dd.StateFlags & ATTACHED) == 0) continue;
                    var cur = Novo();
                    if (!EnumDisplaySettings(dd.DeviceName, ENUM_CURRENT, ref cur)) continue;
                    int max = cur.dmDisplayFrequency;
                    var m = Novo();
                    for (int k = 0; EnumDisplaySettings(dd.DeviceName, k, ref m); k++)
                    {
                        if (m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight && m.dmBitsPerPel == cur.dmBitsPerPel
                            && (m.dmDisplayFlags & 2) == 0 /* entrelaçado: 1080i, pior que 60 Hz */ && m.dmDisplayFrequency > max && m.dmDisplayFrequency <= 1000) max = m.dmDisplayFrequency;
                        m = Novo();
                    }
                    var mo = new DISPLAY_DEVICE(); mo.cb = Marshal.SizeOf(mo); string id = EnumDisplayDevices(dd.DeviceName, 0, ref mo, 1) ? Modelo(mo.DeviceID) : null; // qual monitor está nessa saída
                    r.Add(new Monitor { Id = id, Device = dd.DeviceName, Nome = dd.DeviceString, Atual = cur.dmDisplayFrequency, Maximo = max, Largura = cur.dmPelsWidth, Altura = cur.dmPelsHeight });
                }
            }
            catch (Exception e) { Core.Log("   aviso: não leu os monitores (" + e.Message + ")"); }
            return r;
        }

        // depois de instalar driver: devolve a taxa de cada monitor (o driver novo pode renumerar as saídas, então casa pelo modelo)
        public static void Devolver(List<Monitor> antes)
        {
            foreach (var t in Listar())
            {
                var a = (t.Id != null && antes.Count(x => x.Id == t.Id) == 1 ? antes.First(x => x.Id == t.Id) : null) ?? antes.FirstOrDefault(x => x.Device == t.Device && (x.Id == null || t.Id == null || x.Id == t.Id));
                string erro;
                if (a != null && a.Atual > t.Atual && a.Largura == t.Largura && a.Altura == t.Altura && Mudar(t.Device, a.Atual, out erro)) Core.Log("   " + t.Nome + ": taxa devolvida para " + a.Atual + " Hz");
            }
        }

        // maior taxa que o monitor principal aceita nesta resolução (0 = não deu para ler)
        public static int MaiorHz(int largura, int altura)
        {
            try
            {
                // o jogo pode estar em qualquer monitor: com vários, só vale se todos derem o mesmo máximo (senão 0 = não mexe)
                int achado = -1;
                foreach (var mon in Listar())
                {
                    var cur = Novo(); if (!EnumDisplaySettings(mon.Device, ENUM_CURRENT, ref cur)) return 0;
                    int max = 0; var m = Novo();
                    for (int k = 0; EnumDisplaySettings(mon.Device, k, ref m); k++) { if (m.dmPelsWidth == largura && m.dmPelsHeight == altura && m.dmBitsPerPel == cur.dmBitsPerPel && (m.dmDisplayFlags & 2) == 0 && m.dmDisplayFrequency <= 1000 && m.dmDisplayFrequency > max) max = m.dmDisplayFrequency; m = Novo(); }
                    if (achado >= 0 && max != achado) return 0;
                    achado = max;
                }
                return Math.Max(achado, 0);
            }
            catch { return 0; }
        }

        // \\?\DISPLAY#AOC2402#5&1a2b&0&UID4352#{...}: só o modelo; o resto muda quando o mesmo monitor troca de porta
        internal static string Modelo(string id) { var m = System.Text.RegularExpressions.Regex.Match(id ?? "", @"DISPLAY#([^#]+)#"); return m.Success ? m.Groups[1].Value : id; }

        // 1 = 60 Hz "padrão do hardware"; frequências de 0/1 não são reais
        public static bool TemGanho() { return Listar().Exists(m => m.Atual > 1 && m.Maximo > m.Atual); }

        // pergunta se a imagem apareceu na taxa nova (a janela põe a dela); sem resposta vale "não"
        public static Func<string, string, bool> Confirmar;

        public static bool Mudar(string device, int hz, out string erro, bool gravar = true)
        {
            erro = null;
            var dm = Novo();
            if (!EnumDisplaySettings(device, ENUM_CURRENT, ref dm)) { erro = "não leu o modo atual"; return false; }
            dm.dmDisplayFrequency = hz; dm.dmFields = DM_FREQ;
            int t = ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
            if (t != 0) { erro = "o monitor recusou " + hz + " Hz (código " + t + ")"; return false; }
            int c = ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, gravar ? CDS_UPDATEREGISTRY : 0, IntPtr.Zero);
            if (c != 0) { erro = "o Windows não aplicou " + hz + " Hz (código " + c + ")"; return false; }
            return true;
        }

        public static void TaxaMaxima(string id)
        {
            string ficou = null;
            foreach (var m in Listar())
            {
                if (m.Atual <= 1 || m.Maximo <= m.Atual) { Core.Log("   = " + m.Nome + " já está em " + m.Atual + " Hz (máximo nesta resolução)"); continue; }
                bool primeira = Core.Find("tela", m.Device, m.Nome) == null; string erro;
                // como o próprio Windows faz: primeiro só experimenta. Cabo ou adaptador que não aguenta deixa a tela preta, e ela volta sozinha
                if (!Core.Simular && Confirmar != null)
                {
                    if (!Mudar(m.Device, m.Maximo, out erro, false)) { Core.Log("   aviso: " + m.Nome + ": " + erro + "; ficou em " + m.Atual + " Hz"); ficou = erro; continue; }
                    if (!Confirmar(m.Device, "O monitor passou de " + m.Atual + " para " + m.Maximo + " Hz. A imagem está normal?"))
                    {
                        string e2; bool voltou = Mudar(m.Device, m.Atual, out e2);
                        if (!voltou) voltou = VoltarGravado(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero) == 0; // o monitor sumiu do Windows: o modo gravado ainda é o antigo
                        ficou = "a imagem em " + m.Maximo + " Hz não foi confirmada, então " + (voltou ? "voltou para " + m.Atual + " Hz" : "o app tentou voltar para " + m.Atual + " Hz e o Windows recusou (reinicie o PC para voltar)") + ". Se a imagem estava boa, ligue de novo e clique em \"Manter\"";
                        Core.Log("   " + m.Nome + ": " + ficou); continue;
                    }
                }
                var velha = Core.Find("tela", m.Device, m.Nome); if (velha != null && !string.IsNullOrEmpty(velha.Kind) && !string.IsNullOrEmpty(m.Id) && velha.Kind != m.Id) { Core.Backup.Remove(velha); primeira = true; } // outro monitor nesta saída: a taxa original é a dele
                Core.Registrar(new Mudanca { Item = id, Tipo = "tela", Alvo = m.Device, Nome = m.Nome, Kind = m.Id, Antes = m.Atual.ToString(), Depois = m.Maximo.ToString() });
                if (Core.Simular) { Core.Log("   [simulação] " + m.Nome + " (" + m.Largura + "x" + m.Altura + "): " + m.Atual + " Hz -> " + m.Maximo + " Hz"); continue; }
                if (Mudar(m.Device, m.Maximo, out erro)) Core.Log("   " + m.Nome + ": " + m.Atual + " Hz -> " + m.Maximo + " Hz");
                else { Core.Log("   aviso: " + m.Nome + ": " + erro + "; ficou em " + m.Atual + " Hz"); Core.NaoEntrou("tela", m.Device, m.Nome, primeira); }
            }
            if (ficou != null && !Core.Backup.Exists(x => x.Tipo == "tela" && x.Item == id)) throw new Exception(ficou);
        }

        // o monitor em que a taxa foi mudada. Driver novo ou cabo em outra porta troca DISPLAY1 por DISPLAY2: aí vale o modelo
        internal static Monitor DaMudanca(List<Monitor> l, Mudanca m)
        {
            if (string.IsNullOrEmpty(m.Kind)) return l.Find(x => x.Device == m.Alvo);
            return l.Find(x => x.Device == m.Alvo && x.Id == m.Kind) ?? l.Find(x => x.Id == m.Kind);
        }
        public static bool Desfazer(Mudanca m)
        {
            int hz; if (m.DaPessoa || !int.TryParse(m.Antes, out hz)) return true;
            var t = DaMudanca(Listar(), m); if (t == null) { Core.Log("   " + (m.Nome ?? m.Alvo) + " não está ligado neste PC: nada para voltar"); return true; }
            string erro;
            if (Mudar(t.Device, hz, out erro)) return true;
            Core.Log("   aviso: " + (m.Nome ?? m.Alvo) + ": " + erro); return true; // monitor trocado ou desligado: nada a voltar
        }
    }
}
