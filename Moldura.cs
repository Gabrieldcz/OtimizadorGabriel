// Janela sem a barra de título do Windows: o app ocupa a janela inteira e desenha os próprios botões
// de minimizar, maximizar e fechar. A moldura do Windows continua existindo (fica invisível), então
// sombra, cantos arredondados do Windows 11, encaixe nas bordas da tela e redimensionar pelas bordas seguem funcionando.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace REIOtimizador
{
    public partial class Janela
    {
        const int WM_NCCALCSIZE = 0x83, WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2, HTTOP = 12;

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        Panel barraTopo;
        BotaoJanela btnMin, btnMax, btnFechar;

        protected override void WndProc(ref Message m)
        {
            // tira só a faixa da barra de título; as bordas laterais e de baixo (invisíveis no Windows 10/11) ficam para redimensionar
            if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
            {
                var antes = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
                base.WndProc(ref m);
                var r = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
                // maximizada, a janela passa da tela pela espessura da moldura: desconta para o topo não ficar cortado
                r.Top = antes.Top + (IsZoomed(Handle) ? r.Left - antes.Left : 0);
                Marshal.StructureToPtr(r, m.LParam, false);
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        // chamado no OnHandleCreated: faz o Windows recalcular a moldura já sem a barra de título
        void AplicarMoldura()
        {
            try { SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020); } catch { } // NOSIZE|NOMOVE|NOZORDER|NOACTIVATE|FRAMECHANGED
        }

        // faixa fina no topo da área da direita com os botões da janela; o topo do menu e o cabeçalho servem para arrastar
        void MontarMoldura()
        {
            barraTopo = new Panel { Dock = DockStyle.Top, Height = Tema.P(32), BackColor = Tema.Fundo };
            btnFechar = new BotaoJanela("", true) { Dock = DockStyle.Right };
            btnMax = new BotaoJanela("", false) { Dock = DockStyle.Right };
            btnMin = new BotaoJanela("", false) { Dock = DockStyle.Right };
            btnFechar.Click += (s, e) => Close();
            btnMax.Click += (s, e) => AlternarMaximizar();
            btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
            barraTopo.Controls.Add(btnMin); barraTopo.Controls.Add(btnMax); barraTopo.Controls.Add(btnFechar);
            principal.Controls.Add(barraTopo); // entra por último: fica acima do cabeçalho

            Arrastavel(barraTopo, true);
            Arrastavel(cabecalho, false);
            Arrastavel(lblTitulo, false);
            Arrastavel(lblSub, false);
            Arrastavel(lateral, true, Tema.P(110));
            foreach (Control c in lateral.Controls)
                if (c != lblVersao && !(c is ItemMenu) && c.Bottom <= Tema.P(110)) Arrastavel(c, false);

            Resize += (s, e) =>
            {
                bool max = WindowState == FormWindowState.Maximized;
                btnMax.Icone = max ? "" : "";
                btnMax.Invalidate();
            };
        }

        void AlternarMaximizar()
        {
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        // arrastar move a janela (com encaixe nas bordas da tela), clique duplo maximiza/restaura;
        // com bordaTopo, os primeiros pixels de cima redimensionam a janela pela borda de cima
        void Arrastavel(Control c, bool bordaTopo, int limiteY = int.MaxValue)
        {
            int borda = Tema.P(5);
            if (bordaTopo)
                c.MouseMove += (s, e) =>
                {
                    bool topo = e.Y < borda && WindowState == FormWindowState.Normal && TopoDaJanela(c);
                    c.Cursor = topo ? Cursors.SizeNS : Cursors.Default;
                };
            c.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Left || e.Y > limiteY) return;
                if (e.Clicks == 2) { AlternarMaximizar(); return; }
                bool topo = bordaTopo && e.Y < borda && WindowState == FormWindowState.Normal && TopoDaJanela(c);
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)(topo ? HTTOP : HTCAPTION), IntPtr.Zero);
            };
        }

        bool TopoDaJanela(Control c) { return c.PointToScreen(Point.Empty).Y - PointToScreen(Point.Empty).Y <= 1; }
    }

    // botão da janela (minimizar, maximizar, fechar) no estilo escuro do app; o fechar fica vermelho no hover
    public class BotaoJanela : Desenhado
    {
        public string Icone;
        readonly bool fechar;
        static Font fonteIcone;
        static Font FonteIcone { get { return fonteIcone ?? (fonteIcone = new Font("Segoe MDL2 Assets", 7.5f)); } }
        public BotaoJanela(string icone, bool ehFechar)
        {
            Icone = icone; fechar = ehFechar; TabStop = false;
            Size = new Size(Tema.P(46), Tema.P(32));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color fundoHover = fechar ? Color.FromArgb(232, 17, 35) : Tema.PainelHover;
            if (hv > 0) using (var b = new SolidBrush(Color.FromArgb((int)(255 * hv * (apertado ? 0.8f : 1f)), fundoHover))) g.FillRectangle(b, ClientRectangle);
            Color cor = fechar ? Tema.Misturar(Tema.Suave, Color.White, hv) : Tema.Misturar(Tema.Suave, Tema.Texto, hv);
            if (Tema.TemIcones)
                TextRenderer.DrawText(g, Icone, FonteIcone, ClientRectangle, cor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            else
            {
                string t = fechar ? "✕" : Icone == "" ? "–" : "□";
                TextRenderer.DrawText(g, t, Tema.Corpo, ClientRectangle, cor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}
