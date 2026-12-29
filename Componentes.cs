// Componentes visuais da interface: tudo desenhado à mão no tema escuro com laranja.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace REIOtimizador
{
    // cores, fontes e escala (DPI) num lugar só
    public static class Tema
    {
        public static readonly Color Fundo = Color.FromArgb(10, 10, 12), Lateral = Color.FromArgb(14, 14, 17), Painel = Color.FromArgb(21, 21, 25),
            PainelHover = Color.FromArgb(28, 28, 33), Texto = Color.FromArgb(235, 235, 240), Suave = Color.FromArgb(150, 150, 165),
            Destaque = Color.FromArgb(255, 122, 26), DestaqueHover = Color.FromArgb(255, 146, 64), Verde = Color.FromArgb(70, 200, 120),
            Vermelho = Color.FromArgb(235, 85, 85), Linha = Color.FromArgb(41, 41, 48), Accent2 = Color.FromArgb(120, 70, 20),
            Trilho = Color.FromArgb(37, 37, 44), Amarelo = Color.FromArgb(255, 214, 0);

        public static float E = 1f; // fator de escala do monitor (1 = 96 DPI)
        public static int P(int v) { return (int)Math.Round(v * E); }

        public static Font TituloCartaoMenor, TituloCartaoMinimo, Titulo, Subtitulo, Corpo, CorpoB, Pequena, PequenaB, Botao, Grande, Valor, Mono, Icone, IconeG, IconeP, Heroi, Numero;
        public static bool TemIcones;

        public static void Iniciar(float dpi, float fonte = 1f) // fonte != 1 só na conferência visual (simula outra escala de tela)
        {
            E = dpi / 96f;
            Titulo = new Font("Segoe UI Semibold", 17f * fonte);
            Subtitulo = new Font("Segoe UI", 9.5f * fonte);
            Corpo = new Font("Segoe UI", 9.5f * fonte);
            CorpoB = new Font("Segoe UI Semibold", 10.5f * fonte);
            TituloCartaoMenor = new Font("Segoe UI Semibold", 9.25f * fonte);
            TituloCartaoMinimo = new Font("Segoe UI Semibold", 8.25f * fonte);
            Pequena = new Font("Segoe UI", 8.75f * fonte);
            PequenaB = new Font("Segoe UI Semibold", 8f * fonte);
            Botao = new Font("Segoe UI Semibold", 9.5f * fonte);
            Grande = new Font("Segoe UI Semibold", 26f * fonte);
            Valor = new Font("Segoe UI Semibold", 15f * fonte);
            Mono = new Font("Consolas", 8.75f * fonte);
            Heroi = new Font("Segoe UI Semibold", 19f * fonte);
            Numero = new Font("Segoe UI Semibold", 21f * fonte);
            // ícones do próprio Windows 10/11 (Segoe MDL2 Assets); sem a fonte, a interface segue sem ícones
            using (var fs = new InstalledFontCollection())
                foreach (var f in fs.Families) if (f.Name == "Segoe MDL2 Assets") TemIcones = true;
            Icone = new Font(TemIcones ? "Segoe MDL2 Assets" : "Segoe UI", 12f * fonte);
            IconeG = new Font(TemIcones ? "Segoe MDL2 Assets" : "Segoe UI", 20f * fonte);
            IconeP = new Font(TemIcones ? "Segoe MDL2 Assets" : "Segoe UI", 8.5f * fonte);
        }

        public static GraphicsPath Arredondado(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            if (d > r.Width) d = r.Width; if (d > r.Height) d = r.Height; if (d < 1) d = 1;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        // caixa padrão do app: fundo, borda fina e um fio de luz na borda de cima
        public static void Caixa(Graphics g, RectangleF r, Color fundo, Color borda, float raio)
        {
            using (var p = Arredondado(r, raio))
            {
                using (var b = new SolidBrush(fundo)) g.FillPath(b, p);
                using (var pen = new Pen(borda)) g.DrawPath(pen, p);
            }
            if (r.Width > raio * 2 + 2) using (var pen = new Pen(Color.FromArgb(18, 255, 255, 255))) g.DrawLine(pen, r.X + raio, r.Y + 1, r.Right - raio, r.Y + 1);
        }

        // mancha de luz laranja que some para os lados
        public static void Brilho(Graphics g, RectangleF area, float cx, float cy, float raio, int forca)
        {
            if (raio < 2) return;
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(area.X + cx - raio, area.Y + cy - raio * 0.6f, raio * 2, raio * 1.2f);
                using (var b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(forca, Destaque), SurroundColors = new[] { Color.FromArgb(0, Destaque) } }) g.FillPath(b, p);
            }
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
                    if (c is ListView) { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); IntPtr hd = SendMessage(c.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); if (hd != IntPtr.Zero) SetWindowTheme(hd, "DarkMode_ItemsView", null); }
                    else SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                }
                catch { }
            };
        }

        public static Color Misturar(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // interruptor liga/desliga no estilo do Windows 11: pos 0 = desligado, 1 = ligado (valores no meio = animando)
        public static void Interruptor(Graphics g, Rectangle r, float pos, float hv, bool habilitado)
        {
            float p = pos * pos * (3 - 2 * pos);
            var rr = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            Color trilho = habilitado ? Misturar(Misturar(Trilho, Linha, hv * 0.7f), Misturar(Destaque, DestaqueHover, hv), p) : Misturar(Trilho, Accent2, p * 0.6f);
            Color borda = habilitado ? Misturar(Misturar(Linha, Suave, 0.35f + hv * 0.4f), Misturar(Destaque, DestaqueHover, hv), p) : Linha;
            using (var path = Arredondado(rr, rr.Height / 2f))
            {
                using (var b = new SolidBrush(trilho)) g.FillPath(b, path);
                using (var pen = new Pen(borda)) g.DrawPath(pen, path);
            }
            float folga = Math.Max(3f, r.Height * 0.18f), d = r.Height - 2 * folga + hv * 1.5f;
            float x = r.X + folga + p * (r.Width - 2 * folga - d), y = r.Y + (r.Height - d) / 2f;
            Color bola = !habilitado ? Suave : Misturar(Misturar(Suave, Texto, hv), Color.FromArgb(24, 16, 8), p);
            using (var b = new SolidBrush(bola)) g.FillEllipse(b, x, y, d, d);
        }
    }

    // base de todo controle desenhado à mão: sem piscar, fundo igual ao do pai e transições suaves
    public class Desenhado : Control
    {
        protected bool hover, apertado;
        protected float hv; // brilho do hover, animado de 0 a 1
        static readonly List<Desenhado> animando = new List<Desenhado>();
        static Timer relogio;

        public Desenhado()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Animar(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; apertado = false; Animar(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { apertado = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { apertado = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Animar(); Invalidate(); base.OnEnabledChanged(e); }
        protected Graphics Preparar(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            return g;
        }

        // um relógio só (60 quadros/s) para todos os controles que estão mudando de cor ou posição
        protected void Animar()
        {
            if (!animando.Contains(this)) animando.Add(this);
            if (relogio == null) { relogio = new Timer { Interval = 15 }; relogio.Tick += Passo; }
            relogio.Enabled = true;
        }
        static void Passo(object s, EventArgs e)
        {
            for (int i = animando.Count - 1; i >= 0; i--)
            {
                var d = animando[i];
                bool segue = !d.IsDisposed && d.Animacao();
                if (!d.IsDisposed) d.Invalidate();
                if (!segue) animando.RemoveAt(i);
            }
            if (animando.Count == 0) relogio.Enabled = false;
        }
        // um passo da animação; devolve true enquanto ainda não chegou
        protected virtual bool Animacao() { return Rumo(ref hv, hover && Enabled ? 1f : 0f, 0.14f); }
        protected static bool Rumo(ref float v, float alvo, float passo)
        {
            if (Math.Abs(alvo - v) <= passo) { v = alvo; return false; }
            v += alvo > v ? passo : -passo; return true;
        }
        protected static float Suave(float t) { return t * t * (3 - 2 * t); }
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
                case EstiloBotao.Primario: fundo = apertado ? Tema.Destaque : Tema.Misturar(Tema.Destaque, Tema.DestaqueHover, hv); borda = fundo; txt = Color.Black; break;
                case EstiloBotao.Perigo: fundo = Tema.Misturar(Tema.Painel, Color.FromArgb(60, 30, 32), hv); borda = Tema.Vermelho; txt = Tema.Vermelho; break;
                case EstiloBotao.Fantasma: fundo = Color.FromArgb((int)(255 * hv), Tema.PainelHover); borda = fundo; txt = Tema.Texto; break;
                default:
                    fundo = apertado ? Tema.Linha : Tema.Misturar(Tema.Trilho, Tema.Misturar(Tema.Trilho, Tema.Linha, 0.8f), hv);
                    borda = Tema.Misturar(Tema.Linha, Tema.Destaque, hv); txt = Tema.Texto; break;
            }
            if (!Enabled) { fundo = Tema.Trilho; borda = Tema.Linha; txt = Tema.Suave; }
            using (var p = Tema.Arredondado(r, Tema.P(6)))
            {
                if (fundo.A > 0) using (var b = new SolidBrush(fundo)) g.FillPath(b, p);
                if (borda.A > 0) using (var pen = new Pen(borda)) g.DrawPath(pen, p);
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
            if (sel || hv > 0)
            {
                Color f = sel ? Tema.PainelHover : Color.FromArgb((int)(255 * hv), Tema.Misturar(Tema.Lateral, Tema.Painel, 0.6f));
                using (var p = Tema.Arredondado(r, Tema.P(6))) using (var b = new SolidBrush(f)) g.FillPath(b, p);
            }
            if (sel) using (var b = new SolidBrush(Tema.Destaque)) using (var p = Tema.Arredondado(new RectangleF(Tema.P(10), Height / 2f - Tema.P(9), Tema.P(3), Tema.P(18)), 1.5f)) g.FillPath(b, p);
            int x = Tema.P(24);
            Color corIcone = sel ? Tema.Destaque : Tema.Misturar(Tema.Suave, Tema.Texto, hv * 0.6f);
            if (Tema.TemIcones && !string.IsNullOrEmpty(Icone))
            {
                TextRenderer.DrawText(g, Icone, Tema.Icone, new Rectangle(x, 0, Tema.P(24), Height), corIcone, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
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
            Color corTxt = sel ? Tema.Texto : Tema.Misturar(Tema.Misturar(Tema.Suave, Tema.Texto, 0.5f), Tema.Texto, hv);
            TextRenderer.DrawText(g, Text, sel ? Tema.Botao : Tema.Corpo, new Rectangle(x, 0, Width - x - wc - Tema.P(22), Height), corTxt, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // cartão de uma otimização: ícone, título, quando vale, o que faz, situação e o interruptor que aplica na hora
    public class CartaoOtim : Desenhado
    {
        public Item It;
        public string Icone; // glifo da categoria
        public string Info;  // linha extra (ex.: "Liberou 320 MB", jogo escolhido)
        public string Falha; // por que a última tentativa não deu certo
        public string Pior;  // testada neste PC e não ajudou
        public event Action<CartaoOtim> Acionar, Testar;
        public bool Testavel; Rectangle rTeste; // "Testar neste PC", ao lado de "Vale na hora"
        bool ativo, trabalhando, hoverBotao, hoverTeste;
        float pos, hb, giro; // posição do interruptor, hover do controle, girador de "aplicando"
        Rectangle rBotao;

        public CartaoOtim(Item it) { It = it; Size = new Size(Tema.P(290), Tema.P(134)); }

        string TextoDescricao { get { return Indisponivel ? char.ToUpper(It.Motivo[0]) + It.Motivo.Substring(1) + "." : (string.IsNullOrEmpty(Falha) ? "" : "NÃO DEU CERTO: " + Falha.TrimEnd('.') + ".\n") + (string.IsNullOrEmpty(Pior) || ativo ? "" : "NÃO AJUDOU NESTE PC: " + Pior.TrimEnd('.') + ".\n") + (It.Descricao ?? ""); } }

        // altura que cabe a descrição inteira nesta largura (topo 46 + texto + rodapé 32)
        public int AlturaPara(int largura)
        {
            int pad = Tema.P(14);
            var t = TextRenderer.MeasureText(TextoDescricao, Tema.Pequena, new Size(Math.Max(10, largura - 2 * pad), 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            return 2 * pad + Tema.P(46) + t.Height + Tema.P(32);
        }

        public bool Ativo { get { return ativo; } set { if (ativo != value) { ativo = value; Animar(); } } }
        public bool Trabalhando { get { return trabalhando; } set { if (trabalhando != value) { trabalhando = value; Animar(); } } }
        // primeira exibição: interruptor já na posição certa, sem animar
        public void Fixar() { pos = ativo ? 1 : 0; Invalidate(); }

        bool Indisponivel { get { return It.Motivo != null; } }
        // ações únicas (limpeza) e "escolher jogo" usam botão; o resto liga e desliga num interruptor
        bool UsaInterruptor { get { return !It.Acao && !(It.Id == "jogo" && !ativo); } }

        public string TextoBotao
        {
            get
            {
                if (It.Acao) return trabalhando ? "Limpando…" : "Limpar agora";
                if (It.Id == "jogo" && !ativo) return "Escolher jogo…";
                return ativo ? "Desligar" : "Ligar";
            }
        }

        protected override bool Animacao()
        {
            bool a = base.Animacao();
            bool b = Rumo(ref hb, hoverBotao && Enabled && !Indisponivel && !trabalhando ? 1f : 0f, 0.14f);
            bool c = Rumo(ref pos, ativo ? 1f : 0f, 0.09f);
            if (trabalhando) { giro = (giro + 0.025f) % 1f; return true; }
            return a || b || c;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var alvo = rBotao; alvo.Inflate(Tema.P(6), Tema.P(6));
            bool h = alvo.Contains(e.Location);
            bool ht = Testavel && rTeste.Contains(e.Location);
            if (h != hoverBotao || ht != hoverTeste) { hoverBotao = h; hoverTeste = ht; Cursor = (h || ht) && !Indisponivel ? Cursors.Hand : Cursors.Default; Animar(); Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hoverBotao = hoverTeste = false; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            var alvo = rBotao; alvo.Inflate(Tema.P(6), Tema.P(6));
            if (e.Button == MouseButtons.Left && Testavel && rTeste.Contains(e.Location) && !Indisponivel && !trabalhando && Enabled && Testar != null) { Testar(this); return; }
            if (e.Button == MouseButtons.Left && alvo.Contains(e.Location) && !Indisponivel && !trabalhando && Enabled && Acionar != null) Acionar(this);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            int pad = Tema.P(14);
            float pe = Suave(pos);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color bordaBase = Tema.Misturar(Tema.Linha, Tema.Misturar(Tema.Linha, Tema.Verde, 0.45f), It.Acao || Indisponivel ? 0 : pe);
            Color borda = Tema.Misturar(bordaBase, Tema.Misturar(Tema.Linha, Tema.Destaque, 0.6f), hv);
            Tema.Caixa(g, r, Tema.Misturar(Tema.Painel, Tema.PainelHover, hv), borda, Tema.P(12));

            // ícone da categoria num quadrado que esquenta quando a otimização está ligada
            var ri = new RectangleF(pad, pad, Tema.P(36), Tema.P(36));
            Color fi = Indisponivel ? Tema.Trilho : Tema.Misturar(Tema.Trilho, Color.FromArgb(66, 40, 18), It.Acao ? 0.5f : pe);
            using (var p = Tema.Arredondado(ri, Tema.P(8))) using (var b = new SolidBrush(fi)) g.FillPath(b, p);
            if (Tema.TemIcones && !string.IsNullOrEmpty(Icone))
                TextRenderer.DrawText(g, Icone, Tema.Icone, Rectangle.Round(ri), Indisponivel ? Tema.Suave : Tema.Destaque, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // título e quando vale
            int xt = pad + Tema.P(48), wt = Width - xt - pad;
            // título que não cabe usa a fonte menor antes de cortar com "…"
            var fTit = TextRenderer.MeasureText(It.Titulo, Tema.CorpoB, Size.Empty, TextFormatFlags.NoPadding).Width <= wt ? Tema.CorpoB
                : TextRenderer.MeasureText(It.Titulo, Tema.TituloCartaoMenor, Size.Empty, TextFormatFlags.NoPadding).Width <= wt ? Tema.TituloCartaoMenor : Tema.TituloCartaoMinimo;
            Tema.Texto1(g, It.Titulo, fTit, new Rectangle(xt, pad - Tema.P(1), wt, Tema.P(21)), Indisponivel ? Tema.Suave : Tema.Texto, TextFormatFlags.VerticalCenter);
            string sub = Indisponivel ? "Não se aplica a este PC" : It.Acao ? "Ação única, sem desfazer" : It.Reboot ? "Vale depois de reiniciar" : "Vale na hora";
            Color csub = It.Reboot && !Indisponivel && !It.Acao ? Tema.Misturar(Tema.Suave, Tema.Destaque, 0.6f) : Tema.Suave;
            Tema.Texto1(g, sub, Tema.Pequena, new Rectangle(xt, pad + Tema.P(19), wt, Tema.P(17)), csub);
            if (Testavel)
            {
                int xl = xt + TextRenderer.MeasureText(sub, Tema.Pequena, Size.Empty, TextFormatFlags.NoPadding).Width + Tema.P(10), wl = TextRenderer.MeasureText("Testar neste PC", Tema.Pequena, Size.Empty, TextFormatFlags.NoPadding).Width + Tema.P(4);
                rTeste = xl + wl <= Width - pad ? new Rectangle(xl, pad + Tema.P(17), wl, Tema.P(21)) : Rectangle.Empty;
                if (rTeste.Width > 0) Tema.Texto1(g, "Testar neste PC", Tema.Pequena, new Rectangle(xl, pad + Tema.P(19), wl, Tema.P(17)), hoverTeste ? Tema.DestaqueHover : Tema.Destaque);
            }

            // o que faz (a grade dá altura para o texto inteiro; o "…" só aparece se a janela for estreita demais)
            string desc = TextoDescricao;
            TextRenderer.DrawText(g, desc, Tema.Pequena, new Rectangle(pad, pad + Tema.P(46), Width - 2 * pad, Height - 2 * pad - Tema.P(46) - Tema.P(32)), Tema.Misturar(Tema.Suave, Tema.Texto, 0.15f),
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // rodapé: situação à esquerda, interruptor (ou botão) à direita
            int yc = Height - pad - Tema.P(12);
            if (UsaInterruptor) rBotao = new Rectangle(Width - pad - Tema.P(44), yc - Tema.P(11), Tema.P(44), Tema.P(22));
            else
            {
                int wb = Math.Max(Tema.P(104), TextRenderer.MeasureText(TextoBotao, Tema.Botao).Width + Tema.P(24)), hbt = Tema.P(28);
                rBotao = new Rectangle(Width - pad - wb, yc - hbt / 2, wb, hbt);
            }
            string sit; Color corSit;
            if (Indisponivel) { sit = "Indisponível"; corSit = Tema.Suave; }
            else if (trabalhando) { sit = It.Acao ? "Limpando…" : ativo ? "Desfazendo…" : "Aplicando…"; corSit = Tema.Destaque; }
            else if (!string.IsNullOrEmpty(Falha)) { sit = ativo ? "Ficou pela metade" : "Não deu certo"; corSit = Tema.Vermelho; }
            else if (It.Acao) { sit = string.IsNullOrEmpty(Info) ? "Pronto para limpar" : Info; corSit = string.IsNullOrEmpty(Info) ? Tema.Suave : Tema.Verde; }
            else if (ativo) { sit = string.IsNullOrEmpty(Info) ? "Ativo" : "Ativo  •  " + Info; corSit = Tema.Verde; }
            else if (!string.IsNullOrEmpty(Pior)) { sit = "Desligada: não ajudou aqui"; corSit = Tema.Amarelo; }
            else { sit = "Desligado"; corSit = Tema.Suave; }
            int xs = pad;
            if (trabalhando)
            {
                using (var pen = new Pen(Tema.Destaque, Math.Max(2f, Tema.P(2)))) g.DrawArc(pen, pad, yc - Tema.P(6), Tema.P(12), Tema.P(12), giro * 360f, 270f);
                xs += Tema.P(20);
            }
            else
            {
                using (var b = new SolidBrush(corSit)) g.FillEllipse(b, pad, yc - Tema.P(4), Tema.P(8), Tema.P(8));
                xs += Tema.P(15);
            }
            Tema.Texto1(g, sit, Tema.PequenaB, new Rectangle(xs, yc - Tema.P(9), rBotao.X - xs - Tema.P(8), Tema.P(18)), corSit, TextFormatFlags.VerticalCenter);

            bool hab = !Indisponivel && Enabled && !trabalhando;
            if (UsaInterruptor) Tema.Interruptor(g, rBotao, pos, hb, hab);
            else
            {
                Color fb = hab ? Tema.Misturar(Tema.Destaque, Tema.DestaqueHover, hb) : Tema.Trilho, bb = hab ? fb : Tema.Linha, tb = hab ? Color.Black : Tema.Suave;
                using (var p = Tema.Arredondado(new RectangleF(rBotao.X + 0.5f, rBotao.Y + 0.5f, rBotao.Width - 1, rBotao.Height - 1), Tema.P(6)))
                {
                    using (var b = new SolidBrush(fb)) g.FillPath(b, p);
                    using (var pen = new Pen(bb)) g.DrawPath(pen, p);
                }
                TextRenderer.DrawText(g, TextoBotao, Tema.Botao, rBotao, tb, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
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
        // altura que cabe o título e a descrição inteira nesta largura
        public int AlturaPara(int largura)
        {
            int pad = Tema.P(16), x = pad + (Tema.TemIcones && !string.IsNullOrEmpty(Icone) ? Tema.P(44) : 0);
            var t = TextRenderer.MeasureText(Descricao ?? "", Tema.Pequena, new Size(Math.Max(10, largura - x - pad), 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            return pad * 2 + Tema.P(26) + t.Height + Tema.P(2);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fundo = Tema.Misturar(Principal && Enabled ? Tema.Misturar(Tema.Painel, Tema.Destaque, 0.10f) : Tema.Painel, Tema.PainelHover, hv * 0.8f);
            Color borda = Principal && Enabled ? Tema.Misturar(Tema.Accent2, Tema.Destaque, 0.35f + hv * 0.65f) : Tema.Misturar(Tema.Linha, Tema.Destaque, hv);
            Color tit = Enabled ? Tema.Texto : Tema.Suave, sub = Principal && Enabled ? Tema.Misturar(Tema.Suave, Tema.Texto, 0.35f) : Tema.Suave;
            Tema.Caixa(g, r, fundo, borda, Tema.P(12));
            int pad = Tema.P(16), x = pad;
            if (Tema.TemIcones && !string.IsNullOrEmpty(Icone))
            {
                TextRenderer.DrawText(g, Icone, Tema.IconeG, new Rectangle(pad, pad, Tema.P(34), Tema.P(34)), Enabled ? Tema.Destaque : Tema.Suave, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                x += Tema.P(44);
            }
            // seta que aparece no hover logo depois do título (só se couber; nunca em cima da descrição)
            int wTit = TextRenderer.MeasureText(Text, Tema.CorpoB, Size.Empty, TextFormatFlags.NoPadding).Width;
            int xSeta = x + wTit + Tema.P(6);
            if (Tema.TemIcones && hv > 0 && Enabled && xSeta + Tema.P(18) <= Width - pad)
            {
                Color seta = Tema.Misturar(fundo, Tema.Destaque, hv); // o texto do GDI não tem transparência: a cor é misturada com o fundo
                TextRenderer.DrawText(g, "", Tema.Icone, new Rectangle(xSeta + (int)(Tema.P(4) * hv), pad, Tema.P(18), Tema.P(24)), seta, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            }
            Tema.Texto1(g, Text, Tema.CorpoB, new Rectangle(x, pad, Width - x - pad, Tema.P(24)), tit, TextFormatFlags.VerticalCenter);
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
            Tema.Caixa(g, r, Tema.Painel, Tema.Linha, Tema.P(12));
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

    // medidor circular (270°) do nível de otimização, com o número no meio; o arco anda até o valor
    public class Medidor : Desenhado
    {
        float alvo, atual;
        public string Rotulo = "otimizado";
        public float Valor { get { return alvo; } set { alvo = Math.Max(0, Math.Min(1, value)); Animar(); } }
        protected override bool Animacao()
        {
            bool a = base.Animacao();
            bool b = Rumo(ref atual, alvo, Math.Max(0.004f, Math.Abs(alvo - atual) * 0.12f));
            return a || b;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            float lado = Math.Min(Width, Height), esp = Tema.P(12);
            var r = new RectangleF((Width - lado) / 2f + esp / 2 + 1, (Height - lado) / 2f + esp / 2 + 1, lado - esp - 2, lado - esp - 2);
            using (var pen = new Pen(Tema.Trilho, esp) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, r, 135, 270);
            if (atual > 0.002f)
            {
                Color fim = atual >= 0.999f ? Tema.Verde : Tema.DestaqueHover;
                using (var br = new LinearGradientBrush(new RectangleF(r.X - esp, r.Y - esp, r.Width + 2 * esp, r.Height + 2 * esp), Tema.Destaque, fim, 0f))
                using (var pen = new Pen(br, esp) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, r, 135, 270 * atual);
            }
            string num = ((int)Math.Round(atual * 100)) + "%";
            var tam = TextRenderer.MeasureText(num, Tema.Grande);
            int yc = Height / 2 - Tema.P(6);
            TextRenderer.DrawText(g, num, Tema.Grande, new Rectangle(0, yc - tam.Height / 2, Width, tam.Height), Tema.Texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Rotulo, Tema.Pequena, new Rectangle(0, yc + tam.Height / 2, Width, Tema.P(18)), Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // bloco do monitor ao vivo: nome, valor atual e o gráfico dos últimos 60 segundos
    public class Grafico : Desenhado
    {
        public string Titulo, Icone, Valor = "–", Detalhe = "";
        public bool SemDados;
        readonly float[] hist = new float[60];
        int n;
        public Grafico(string titulo, string icone) { Titulo = titulo; Icone = icone; }
        public void Adicionar(float v)
        {
            Array.Copy(hist, 1, hist, 0, hist.Length - 1);
            hist[hist.Length - 1] = Math.Max(0, Math.Min(100, v));
            if (n < hist.Length) n++;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            int pad = Tema.P(14);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Tema.Caixa(g, r, Tema.Painel, Tema.Linha, Tema.P(12));
            int x = pad;
            if (Tema.TemIcones && !string.IsNullOrEmpty(Icone))
            {
                TextRenderer.DrawText(g, Icone, Tema.Icone, new Rectangle(x, pad - Tema.P(1), Tema.P(20), Tema.P(20)), Tema.Destaque, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                x += Tema.P(26);
            }
            Tema.Texto1(g, Titulo, Tema.PequenaB, new Rectangle(x, pad + Tema.P(1), Width - x - pad - Tema.P(80), Tema.P(18)), Tema.Suave);
            TextRenderer.DrawText(g, SemDados ? "–" : Valor, Tema.Valor, new Rectangle(Width - pad - Tema.P(120), pad - Tema.P(6), Tema.P(120), Tema.P(32)), Tema.Texto, TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Tema.Texto1(g, Detalhe, Tema.Pequena, new Rectangle(pad, pad + Tema.P(24), Width - 2 * pad, Tema.P(17)), Tema.Suave);

            // área do gráfico
            var ra = new RectangleF(pad, pad + Tema.P(46), Width - 2 * pad, Height - pad * 2 - Tema.P(46));
            if (ra.Height < 6) return;
            using (var pen = new Pen(Tema.Linha) { DashStyle = DashStyle.Dot })
                g.DrawLine(pen, ra.Left, ra.Top + ra.Height / 2, ra.Right, ra.Top + ra.Height / 2);
            if (SemDados || n < 2)
            {
                if (SemDados) TextRenderer.DrawText(g, "o Windows não informa este dado", Tema.Pequena, Rectangle.Round(ra), Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            var pts = new List<PointF>();
            float passo = ra.Width / (hist.Length - 1);
            for (int i = hist.Length - n; i < hist.Length; i++) pts.Add(new PointF(ra.Left + i * passo, ra.Bottom - ra.Height * hist[i] / 100f));
            var area = new List<PointF>(pts) { new PointF(pts[pts.Count - 1].X, ra.Bottom), new PointF(pts[0].X, ra.Bottom) };
            using (var br = new LinearGradientBrush(new RectangleF(ra.X, ra.Y - 1, ra.Width, ra.Height + 2), Color.FromArgb(120, Tema.Destaque), Color.FromArgb(0, Tema.Destaque), 90f))
                g.FillPolygon(br, area.ToArray());
            using (var pen = new Pen(Tema.Destaque, Math.Max(1.5f, Tema.E * 1.6f)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
            var ult = pts[pts.Count - 1];
            using (var b = new SolidBrush(Tema.DestaqueHover)) g.FillEllipse(b, ult.X - Tema.P(3), ult.Y - Tema.P(3), Tema.P(6), Tema.P(6));
        }
    }

    // aviso que desliza no canto de baixo ao terminar uma ação e some sozinho (parado com o mouse em cima)
    public class Notificacao : Desenhado
    {
        public string Titulo = "", Texto = "", Icone = "";
        public Color Cor = Tema.Verde;
        public int PosFinalX; // onde ele para quando está todo à mostra
        float entrada; bool saindo; DateTime ate;
        public Notificacao() { Size = new Size(Tema.P(360), Tema.P(76)); Visible = false; Cursor = Cursors.Hand; }
        public void Mostrar(string titulo, string texto, Color cor, string icone)
        {
            Titulo = titulo; Texto = texto; Cor = cor; Icone = icone;
            // a caixa cresce com o texto, e o que deu errado fica tempo bastante para ler
            int alt = Math.Max(Tema.P(76), Math.Min(Tema.P(260), Tema.P(48) + TextRenderer.MeasureText(texto, Tema.Pequena, new Size(Width - Tema.P(66), 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height));
            Top -= alt - Height; Height = alt;
            saindo = false; ate = DateTime.Now.AddSeconds(Math.Max(cor == Tema.Vermelho ? 12 : 5, texto.Length / 14)); // tempo de ler até o fim
            if (!Visible) entrada = 0;
            Visible = true; BringToFront(); Posicionar(); Animar();
        }
        void Posicionar() { float t = Suave(entrada); Left = PosFinalX + (int)((1 - t) * (Width + Tema.P(40))); }
        protected override void OnClick(EventArgs e) { saindo = true; Animar(); base.OnClick(e); }
        protected override bool Animacao()
        {
            base.Animacao();
            if (!Visible) return false;
            if (!saindo && !hover && DateTime.Now >= ate) saindo = true;
            if (hover) ate = DateTime.Now.AddSeconds(2);
            Rumo(ref entrada, saindo ? 0f : 1f, 0.07f);
            Posicionar();
            if (saindo && entrada <= 0) { Visible = false; return false; }
            return true; // continua contando o tempo
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = Tema.Arredondado(r, Tema.P(10)))
            {
                using (var b = new SolidBrush(Tema.Misturar(Tema.PainelHover, Tema.Linha, 0.4f))) g.FillPath(b, p);
                using (var pen = new Pen(Tema.Misturar(Tema.Linha, Cor, 0.5f))) g.DrawPath(pen, p);
            }
            using (var b = new SolidBrush(Cor)) using (var p = Tema.Arredondado(new RectangleF(Tema.P(8), Tema.P(12), Tema.P(3), Height - Tema.P(24)), 1.5f)) g.FillPath(b, p);
            int x = Tema.P(22);
            if (Tema.TemIcones && !string.IsNullOrEmpty(Icone))
            {
                TextRenderer.DrawText(g, Icone, Tema.Icone, new Rectangle(x, Tema.P(14), Tema.P(22), Tema.P(22)), Cor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                x += Tema.P(30);
            }
            Tema.Texto1(g, Titulo, Tema.CorpoB, new Rectangle(x, Tema.P(13), Width - x - Tema.P(14), Tema.P(22)), Tema.Texto);
            TextRenderer.DrawText(g, Texto, Tema.Pequena, new Rectangle(x, Tema.P(36), Width - x - Tema.P(14), Height - Tema.P(42)), Tema.Suave, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // linha da página Inicialização: ícone do programa, nome, quem fez / de onde abre e o interruptor
    public class LinhaApp : Desenhado
    {
        public AppInicio App;
        public event Action<LinhaApp> Alternar;
        float pos, hb; bool hoverBotao, ocupada; Rectangle rBotao;
        public LinhaApp(AppInicio a) { App = a; pos = a.Ligado ? 1 : 0; Height = Tema.P(60); }
        public bool Ocupada { get { return ocupada; } set { ocupada = value; Animar(); } }
        public void Atualizar() { Animar(); }
        protected override bool Animacao()
        {
            bool a = base.Animacao();
            bool b = Rumo(ref hb, hoverBotao && Enabled && !ocupada ? 1f : 0f, 0.14f);
            bool c = Rumo(ref pos, App.Ligado ? 1f : 0f, 0.09f);
            return a || b || c;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var alvo = rBotao; alvo.Inflate(Tema.P(8), Tema.P(8));
            bool h = alvo.Contains(e.Location);
            if (h != hoverBotao) { hoverBotao = h; Cursor = h ? Cursors.Hand : Cursors.Default; Animar(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hoverBotao = false; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            var alvo = rBotao; alvo.Inflate(Tema.P(8), Tema.P(8));
            if (e.Button == MouseButtons.Left && alvo.Contains(e.Location) && Enabled && !ocupada && (App.Situacao == null || App.Botao != null) && Alternar != null) Alternar(this);
            base.OnMouseClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            int pad = Tema.P(14);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = Tema.Arredondado(r, Tema.P(8)))
            {
                using (var b = new SolidBrush(Tema.Misturar(Tema.Painel, Tema.PainelHover, hv))) g.FillPath(b, p);
                using (var pen = new Pen(Tema.Misturar(Tema.Linha, Tema.Misturar(Tema.Linha, Tema.Destaque, 0.5f), hv))) g.DrawPath(pen, p);
            }
            int ti = Tema.P(32), yi = (Height - ti) / 2;
            if (App.Icone != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(App.Icone, new Rectangle(pad, yi, ti, ti)); }
            else
            {
                using (var p = Tema.Arredondado(new RectangleF(pad, yi, ti, ti), Tema.P(6))) using (var b = new SolidBrush(Tema.Trilho)) g.FillPath(b, p);
                if (Tema.TemIcones) TextRenderer.DrawText(g, "\uE7C3", Tema.Icone, new Rectangle(pad, yi, ti, ti), Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            bool modoBotao = App.Situacao != null; // página Apps do Windows
            if (!modoBotao) rBotao = new Rectangle(Width - pad - Tema.P(44), Height / 2 - Tema.P(11), Tema.P(44), Tema.P(22));
            else
            {
                int wb = App.Botao == null ? 0 : Math.Max(Tema.P(96), TextRenderer.MeasureText(App.Botao, Tema.Botao).Width + Tema.P(24));
                rBotao = new Rectangle(Width - pad - wb, Height / 2 - Tema.P(14), wb, Tema.P(28));
            }
            int x = pad + ti + Tema.P(14), wTxt = rBotao.X - x - Tema.P(150);
            Tema.Texto1(g, App.Nome, Tema.CorpoB, new Rectangle(x, Height / 2 - Tema.P(20), wTxt, Tema.P(21)), modoBotao ? (App.Feito ? Tema.Suave : Tema.Texto) : App.Ligado ? Tema.Texto : Tema.Suave);
            if (modoBotao)
            {
                Tema.Texto1(g, App.Origem, Tema.Pequena, new Rectangle(x, Height / 2 + Tema.P(2), wTxt, Tema.P(18)), Tema.Suave);
                string st = ocupada ? (App.Feito ? "Reinstalando…" : "Removendo…") : App.Situacao;
                Color cst = ocupada ? Tema.Destaque : App.Feito ? Tema.Verde : App.Sugerido ? Tema.Texto : Tema.Suave;
                Tema.Texto1(g, st, Tema.PequenaB, new Rectangle(rBotao.X - Tema.P(170), Height / 2 - Tema.P(9), Tema.P(160), Tema.P(18)), cst, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                if (App.Botao != null)
                {
                    bool hab = Enabled && !ocupada;
                    Color alvoCor = App.Feito ? Tema.Destaque : Tema.Vermelho, fb = hab ? Tema.Misturar(Tema.Trilho, alvoCor, hb * 0.85f) : Tema.Painel, bb = hab ? Tema.Misturar(Tema.Linha, alvoCor, 0.35f + hb * 0.65f) : Tema.Linha;
                    using (var p = Tema.Arredondado(new RectangleF(rBotao.X + 0.5f, rBotao.Y + 0.5f, rBotao.Width - 1, rBotao.Height - 1), Tema.P(6)))
                    {
                        using (var b = new SolidBrush(fb)) g.FillPath(b, p);
                        using (var pen = new Pen(bb)) g.DrawPath(pen, p);
                    }
                    TextRenderer.DrawText(g, App.Botao, Tema.Botao, rBotao, hab ? Tema.Texto : Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
                return;
            }
            string det = (App.Empresa ?? "editor desconhecido") + "   •   " + (Inicializacao.Peso(App) ?? App.Origem);
            Tema.Texto1(g, det, Tema.Pequena, new Rectangle(x, Height / 2 + Tema.P(2), wTxt, Tema.P(18)), Tema.Suave);
            string sit = ocupada ? "Mudando…" : App.Ligado ? "Abre com o Windows" : "Desligado";
            Color cs = ocupada ? Tema.Destaque : App.Ligado ? Tema.Verde : Tema.Suave;
            Tema.Texto1(g, sit, Tema.PequenaB, new Rectangle(rBotao.X - Tema.P(130), Height / 2 - Tema.P(9), Tema.P(120), Tema.P(18)), cs, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            Tema.Interruptor(g, rBotao, pos, hb, Enabled && !ocupada);
        }
    }

    // cartão "Nível de otimização" desenhado por inteiro (nada sobreposto): anel, contador e avisos com bolinha colorida
    public class PainelNivel : Desenhado
    {
        float alvo, atual;
        public string Contador = "–";
        public List<KeyValuePair<string, Color>> Avisos = new List<KeyValuePair<string, Color>>();
        public float Valor { get { return alvo; } set { alvo = Math.Max(0, Math.Min(1, value)); Animar(); } }
        protected override bool Animacao()
        {
            bool a = base.Animacao();
            bool b = Rumo(ref atual, alvo, Math.Max(0.004f, Math.Abs(alvo - atual) * 0.12f));
            return a || b;
        }
        int Lado { get { return Tema.P(132); } }
        const TextFormatFlags QUEBRA = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public int AlturaPara(int largura)
        {
            int h = Lado + Tema.P(4) + Tema.P(24) + Tema.P(8);
            foreach (var av in Avisos) h += TextRenderer.MeasureText(av.Key, Tema.Pequena, new Size(Math.Max(10, largura - Tema.P(18)), 2000), QUEBRA).Height + Tema.P(7);
            return h;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            float lado = Lado, esp = Tema.P(11);
            var r = new RectangleF((Width - lado) / 2f + esp / 2, esp / 2, lado - esp, lado - esp);
            using (var pen = new Pen(Tema.Trilho, esp) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, r, 135, 270);
            if (atual > 0.002f)
            {
                Color fim = atual >= 0.999f ? Tema.Verde : Tema.DestaqueHover;
                using (var br = new LinearGradientBrush(new RectangleF(r.X - esp, r.Y - esp, r.Width + 2 * esp, r.Height + 2 * esp), Tema.Destaque, fim, 0f))
                using (var pen = new Pen(br, esp) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, r, 135, 270 * atual);
            }
            string num = ((int)Math.Round(atual * 100)) + "%";
            var tam = TextRenderer.MeasureText(num, Tema.Grande, Size.Empty, TextFormatFlags.NoPadding);
            int cy = (int)(r.Y + r.Height / 2) - Tema.P(6);
            TextRenderer.DrawText(g, num, Tema.Grande, new Rectangle(0, cy - tam.Height / 2, Width, tam.Height), Tema.Texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "otimizado", Tema.Pequena, new Rectangle(0, cy + tam.Height / 2 + Tema.P(2), Width, Tema.P(18)), Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int y = (int)lado + Tema.P(4);
            Tema.Texto1(g, Contador, Tema.CorpoB, new Rectangle(0, y, Width, Tema.P(24)), Tema.Texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            y += Tema.P(24) + Tema.P(8);
            foreach (var av in Avisos)
            {
                int d = Tema.P(7);
                using (var b = new SolidBrush(av.Value)) g.FillEllipse(b, Tema.P(2), y + Tema.P(5), d, d);
                var rt = new Rectangle(Tema.P(18), y, Width - Tema.P(18), 2000);
                int h = TextRenderer.MeasureText(av.Key, Tema.Pequena, new Size(rt.Width, 2000), QUEBRA).Height;
                TextRenderer.DrawText(g, av.Key, Tema.Pequena, new Rectangle(rt.X, y, rt.Width, h), Tema.Misturar(Tema.Suave, Tema.Texto, 0.25f), QUEBRA);
                y += h + Tema.P(7);
            }
        }
    }

    // cartão "Seu PC": cada peça numa ficha com ícone, nome da peça, valor e detalhe (2 colunas quando cabe)
    public class FichaPc : Desenhado
    {
        public class Peca { public string Icone, Nome, Valor, Detalhe; public Color? Cor; }
        public List<Peca> Pecas = new List<Peca>();
        public int Colunas { get { return Width >= Tema.P(560) ? 2 : 1; } }
        public int AlturaLinha { get { return Tema.P(64); } }
        public int AlturaPara(int largura)
        {
            int cols = largura >= Tema.P(560) ? 2 : 1;
            return (Pecas.Count + cols - 1) / cols * AlturaLinha;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            int cols = Colunas, gap = Tema.P(20), cw = (Width - gap * (cols - 1)) / cols, rh = AlturaLinha, ti = Tema.P(32);
            for (int i = 0; i < Pecas.Count; i++)
            {
                var p = Pecas[i];
                int x = (i % cols) * (cw + gap), y = (i / cols) * rh;
                if (i / cols > 0) using (var pen = new Pen(Tema.Misturar(Tema.Painel, Tema.Linha, 0.7f))) g.DrawLine(pen, x, y, x + cw, y);
                Color cor = p.Cor ?? Tema.Destaque;
                var ri = new RectangleF(x, y + Tema.P(10), ti, ti);
                using (var pa = Tema.Arredondado(ri, Tema.P(8))) using (var b = new SolidBrush(Tema.Misturar(Tema.Painel, cor, 0.14f))) g.FillPath(b, pa);
                if (Tema.TemIcones && !string.IsNullOrEmpty(p.Icone))
                    TextRenderer.DrawText(g, p.Icone, Tema.Icone, Rectangle.Round(ri), cor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int xt = x + ti + Tema.P(12), wt = x + cw - xt, yt = y + Tema.P(7);
                // nome da peça, valor em destaque e o detalhe numa linha própria (nada disputa espaço)
                Tema.Texto1(g, p.Nome.ToUpperInvariant(), Tema.PequenaB, new Rectangle(xt, yt, wt, Tema.P(16)), Tema.Suave, TextFormatFlags.VerticalCenter);
                Tema.Texto1(g, p.Valor, Tema.CorpoB, new Rectangle(xt, yt + Tema.P(16), wt, Tema.P(22)), p.Cor ?? Tema.Texto, TextFormatFlags.VerticalCenter);
                if (!string.IsNullOrEmpty(p.Detalhe))
                    Tema.Texto1(g, p.Detalhe, Tema.Pequena, new Rectangle(xt, yt + Tema.P(38), wt, Tema.P(17)), Tema.Suave, TextFormatFlags.VerticalCenter);
            }
        }
    }
}
