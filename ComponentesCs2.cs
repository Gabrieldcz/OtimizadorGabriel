// Peças visuais da parte de CS2: números de antes e depois, etapas do teste, cartões de perfil e o botão de jogar.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace REIOtimizador
{
    // o que o teste mediu num jogo, pronto para mostrar
    public class DadosFps
    {
        public string Jogo = "", Data = "", Nota;
        public double FpsA = double.NaN, FpsD = double.NaN, LowA = double.NaN, LowD = double.NaN;
        public string GanhoFps = "", GanhoLow = ""; // o mesmo texto da tabela: "+5.7%", "≈ +0.4% (ruído)"
        public string No { get { return (Jogo == "CS2" ? "no " : "em ") + Jogo; } }
        public bool TemAntes { get { return !double.IsNaN(FpsA); } }
        public bool TemDepois { get { return !double.IsNaN(FpsD); } }

        static string N(double v) { return double.IsNaN(v) ? "–" : Math.Round(v).ToString("F0"); }
        static Color Cor(string g) { return g.StartsWith("+") ? Tema.Verde : g.StartsWith("-") ? Tema.Vermelho : Tema.Suave; }
        // dentro da variação normal não é ganho nem perda
        static string Curto(string g) { return g.StartsWith("≈") ? "igual" : g.Length == 0 ? "–" : g; }

        // três colunas: antes, agora e diferença. f = tamanho (1 na tela, maior na imagem para compartilhar)
        public void Desenhar(Graphics g, RectangleF r, float f, Font grande, Font rotulo, Font titulo)
        {
            string[] tit = { "ANTES", "AGORA", "DIFERENÇA" };
            string[][] val = { new[] { N(FpsA), N(LowA) }, new[] { N(FpsD), N(LowD) }, new[] { TemDepois ? Curto(GanhoFps) : "–", TemDepois ? Curto(GanhoLow) : "–" } };
            Color[][] cor = { new[] { Tema.Texto, Tema.Texto }, new[] { TemDepois ? Tema.Destaque : Tema.Suave, TemDepois ? Tema.Destaque : Tema.Suave }, new[] { Cor(TemDepois ? GanhoFps : ""), Cor(TemDepois ? GanhoLow : "") } };
            float cw = r.Width / 3f, topo = 22 * f, bloco = (r.Height - topo) / 2f;
            const TextFormatFlags MEIO = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            for (int c = 0; c < 3; c++)
            {
                float x = r.X + c * cw;
                if (c > 0) using (var pen = new Pen(Tema.Linha, Math.Max(1f, f))) g.DrawLine(pen, x, r.Y + 6 * f, x, r.Bottom - 6 * f);
                TextRenderer.DrawText(g, tit[c], titulo, Rectangle.Round(new RectangleF(x, r.Y, cw, topo)), Tema.Suave, MEIO | TextFormatFlags.VerticalCenter);
                for (int l = 0; l < 2; l++)
                {
                    float y = r.Y + topo + l * bloco, hr = 18 * f;
                    TextRenderer.DrawText(g, val[c][l], grande, Rectangle.Round(new RectangleF(x, y, cw, bloco - hr)), cor[c][l], MEIO | TextFormatFlags.Bottom);
                    TextRenderer.DrawText(g, l == 0 ? "FPS médio" : "1% low", rotulo, Rectangle.Round(new RectangleF(x, y + bloco - hr, cw, hr)), Tema.Suave, MEIO | TextFormatFlags.VerticalCenter);
                }
            }
        }

        // imagem 1200 x 675 com o resultado, para mandar no Discord ou postar
        public Bitmap Imagem(string pc, Image logo, string versao)
        {
            var b = new Bitmap(1200, 675);
            using (var g = Graphics.FromImage(b))
            using (var ft = new Font("Segoe UI Semibold", 46f, GraphicsUnit.Pixel)) using (var fp = new Font("Segoe UI", 24f, GraphicsUnit.Pixel)) using (var fr = new Font("Segoe UI", 23f, GraphicsUnit.Pixel))
            using (var fc = new Font("Segoe UI Semibold", 22f, GraphicsUnit.Pixel)) using (var fg = new Font("Segoe UI Semibold", 88f, GraphicsUnit.Pixel)) using (var fm = new Font("Segoe UI Semibold", 28f, GraphicsUnit.Pixel))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Tema.Fundo); Tema.Brilho(g, new RectangleF(0, 0, 1200, 675), 1200 * 0.5f, 0, 700, 70);
                if (logo != null) g.DrawImage(logo, new Rectangle(60, 44, 56, 56));
                const TextFormatFlags E1 = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, "Otimizador Gabriel", fm, new Rectangle(132, 44, 600, 56), Tema.Texto, E1 | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "Meu FPS " + No, ft, new Rectangle(60, 122, 1080, 62), Tema.Texto, E1);
                TextRenderer.DrawText(g, pc, fp, new Rectangle(60, 186, 1080, 34), Tema.Suave, E1);
                var r = new RectangleF(60, 244, 1080, 340);
                Tema.Caixa(g, r, Tema.Painel, Tema.Linha, 20);
                Desenhar(g, new RectangleF(r.X + 10, r.Y + 22, r.Width - 20, r.Height - 40), 1.7f, fg, fr, fc);
                TextRenderer.DrawText(g, "Medido no próprio PC em " + Data + (string.IsNullOrEmpty(Nota) ? "" : ". " + Nota) + ". Versão " + versao, fp, new Rectangle(60, 606, 1080, 40), Tema.Suave, E1);
            }
            return b;
        }
    }

    // os números grandes numa caixa; sem teste ainda, uma frase no lugar
    public class PainelFps : Desenhado
    {
        public DadosFps Dados; public string Vazio = "", Titulo = "";
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e); int pad = Tema.P(14);
            Tema.Caixa(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.Painel, Tema.Linha, Tema.P(12));
            Tema.Texto1(g, Titulo, Tema.CorpoB, new Rectangle(pad, Tema.P(10), Width - 2 * pad, Tema.P(22)), Tema.Texto, TextFormatFlags.VerticalCenter);
            if (Dados == null || !Dados.TemAntes)
            {
                TextRenderer.DrawText(g, Vazio, Tema.Corpo, new Rectangle(pad, Tema.P(38), Width - 2 * pad, Height - Tema.P(48)), Tema.Suave, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                return;
            }
            string pe = !Dados.TemDepois ? "Falta o teste DEPOIS para saber o ganho." : string.IsNullOrEmpty(Dados.Nota) ? "Medido neste PC em " + Dados.Data + "." : Dados.Nota + ".";
            Dados.Desenhar(g, new RectangleF(pad, Tema.P(40), Width - 2 * pad, Height - Tema.P(74)), Tema.E, Tema.Numero, Tema.Pequena, Tema.PequenaB);
            Tema.Texto1(g, pe, Tema.Pequena, new Rectangle(pad, Height - Tema.P(27), Width - 2 * pad, Tema.P(18)), Tema.Suave, TextFormatFlags.HorizontalCenter);
        }
    }

    // faixa de destaque do Início: título grande, uma linha de texto e um brilho laranja no fundo
    public class Heroi : Panel
    {
        public string Titulo = "", Linha = "", Selo = ""; public int LarguraTexto = 400;
        public Heroi() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Tema.Painel; }
        const TextFormatFlags QUEBRA = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int Alt(string t, Font f) { return TextRenderer.MeasureText(t, f, new Size(Math.Max(50, LarguraTexto), 2000), QUEBRA).Height; }
        // onde o texto termina: os botões entram logo abaixo
        public int FimTexto { get { return Tema.P(24) + Tema.P(24) + Alt(Titulo, Tema.Heroi) + Tema.P(8) + Alt(Linha, Tema.Corpo); } }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Parent != null ? Parent.BackColor : Tema.Fundo)) g.FillRectangle(b, ClientRectangle);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Tema.Caixa(g, r, Tema.Painel, Tema.Linha, Tema.P(14));
            using (var p = Tema.Arredondado(r, Tema.P(14))) { var antes = g.Clip; g.SetClip(p); Tema.Brilho(g, r, Width * 0.18f, 0, Width * 0.55f, 60); g.Clip = antes; }
            int x = Tema.P(24), y = Tema.P(24);
            Tema.Texto1(g, Selo, Tema.PequenaB, new Rectangle(x, y, LarguraTexto, Tema.P(18)), Tema.Destaque); y += Tema.P(24);
            int h = Alt(Titulo, Tema.Heroi); TextRenderer.DrawText(g, Titulo, Tema.Heroi, new Rectangle(x, y, LarguraTexto, h), Tema.Texto, QUEBRA); y += h + Tema.P(8);
            TextRenderer.DrawText(g, Linha, Tema.Corpo, new Rectangle(x, y, LarguraTexto, Alt(Linha, Tema.Corpo)), Tema.Misturar(Tema.Suave, Tema.Texto, 0.25f), QUEBRA);
        }
    }

    // em que ponto do ciclo a pessoa está: perfil > teste antes > ajustes > reiniciar > resultado
    public class Etapas : Desenhado
    {
        public static readonly string[] Nomes = { "Escolher o perfil", "Medir antes", "Aplicar", "Reiniciar", "Medir depois" };
        int passo; public int Passo { get { return passo; } set { if (passo != value) { passo = value; Invalidate(); } } } // 5 = tudo feito
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e); int n = Nomes.Length, d = Tema.P(24); float cw = Width / (float)n;
            for (int i = 0; i < n; i++)
            {
                float cx = cw * i + cw / 2; bool feito = i < passo, aqui = i == passo;
                if (i > 0) using (var pen = new Pen(i <= passo ? Tema.Destaque : Tema.Linha, Math.Max(1.5f, Tema.E * 1.5f))) g.DrawLine(pen, cx - cw + d / 2f + Tema.P(6), d / 2f + 1, cx - d / 2f - Tema.P(6), d / 2f + 1);
                var r = new RectangleF(cx - d / 2f, 1, d, d);
                using (var b = new SolidBrush(feito || aqui ? Tema.Destaque : Tema.Trilho)) g.FillEllipse(b, r);
                bool ic = feito && Tema.TemIcones;
                TextRenderer.DrawText(g, ic ? "\uE73E" : (i + 1).ToString(), ic ? Tema.IconeP : Tema.PequenaB, Rectangle.Round(r), feito || aqui ? Color.Black : Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                Tema.Texto1(g, Nomes[i], aqui ? Tema.PequenaB : Tema.Pequena, new Rectangle((int)(cw * i), d + Tema.P(7), (int)cw, Tema.P(18)), aqui ? Tema.Texto : Tema.Suave, TextFormatFlags.HorizontalCenter);
            }
        }
    }

    // cartão de perfil: desenho do que muda na imagem, nome, explicação e a marca de escolhido
    public class CartaoPerfil : Desenhado
    {
        public int Tipo; public string Descricao, Selo; bool sel;
        public bool Selecionado { get { return sel; } set { if (sel != value) { sel = value; Invalidate(); } } }
        public CartaoPerfil(int tipo, string nome, string descricao) { Tipo = tipo; Text = nome; Descricao = descricao; Cursor = Cursors.Hand; }
        const TextFormatFlags QUEBRA = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int Desenho { get { return Tema.P(104); } }
        public int AlturaPara(int largura) { return Tema.P(6) + Desenho + Tema.P(12) + Tema.P(24) + TextRenderer.MeasureText(Descricao, Tema.Pequena, new Size(Math.Max(10, largura - Tema.P(32)), 2000), QUEBRA).Height + Tema.P(16); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e); int pad = Tema.P(16);
            var r = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
            Tema.Caixa(g, r, Tema.Misturar(Tema.Painel, Tema.PainelHover, hv), sel ? Tema.Destaque : Tema.Misturar(Tema.Linha, Tema.Destaque, hv * 0.6f), Tema.P(12));
            if (sel) using (var p = Tema.Arredondado(r, Tema.P(12))) using (var pen = new Pen(Tema.Destaque, Math.Max(1.6f, Tema.E * 1.8f))) g.DrawPath(pen, p);
            var rd = new RectangleF(Tema.P(6), Tema.P(6), Width - Tema.P(12), Desenho);
            using (var p = Tema.Arredondado(rd, Tema.P(8))) { var c = g.Clip; g.SetClip(p); Cena(g, rd); g.Clip = c; }
            int y = Tema.P(6) + Desenho + Tema.P(12), xt = pad;
            // bolinha de escolha
            float d = Tema.P(16); var rb = new RectangleF(Width - pad - d, y + Tema.P(3), d, d);
            using (var pen = new Pen(sel ? Tema.Destaque : Tema.Suave, Math.Max(1.4f, Tema.E * 1.5f))) g.DrawEllipse(pen, rb);
            if (sel) using (var b = new SolidBrush(Tema.Destaque)) g.FillEllipse(b, rb.X + d * 0.25f, rb.Y + d * 0.25f, d * 0.5f, d * 0.5f);
            int fim = Width - pad - (int)d - Tema.P(8);
            Tema.Texto1(g, Text, Tema.CorpoB, new Rectangle(xt, y, fim - xt, Tema.P(22)), Enabled ? Tema.Texto : Tema.Suave, TextFormatFlags.VerticalCenter);
            if (!string.IsNullOrEmpty(Selo))
            {
                int ws = TextRenderer.MeasureText(Selo, Tema.PequenaB, Size.Empty, TextFormatFlags.NoPadding).Width + Tema.P(14); var rs = new RectangleF(rd.Right - ws - Tema.P(8), rd.Y + Tema.P(8), ws, Tema.P(20));
                using (var p = Tema.Arredondado(rs, Tema.P(10))) using (var b = new SolidBrush(Tema.Fundo)) g.FillPath(b, p);
                TextRenderer.DrawText(g, Selo, Tema.PequenaB, Rectangle.Round(rs), Tema.Destaque, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            TextRenderer.DrawText(g, Descricao, Tema.Pequena, new Rectangle(pad, y + Tema.P(24), Width - 2 * pad, Height - y - Tema.P(30)), Tema.Suave, QUEBRA);
        }

        // cena simples desenhada aqui mesmo: 0 = com sombra e textura, 1 = lisa, 2 = lisa e em 4:3 (barras dos lados)
        void Cena(Graphics g, RectangleF r)
        {
            using (var b = new SolidBrush(Color.Black)) g.FillRectangle(b, r);
            if (Tipo == 2) { float bw = r.Width * 0.14f; r = new RectangleF(r.X + bw, r.Y, r.Width - 2 * bw, r.Height); }
            float w = r.Width, h = r.Height, x = r.X, y = r.Y, ch = y + h * 0.62f;
            using (var b = new LinearGradientBrush(new RectangleF(x, y - 1, w, h * 0.62f + 2), Color.FromArgb(70, 98, 128), Color.FromArgb(158, 172, 178), 90f)) g.FillRectangle(b, x, y, w, h * 0.62f);
            using (var b = new SolidBrush(Color.FromArgb(150, 126, 92))) g.FillRectangle(b, x, ch, w, h * 0.38f + 1);
            using (var b = new SolidBrush(Color.FromArgb(178, 148, 106))) g.FillPolygon(b, new[] { new PointF(x, y + h * 0.10f), new PointF(x + w * 0.30f, y + h * 0.26f), new PointF(x + w * 0.30f, ch), new PointF(x, y + h * 0.86f) });
            using (var b = new SolidBrush(Color.FromArgb(200, 170, 124))) g.FillPolygon(b, new[] { new PointF(x + w, y + h * 0.04f), new PointF(x + w * 0.66f, y + h * 0.24f), new PointF(x + w * 0.66f, ch), new PointF(x + w, y + h * 0.90f) });
            var cx = new RectangleF(x + w * 0.42f, y + h * 0.44f, h * 0.34f, h * 0.34f);
            if (Tipo == 0)
            {
                using (var b = new SolidBrush(Color.FromArgb(95, 30, 22, 14)))
                {
                    g.FillPolygon(b, new[] { new PointF(x, y + h * 0.86f), new PointF(x + w * 0.30f, ch), new PointF(x + w * 0.44f, ch), new PointF(x + w * 0.20f, y + h), new PointF(x, y + h) });
                    g.FillPolygon(b, new[] { new PointF(cx.X, cx.Bottom), new PointF(cx.Right, cx.Bottom), new PointF(cx.Right + h * 0.34f, cx.Bottom + h * 0.12f), new PointF(cx.X + h * 0.26f, cx.Bottom + h * 0.12f) });
                }
                using (var pen = new Pen(Color.FromArgb(60, 60, 40, 20)))
                    for (int i = 1; i < 5; i++) { g.DrawLine(pen, x, y + h * (0.10f + 0.155f * i), x + w * 0.30f, y + h * (0.26f + 0.075f * i)); g.DrawLine(pen, x + w, y + h * (0.04f + 0.175f * i), x + w * 0.66f, y + h * (0.24f + 0.08f * i)); }
            }
            using (var b = new SolidBrush(Color.FromArgb(140, 92, 46))) g.FillRectangle(b, cx);
            using (var pen = new Pen(Color.FromArgb(92, 58, 26), Math.Max(1.5f, h * 0.025f))) { g.DrawRectangle(pen, cx.X, cx.Y, cx.Width, cx.Height); if (Tipo == 0) { g.DrawLine(pen, cx.X, cx.Y, cx.Right, cx.Bottom); g.DrawLine(pen, cx.Right, cx.Y, cx.X, cx.Bottom); } }
            // mira
            float mx = x + w / 2, my = y + h / 2, a = h * 0.03f, l = h * 0.075f;
            using (var pen = new Pen(Color.FromArgb(120, 255, 120), Math.Max(1.5f, h * 0.018f))) { g.DrawLine(pen, mx - a - l, my, mx - a, my); g.DrawLine(pen, mx + a, my, mx + a + l, my); g.DrawLine(pen, mx, my - a - l, mx, my - a); g.DrawLine(pen, mx, my + a, mx, my + a + l); }
        }
    }

    // título de grupo no menu ("OTIMIZAÇÕES"); sem altura para o texto vira só um risco
    public class TituloMenu : Desenhado
    {
        public TituloMenu(string t) { Text = t; TabStop = false; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            if (Height < Tema.P(18)) { using (var pen = new Pen(Tema.Linha)) g.DrawLine(pen, Tema.P(22), Height / 2, Width - Tema.P(22), Height / 2); return; }
            Tema.Texto1(g, Text, Tema.PequenaB, new Rectangle(Tema.P(22), 0, Width - Tema.P(40), Height - Tema.P(3)), Tema.Misturar(Tema.Lateral, Tema.Suave, 0.75f), TextFormatFlags.Bottom);
        }
    }
}
