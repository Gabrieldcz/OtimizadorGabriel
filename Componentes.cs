// Componentes visuais da interface: tudo desenhado à mão no tema escuro com laranja.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace REIOtimizador
{
    // cores, fontes e escala (DPI) num lugar só
    public static class Tema
    {
        public static readonly Color Fundo = Color.FromArgb(18, 18, 22), Lateral = Color.FromArgb(23, 23, 29), Painel = Color.FromArgb(30, 30, 38),
            PainelHover = Color.FromArgb(36, 36, 46), Texto = Color.FromArgb(235, 235, 240), Suave = Color.FromArgb(150, 150, 165),
            Destaque = Color.FromArgb(255, 122, 26), DestaqueHover = Color.FromArgb(255, 146, 64), Verde = Color.FromArgb(70, 200, 120),
            Vermelho = Color.FromArgb(235, 85, 85), Linha = Color.FromArgb(46, 46, 58), Accent2 = Color.FromArgb(120, 70, 20),
            Trilho = Color.FromArgb(44, 44, 54), Amarelo = Color.FromArgb(255, 214, 0);

        public static float E = 1f; // fator de escala do monitor (1 = 96 DPI)
        public static int P(int v) { return (int)Math.Round(v * E); }

        public static Font Titulo, Subtitulo, Corpo, CorpoB, Pequena, PequenaB, Botao, Grande, Mono, Icone, IconeG;
        public static bool TemIcones;

        public static void Iniciar(float dpi)
        {
            E = dpi / 96f;
            Titulo = new Font("Segoe UI Semibold", 17f);
            Subtitulo = new Font("Segoe UI", 9.5f);
            Corpo = new Font("Segoe UI", 9.5f);
            CorpoB = new Font("Segoe UI Semibold", 10.5f);
            Pequena = new Font("Segoe UI", 8.75f);
            PequenaB = new Font("Segoe UI Semibold", 8f);
            Botao = new Font("Segoe UI Semibold", 9.5f);
            Grande = new Font("Segoe UI Semibold", 26f);
            Mono = new Font("Consolas", 8.75f);
            // ícones do próprio Windows 10/11 (Segoe MDL2 Assets); sem a fonte, a interface segue sem ícones
            using (var fs = new InstalledFontCollection())
                foreach (var f in fs.Families) if (f.Name == "Segoe MDL2 Assets") TemIcones = true;
            Icone = new Font(TemIcones ? "Segoe MDL2 Assets" : "Segoe UI", 12f);
            IconeG = new Font(TemIcones ? "Segoe MDL2 Assets" : "Segoe UI", 20f);
        }

        public static GraphicsPath Arredondado(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            if (d > r.Width) d = r.Width; if (d > r.Height) d = r.Height; if (d < 1) d = 1;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        public static void Texto1(Graphics g, string t, Font f, Rectangle r, Color c, TextFormatFlags extra = 0)
        {
            TextRenderer.DrawText(g, t, f, r, c, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | extra);
        }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr h, string app, string id);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        // barras de rolagem e cabeçalho escuros nos controles nativos (Win10 1809+; em versões antigas não faz nada)
        public static void Escurecer(Control c)
        {
            c.HandleCreated += (s, e) =>
            {
                try
                {
                    // na lista, só o cabeçalho (o tema no corpo desenha linhas de coluna na área vazia)
                    if (c is ListView) { IntPtr hd = SendMessage(c.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); if (hd != IntPtr.Zero) SetWindowTheme(hd, "DarkMode_ItemsView", null); }
                    else SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                }
                catch { }
            };
        }

        public static Color Misturar(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }

    // base de todo controle desenhado à mão: sem piscar, fundo igual ao do pai
    public class Desenhado : Control
    {
        protected bool hover, apertado;
        public Desenhado()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; apertado = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { apertado = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { apertado = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected Graphics Preparar(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            return g;
        }
    }

    public enum EstiloBotao { Primario, Secundario, Perigo, Fantasma }

    // botão arredondado (laranja cheio, escuro com borda, vermelho ou só texto)
    public class Botao : Desenhado
    {
        public EstiloBotao Estilo = EstiloBotao.Secundario;
        public string Icone; // glifo opcional da Segoe MDL2 Assets
        public Botao(string texto, EstiloBotao estilo)
        {
            Text = texto; Estilo = estilo; Cursor = Cursors.Hand; Font = Tema.Botao;
            Size = new Size(Tema.P(120), Tema.P(34));
        }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fundo, borda, txt;
            switch (Estilo)
            {
                case EstiloBotao.Primario: fundo = apertado ? Tema.Destaque : hover ? Tema.DestaqueHover : Tema.Destaque; borda = fundo; txt = Color.Black; break;
                case EstiloBotao.Perigo: fundo = hover ? Color.FromArgb(60, 30, 32) : Tema.Painel; borda = Tema.Vermelho; txt = Tema.Vermelho; break;
                case EstiloBotao.Fantasma: fundo = hover ? Tema.PainelHover : Color.Transparent; borda = fundo; txt = Tema.Texto; break;
                default: fundo = apertado ? Tema.Linha : hover ? Tema.Misturar(Tema.Trilho, Tema.Linha, 0.8f) : Tema.Trilho; borda = hover ? Tema.Destaque : Tema.Linha; txt = Tema.Texto; break;
            }
            if (!Enabled) { fundo = Tema.Trilho; borda = Tema.Linha; txt = Tema.Suave; }
            using (var p = Tema.Arredondado(r, Tema.P(6)))
            {
                if (fundo.A > 0) using (var b = new SolidBrush(fundo)) g.FillPath(b, p);
                using (var pen = new Pen(borda)) g.DrawPath(pen, p);
            }
            var rt = ClientRectangle;
            if (!string.IsNullOrEmpty(Icone) && Tema.TemIcones)
            {
                var tam = TextRenderer.MeasureText(Text, Font); int iw = Tema.P(22);
                int x0 = (Width - tam.Width - iw) / 2;
                TextRenderer.DrawText(g, Icone, Tema.Icone, new Rectangle(x0, 0, iw, Height), txt, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                rt = new Rectangle(x0 + iw, 0, Width - x0 - iw, Height);
                TextRenderer.DrawText(g, Text, Font, rt, txt, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            else TextRenderer.DrawText(g, Text, Font, rt, txt, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // item do menu lateral: ícone, nome, contador "ativas/total" e barra laranja quando selecionado
    public class ItemMenu : Desenhado
    {
        public string Icone, Contador;
        bool sel;
        public bool Selecionado { get { return sel; } set { sel = value; Invalidate(); } }
        public ItemMenu(string texto, string icone) { Text = texto; Icone = icone; Cursor = Cursors.Hand; Height = Tema.P(40); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            var r = new RectangleF(Tema.P(10), 2, Width - Tema.P(20), Height - 4);
            if (sel || hover) using (var p = Tema.Arredondado(r, Tema.P(6))) using (var b = new SolidBrush(sel ? Tema.Painel : Tema.Misturar(Tema.Lateral, Tema.Painel, 0.6f))) g.FillPath(b, p);
            if (sel) using (var b = new SolidBrush(Tema.Destaque)) using (var p = Tema.Arredondado(new RectangleF(Tema.P(10), Height / 2f - Tema.P(9), Tema.P(3), Tema.P(18)), 1.5f)) g.FillPath(b, p);
            int x = Tema.P(24);
            if (Tema.TemIcones && !string.IsNullOrEmpty(Icone))
            {
                TextRenderer.DrawText(g, Icone, Tema.Icone, new Rectangle(x, 0, Tema.P(24), Height), sel ? Tema.Destaque : Tema.Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                x += Tema.P(32);
            }
            int wc = 0;
            if (!string.IsNullOrEmpty(Contador))
            {
                wc = TextRenderer.MeasureText(Contador, Tema.PequenaB).Width + Tema.P(12);
                var rc = new RectangleF(Width - Tema.P(18) - wc, Height / 2f - Tema.P(10), wc, Tema.P(20));
                using (var p = Tema.Arredondado(rc, Tema.P(10))) using (var b = new SolidBrush(sel ? Tema.Accent2 : Tema.Trilho)) g.FillPath(b, p);
                TextRenderer.DrawText(g, Contador, Tema.PequenaB, Rectangle.Round(rc), sel ? Tema.Texto : Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            TextRenderer.DrawText(g, Text, sel ? Tema.Botao : Tema.Corpo, new Rectangle(x, 0, Width - x - wc - Tema.P(22), Height), sel ? Tema.Texto : Tema.Misturar(Tema.Suave, Tema.Texto, 0.5f), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // cartão de uma otimização: título, o que faz, situação e o botão que aplica na hora
    public class CartaoOtim : Desenhado
    {
        public Item It;
        public bool Ativo, Trabalhando;
        public string Info; // linha extra (ex.: "Liberou 320 MB", jogo escolhido)
        public event Action<CartaoOtim> Acionar;
        Rectangle rBotao;
        bool hoverBotao;

        public CartaoOtim(Item it) { It = it; Size = new Size(Tema.P(290), Tema.P(122)); }

        bool Indisponivel { get { return It.Motivo != null; } }

        public string TextoBotao
        {
            get
            {
                if (Trabalhando) return "Aplicando…";
                if (Indisponivel) return "Indisponível";
                if (It.Acao) return "Limpar agora";
                if (It.Id == "jogo" && !Ativo) return "Escolher jogo…";
                return Ativo ? "Desfazer" : "Ativar";
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = rBotao.Contains(e.Location);
            if (h != hoverBotao) { hoverBotao = h; Cursor = h && !Indisponivel ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hoverBotao = false; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && rBotao.Contains(e.Location) && !Indisponivel && !Trabalhando && Enabled && Acionar != null) Acionar(this);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            int pad = Tema.P(14);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color borda = Ativo ? Tema.Misturar(Tema.Linha, Tema.Verde, 0.45f) : hover ? Tema.Misturar(Tema.Linha, Tema.Destaque, 0.5f) : Tema.Linha;
            using (var p = Tema.Arredondado(r, Tema.P(8)))
            {
                using (var b = new SolidBrush(hover ? Tema.PainelHover : Tema.Painel)) g.FillPath(b, p);
                using (var pen = new Pen(borda)) g.DrawPath(pen, p);
            }
            // título (+ selo de reinício)
            var corTit = Indisponivel ? Tema.Suave : Tema.Texto;
            int wTit = Width - 2 * pad;
            if (It.Reboot && !Indisponivel)
            {
                string selo = "REINÍCIO"; int ws = TextRenderer.MeasureText(selo, Tema.PequenaB).Width + Tema.P(10);
                var rs = new RectangleF(Width - pad - ws, pad - 1, ws, Tema.P(17));
                using (var p = Tema.Arredondado(rs, Tema.P(4))) using (var pen = new Pen(Tema.Linha)) g.DrawPath(pen, p);
                TextRenderer.DrawText(g, selo, Tema.PequenaB, Rectangle.Round(rs), Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                wTit -= ws + Tema.P(8);
            }
            Tema.Texto1(g, It.Titulo, Tema.CorpoB, new Rectangle(pad, pad - Tema.P(2), wTit, Tema.P(22)), corTit);
            // descrição (até 2 linhas)
            TextRenderer.DrawText(g, Indisponivel ? "Não se aplica: " + It.Motivo + "." : It.Descricao ?? "", Tema.Pequena,
                new Rectangle(pad, pad + Tema.P(22), Width - 2 * pad, Tema.P(36)), Tema.Suave, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            // rodapé: situação à esquerda, botão à direita
            int hb = Tema.P(30), wb = Math.Max(Tema.P(104), TextRenderer.MeasureText(TextoBotao, Tema.Botao).Width + Tema.P(26));
            rBotao = new Rectangle(Width - pad - wb, Height - pad - hb, wb, hb);
            string sit; Color corSit;
            if (Indisponivel) { sit = "NÃO SE APLICA"; corSit = Tema.Suave; }
            else if (It.Acao) { sit = string.IsNullOrEmpty(Info) ? "SEM DESFAZER" : Info; corSit = string.IsNullOrEmpty(Info) ? Tema.Suave : Tema.Verde; }
            else if (Ativo) { sit = string.IsNullOrEmpty(Info) ? "ATIVO" : "ATIVO  •  " + Info; corSit = Tema.Verde; }
            else { sit = "DESLIGADO"; corSit = Tema.Suave; }
            int yb = rBotao.Y + hb / 2;
            using (var b = new SolidBrush(corSit)) g.FillEllipse(b, pad, yb - Tema.P(4), Tema.P(8), Tema.P(8));
            Tema.Texto1(g, sit, Tema.PequenaB, new Rectangle(pad + Tema.P(14), yb - Tema.P(9), rBotao.X - pad - Tema.P(22), Tema.P(18)), corSit, TextFormatFlags.VerticalCenter);
            // botão
            Color fb, bb, tb;
            if (Indisponivel || Trabalhando || !Enabled) { fb = Tema.Trilho; bb = Tema.Linha; tb = Tema.Suave; }
            else if (Ativo && !It.Acao) { fb = hoverBotao ? Color.FromArgb(60, 30, 32) : Tema.Painel; bb = hoverBotao ? Tema.Vermelho : Tema.Linha; tb = hoverBotao ? Tema.Vermelho : Tema.Texto; }
            else { fb = hoverBotao ? Tema.DestaqueHover : Tema.Destaque; bb = fb; tb = Color.Black; }
            using (var p = Tema.Arredondado(new RectangleF(rBotao.X + 0.5f, rBotao.Y + 0.5f, rBotao.Width - 1, rBotao.Height - 1), Tema.P(6)))
            {
                using (var b = new SolidBrush(fb)) g.FillPath(b, p);
                using (var pen = new Pen(bb)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, TextoBotao, Tema.Botao, rBotao, tb, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // botão grande da tela inicial: ícone, título e uma linha explicando
    public class Bloco : Desenhado
    {
        public string Icone, Descricao;
        public bool Principal;
        public Bloco(string titulo, string descricao, string icone, bool principal)
        {
            Text = titulo; Descricao = descricao; Icone = icone; Principal = principal; Cursor = Cursors.Hand;
            Size = new Size(Tema.P(210), Tema.P(96));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fundo = Principal ? (Enabled ? (hover ? Tema.DestaqueHover : Tema.Destaque) : Tema.Trilho) : (hover && Enabled ? Tema.PainelHover : Tema.Painel);
            Color borda = Principal ? fundo : (hover && Enabled ? Tema.Destaque : Tema.Linha);
            Color tit = Principal && Enabled ? Color.Black : Enabled ? Tema.Texto : Tema.Suave;
            Color sub = Principal && Enabled ? Color.FromArgb(70, 35, 5) : Tema.Suave;
            using (var p = Tema.Arredondado(r, Tema.P(10)))
            {
                using (var b = new SolidBrush(fundo)) g.FillPath(b, p);
                using (var pen = new Pen(borda)) g.DrawPath(pen, p);
            }
            int pad = Tema.P(16), x = pad;
            if (Tema.TemIcones && !string.IsNullOrEmpty(Icone))
            {
                TextRenderer.DrawText(g, Icone, Tema.IconeG, new Rectangle(pad, pad, Tema.P(34), Tema.P(34)), Principal && Enabled ? Color.Black : Tema.Destaque, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                x += Tema.P(44);
            }
            Tema.Texto1(g, Text, Tema.CorpoB, new Rectangle(x, pad, Width - x - pad, Tema.P(24)), tit);
            TextRenderer.DrawText(g, Descricao ?? "", Tema.Pequena, new Rectangle(x, pad + Tema.P(26), Width - x - pad, Height - pad * 2 - Tema.P(26)), sub, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // painel com cantos arredondados (fundo dos grupos de informação)
    public class Cartao : Panel
    {
        public string Titulo;
        public Cartao(string titulo)
        {
            Titulo = titulo;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Tema.Painel;
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Parent != null ? Parent.BackColor : Tema.Fundo)) g.FillRectangle(b, ClientRectangle);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = Tema.Arredondado(r, Tema.P(8)))
            {
                using (var b = new SolidBrush(Tema.Painel)) g.FillPath(b, p);
                using (var pen = new Pen(Tema.Linha)) g.DrawPath(pen, p);
            }
            if (!string.IsNullOrEmpty(Titulo))
                TextRenderer.DrawText(g, Titulo.ToUpperInvariant(), Tema.PequenaB, new Rectangle(Tema.P(16), Tema.P(12), Width - Tema.P(32), Tema.P(18)), Tema.Suave, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // linhas "chave  valor" (ficha do PC)
    public class Ficha : Desenhado
    {
        public string[][] Linhas = new string[0][];
        public int LarguraChave = 76;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e); int y = 0, h = Tema.P(22);
            foreach (var l in Linhas)
            {
                Tema.Texto1(g, l[0], Tema.Pequena, new Rectangle(0, y, Tema.P(LarguraChave), h), Tema.Suave, TextFormatFlags.VerticalCenter);
                Tema.Texto1(g, l[1], Tema.Corpo, new Rectangle(Tema.P(LarguraChave), y, Width - Tema.P(LarguraChave), h), l.Length > 2 ? Tema.Destaque : Tema.Texto, TextFormatFlags.VerticalCenter);
                y += h;
            }
        }
    }

    // barra de progresso fina; sem valor (-1) anda sozinha enquanto algo roda
    public class BarraProgresso : Desenhado
    {
        int valor = -2; float fase; readonly Timer tm = new Timer { Interval = 30 };
        public BarraProgresso() { Height = Tema.P(4); tm.Tick += (s, e) => { fase += 0.012f; if (fase > 1.3f) fase = -0.3f; Invalidate(); }; }
        // -2 = escondida, -1 = indeterminada, 0..100 = porcentagem
        public int Valor { get { return valor; } set { valor = value; tm.Enabled = value == -1; Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (valor == -2) return;
            var g = Preparar(e);
            using (var b = new SolidBrush(Tema.Trilho)) g.FillRectangle(b, ClientRectangle);
            using (var b = new SolidBrush(Tema.Destaque))
            {
                if (valor == -1) { float w = Width * 0.3f; g.FillRectangle(b, fase * Width - w / 2, 0, w, Height); }
                else g.FillRectangle(b, 0, 0, Width * Math.Max(0, Math.Min(100, valor)) / 100f, Height);
            }
        }
        protected override void Dispose(bool d) { if (d) tm.Dispose(); base.Dispose(d); }
    }
}
