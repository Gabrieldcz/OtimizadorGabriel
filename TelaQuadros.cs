using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace REIOtimizador
{
    // Os quadros que explicam cada página: o gráfico da travada, o teste de cada opção, o que está guardado e a comparação que ainda vai chegar.
    // Os dois primeiros são desenhos de exemplo, com o aviso na tela, e não mostram número nenhum: número, só o medido no PC da pessoa.
    public partial class Tela8
    {
        // o cartão: foto do CS2 bem escura atrás, título e, se for o caso, o selo "Exemplo"
        StackPanel Quadro(string onde, string foto, string titulo, string selo)
        {
            var fora = Achar<Grid>(onde); fora.Children.Clear(); fora.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = P("#161618") }); var f = new Border { CornerRadius = new CornerRadius(14), Opacity = 0.34 }; fora.Children.Add(f);
            Pegar(foto, (b, veio) => f.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }, 640); fora.Children.Add(new Border { CornerRadius = new CornerRadius(14), BorderBrush = P("#1FFFFFFF"), BorderThickness = new Thickness(1), Background = new LinearGradientBrush(Color.FromArgb(0x70, 0x16, 0x16, 0x18), Color.FromArgb(0xF4, 0x16, 0x16, 0x18), 90) });
            var s = new StackPanel { Margin = new Thickness(26, 22, 26, 24) }; var c = new DockPanel { Margin = new Thickness(0, 0, 0, 18) }; if (selo != null) { var q = new Border { CornerRadius = new CornerRadius(6), Background = P("#24FFFFFF"), Padding = new Thickness(8, 3, 8, 4), Child = T(selo, 11, "#C8C8CE") }; DockPanel.SetDock(q, Dock.Right); c.Children.Add(q); }
            var t = T(titulo, 14.5, "#FFFFFF", true); t.VerticalAlignment = VerticalAlignment.Center; c.Children.Add(t); s.Children.Add(c); fora.Children.Add(s); return s;
        }
        // repete uma sequência de momentos (segundo, valor) dentro de um ciclo
        AnimationTimeline Ciclo(double total, params double[] m) { var a = new DoubleAnimationUsingKeyFrames { Duration = Dur(total), RepeatBehavior = RepeatBehavior.Forever }; for (int i = 0; i < m.Length; i += 2) a.KeyFrames.Add(new EasingDoubleKeyFrame(m[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(m[i])), SAI)); Cadencia(a); return a; }

        // ------------------------------------------------------------ antes de começar: quanto tempo cada parte leva
        string confirmado; Laco lacoConfirmar;
        public void QuadroConfirmar(double antes, double depois)
        {
            string chave = antes + "|" + depois; if (chave == confirmado) return; confirmado = chave; if (lacoConfirmar != null) { lacoConfirmar.Parar(); lacos.Remove(lacoConfirmar); }
            var s = Quadro("quadroConfirmar", "heroi1", "Quanto tempo leva", null); double total = antes + 2 + depois; int fala = depois > 4 ? (int)Math.Round(total / 10) * 10 : 5; var h = T("Uns " + fala + " minutos", 30, "#FFFFFF", true); h.Margin = new Thickness(0, -6, 0, 16); s.Children.Add(h);
            string[] ns = { "Medir antes", "Aplicar", "Reiniciar", "Medir depois" }, ics = { "i_grafico", "i_raio", "i_reiniciar", "i_trofeu" }; double[] leva = { antes, 1, 1, depois }; const double L = 296, C = 6.5; double t0 = 0; var barras = new List<ScaleTransform>(); var momentos = new List<double[]>();
            for (int i = 0; i < 4; i++)
            {
                var g = new Grid { Height = 42 }; foreach (var w in new double[] { 34, 118, 0 }) g.ColumnDefinitions.Add(w == 0 ? new ColumnDefinition() : new ColumnDefinition { Width = new GridLength(w) }); var ic = Icone(ics[i], 17, "#FF8A33"); ic.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(ic); g.Children.Add(Em(Lado(T(ns[i], 13.5, "#EBEBEC"), 0), 1));
                var tr = new Grid { Height = 8, Width = L, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center }; tr.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = P("#12FFFFFF") });
                if (leva[i] == 0) { g.Children.Add(Em(Lado(T("Já está guardado", 12.5, "#4AD080", true), 0), 2)); s.Children.Add(g); continue; }
                double x = t0 / total * L, l = leva[i] / total * L; var z = new ScaleTransform(1, 1); barras.Add(z); momentos.Add(new[] { t0 / total, (t0 + leva[i]) / total }); t0 += leva[i];
                tr.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = P("#40FF7A1A"), Width = l, Margin = new Thickness(x, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left }); tr.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = P("#FF8A33"), Width = l, Margin = new Thickness(x, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = z }); g.Children.Add(Em(tr, 2)); s.Children.Add(g);
            }
            var nota = new Border { CornerRadius = new CornerRadius(10), Background = P("#1FFF7A1A"), BorderBrush = P("#40FF7A1A"), BorderThickness = new Thickness(1), Padding = new Thickness(16, 12, 16, 13), Margin = new Thickness(0, 18, 0, 0) }; var d = new DockPanel(); var al = Icone("i_info", 17, "#FFA14D"); al.Margin = new Thickness(0, 1, 13, 0); al.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(al, Dock.Left); d.Children.Add(al);
            var tx = T("Salve o que estiver fazendo antes de começar. " + (antes > 0 ? "O app só para uma vez: mostra o seu FPS de agora e espera você clicar em Continuar." : "Depois do clique, não precisa mexer em mais nada."), 13, "#EBEBEC"); tx.TextWrapping = TextWrapping.Wrap; tx.LineHeight = 19; d.Children.Add(tx); nota.Child = d; s.Children.Add(nota);
            lacoConfirmar = new Laco { Pagina = "confirmar", Comecar = () => { for (int i = 0; i < barras.Count; i++) barras[i].BeginAnimation(ScaleTransform.ScaleXProperty, Reta(C, 0.3 + momentos[i][0] * (C - 2), 0, 0.3 + momentos[i][1] * (C - 2), 1)); }, Parar = () => { foreach (var z in barras) z.BeginAnimation(ScaleTransform.ScaleXProperty, null); } }; lacos.Add(lacoConfirmar); Acertar();
        }

        // ------------------------------------------------------------ reinício: a contagem fica no anel (visual.xaml) e o caminho já feito, embaixo
        bool fezReinicio;
        void QuadroReinicio()
        {
            if (fezReinicio) return; fezReinicio = true; var s = Quadro("quadroReinicio", "reiniciar", "Reinício automático", null); s.Children.Add(new Border { Height = 232 }); var u = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(-4, 0, -4, 0) }; string[] ns = { "Medir", "Aplicar", "Reiniciar", "Comparar" }, ics = { "i_ok", "i_ok", "i_reiniciar", "i_trofeu" };
            for (int i = 0; i < 4; i++) { bool feito = i < 2, agora = i == 2; var c = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center }; var ic = Icone(ics[i], 17, feito ? "#4AD080" : agora ? "#FFA14D" : "#8C8C92"); ic.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(ic); var t = T(ns[i], 12.5, feito || agora ? "#EBEBEC" : "#8C8C92", agora); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0); c.Children.Add(t); u.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = P(agora ? "#33FF7A1A" : "#1AFFFFFF"), BorderBrush = P(agora ? "#80FF7A1A" : "#00FFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(0, 11, 0, 11), Margin = new Thickness(4, 0, 4, 0), Child = c }); } s.Children.Add(u);
        }

        // ------------------------------------------------------------ queda de FPS: o tempo de cada quadro, com uma travada no meio
        bool fezQuedas, fezFino;
        void QuadroQuedas()
        {
            if (fezQuedas) return; fezQuedas = true; var s = Quadro("quadroQuedas", "quedas", "Tempo de cada quadro", "Exemplo"); const double L = 448, A = 168, X = 0.6; const int N = 120; var g = new Canvas { Width = L, Height = A };
            for (int i = 1; i < 4; i++) g.Children.Add(new Line { X1 = 0, X2 = L, Y1 = A * i / 4, Y2 = A * i / 4, Stroke = P("#17FFFFFF"), StrokeThickness = 1 }); g.Children.Add(new Line { X1 = 0, X2 = L, Y1 = A - 0.5, Y2 = A - 0.5, Stroke = P("#2EFFFFFF"), StrokeThickness = 1 });
            var r = new Random(7); var ps = new PointCollection(); for (int i = 0; i < N; i++) { double x = (double)i / (N - 1), d = (x - X) / 0.016, y = 0.24 + 0.035 * Math.Sin(i * 0.55) + 0.05 * (r.NextDouble() - 0.5) + 0.62 * Math.Exp(-d * d) + (x > X ? 0.13 * Math.Exp(-(x - X) * 16) : 0); ps.Add(new Point(x * L, A * (1 - y))); } ps.Freeze();
            var tudo = new Canvas { Width = L, Height = A }; var area = new PointCollection(ps); area.Add(new Point(L, A)); area.Add(new Point(0, A)); area.Freeze(); tudo.Children.Add(new Polygon { Points = area, Fill = new LinearGradientBrush(Color.FromArgb(0x59, 0xFF, 0x7A, 0x1A), Color.FromArgb(0, 0xFF, 0x7A, 0x1A), 90) }); tudo.Children.Add(new Polyline { Points = ps, Stroke = P("#FF8A33"), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round });
            var abre = new ScaleTransform(1, 1); tudo.Clip = new RectangleGeometry(new Rect(0, -10, L, A + 20)) { Transform = abre }; g.Children.Add(new Polyline { Points = ps, Stroke = P("#2BFFFFFF"), StrokeThickness = 1.5 }); g.Children.Add(tudo);
            var anda = new TranslateTransform(L, 0); var guia = new Rectangle { Width = 1.5, Height = A, Fill = P("#99FFFFFF"), RenderTransform = anda, Opacity = 0 }; g.Children.Add(guia);
            var aviso = new Border { CornerRadius = new CornerRadius(8), Background = P("#FF7A1A"), Padding = new Thickness(10, 5, 11, 6), RenderTransformOrigin = new Point(0, 0.5) }; var pula = new ScaleTransform(1, 1); aviso.RenderTransform = pula; aviso.Child = T("Travada aqui", 12, "#1A0E04", true); Canvas.SetLeft(aviso, L * X + 20); Canvas.SetTop(aviso, A * 0.1); g.Children.Add(aviso); s.Children.Add(g);
            var t = T("O que derrubou", 12.5, "#A0A0A7"); t.Margin = new Thickness(0, 20, 0, 10); s.Children.Add(t); var u = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-5, 0, -5, 0) }; var luz = new List<Border>(); string[] ns = { "Calor", "Memória cheia", "Outro programa", "Driver" }, ics = { "i_calor", "i_ram", "i_janela", "i_gpu" };
            for (int i = 0; i < 4; i++) { var c = new Grid { Height = 46, Margin = new Thickness(5) }; c.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = P("#1FFFFFFF") }); var l = new Border { CornerRadius = new CornerRadius(10), Background = P("#33FF7A1A"), BorderBrush = P("#FF7A1A"), BorderThickness = new Thickness(1.5), Opacity = i == 0 ? 1 : 0 }; luz.Add(l); c.Children.Add(l); var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0) }; p.Children.Add(Icone(ics[i], 17, "#EBEBEC")); p.Children.Add(Lado(T(ns[i], 13, "#EBEBEC"), 11)); c.Children.Add(p); u.Children.Add(c); } s.Children.Add(u);
            const double C = 5.2; lacos.Add(new Laco { Pagina = "quedas", Comecar = () =>
            {
                abre.BeginAnimation(ScaleTransform.ScaleXProperty, Reta(C, 0.2, 0, 3, 1)); anda.BeginAnimation(TranslateTransform.XProperty, Reta(C, 0.2, 0, 3, L)); guia.BeginAnimation(UIElement.OpacityProperty, Ciclo(C, 0, 0, 0.3, 1, 2.9, 1, 3.2, 0, C, 0)); double q = 0.2 + 2.8 * X; aviso.BeginAnimation(UIElement.OpacityProperty, Ciclo(C, 0, 0, q, 0, q + 0.2, 1, C - 0.3, 1, C, 0)); foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) pula.BeginAnimation(p, Ciclo(C, 0, 0.7, q, 0.7, q + 0.35, 1, C, 1));
                for (int i = 0; i < 4; i++) { double v = i * C + q + 0.5, fim = (i + 1) * C; luz[i].BeginAnimation(UIElement.OpacityProperty, i == 3 ? Ciclo(4 * C, 0, 0, v, 0, v + 0.25, 1, fim - 0.3, 1, fim, 0) : Ciclo(4 * C, 0, 0, v, 0, v + 0.25, 1, fim - 0.3, 1, fim, 0, 4 * C, 0)); }
            }, Parar = () => { abre.BeginAnimation(ScaleTransform.ScaleXProperty, null); anda.BeginAnimation(TranslateTransform.XProperty, null); guia.BeginAnimation(UIElement.OpacityProperty, null); aviso.BeginAnimation(UIElement.OpacityProperty, null); pula.BeginAnimation(ScaleTransform.ScaleXProperty, null); pula.BeginAnimation(ScaleTransform.ScaleYProperty, null); foreach (var l in luz) l.BeginAnimation(UIElement.OpacityProperty, null); } }); Acertar();
        }
        AnimationTimeline Reta(double total, double t0, double de, double t1, double para) { var a = new DoubleAnimationUsingKeyFrames { Duration = Dur(total), RepeatBehavior = RepeatBehavior.Forever }; foreach (var k in new[] { new[] { 0, de }, new[] { t0, de }, new[] { t1, para }, new[] { total, para } }) a.KeyFrames.Add(new LinearDoubleKeyFrame(k[1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(k[0])))); Cadencia(a); return a; }

        // ------------------------------------------------------------ ajuste fino: a mesma cena com a opção ligada e desligada, e o veredito
        void QuadroFino()
        {
            if (fezFino) return; fezFino = true; var s = Quadro("quadroFino", "fino", "A mesma cena, com e sem cada ajuste", "Exemplo"); var barras = new List<ScaleTransform>(); var selos = new List<Border>(); const double L = 268;
            string[] nomes = { "Primeiro ajuste", "Segundo ajuste", "Terceiro ajuste" }, fim = { "Ajudou: fica", "Atrapalhou: sai", "Não fez diferença" }, cor = { "#46C878", "#F0605A", "#A0A0A7" }, ics = { "i_certo", "i_nao", "i_menos" }; double[] com = { 0.94, 0.68, 0.8 }, sem = { 0.76, 0.84, 0.8 };
            for (int i = 0; i < 3; i++)
            {
                var c = new Border { CornerRadius = new CornerRadius(10), Background = P("#1AFFFFFF"), Padding = new Thickness(16, 13, 14, 15), Margin = new Thickness(0, i == 0 ? 0 : 10, 0, 0) }; var p = new StackPanel(); c.Child = p; var topo = new DockPanel { Height = 26, Margin = new Thickness(0, 0, 0, 9) };
                var q = (Color)ColorConverter.ConvertFromString(cor[i]); var se = new StackPanel { Orientation = Orientation.Horizontal }; var ic = Icone(ics[i], 13, cor[i]); if (i == 2) ic.Height = 3; se.Children.Add(ic); se.Children.Add(Lado(T(fim[i], 12, cor[i], true), 7)); var selo = new Border { CornerRadius = new CornerRadius(13), Background = new SolidColorBrush(Color.FromArgb(0x24, q.R, q.G, q.B)), Padding = new Thickness(11, 0, 12, 0), Child = se }; selos.Add(selo); DockPanel.SetDock(selo, Dock.Right); topo.Children.Add(selo); var nome = T(nomes[i], 13.5, "#EBEBEC", true); nome.VerticalAlignment = VerticalAlignment.Center; topo.Children.Add(nome); p.Children.Add(topo);
                for (int k = 0; k < 2; k++) { var li = new Grid { Margin = new Thickness(0, k == 0 ? 0 : 7, 0, 0) }; li.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) }); li.ColumnDefinitions.Add(new ColumnDefinition()); li.Children.Add(T(k == 0 ? "Ligado" : "Desligado", 12, "#A0A0A7")); var tr = new Grid { Height = 8, Width = L, HorizontalAlignment = HorizontalAlignment.Left }; tr.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = P("#1FFFFFFF") }); var z = new ScaleTransform(k == 0 ? com[i] : sem[i], 1); barras.Add(z); tr.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = P(k == 0 ? "#FF8A33" : "#8C8C92"), RenderTransform = z }); li.Children.Add(Em(tr, 1)); p.Children.Add(li); }
                s.Children.Add(c);
            }
            const double C = 11; lacos.Add(new Laco { Pagina = "fino", Comecar = () =>
            {
                for (int i = 0; i < 3; i++) { double t = 0.3 + i * 2.4; barras[2 * i].BeginAnimation(ScaleTransform.ScaleXProperty, Ciclo(C, 0, 0, t, 0, t + 0.9, com[i], C - 0.5, com[i], C, 0)); barras[2 * i + 1].BeginAnimation(ScaleTransform.ScaleXProperty, Ciclo(C, 0, 0, t + 0.7, 0, t + 1.6, sem[i], C - 0.5, sem[i], C, 0)); selos[i].BeginAnimation(UIElement.OpacityProperty, Ciclo(C, 0, 0, t + 1.7, 0, t + 2, 1, C - 0.5, 1, C, 0)); }
            }, Parar = () => { foreach (var b in barras) b.BeginAnimation(ScaleTransform.ScaleXProperty, null); foreach (var b in selos) b.BeginAnimation(UIElement.OpacityProperty, null); } }); Acertar();
        }

        // ------------------------------------------------------------ voltar ao original: quanto está guardado de cada parte do PC
        string guardado;
        public void Guardados(Dictionary<string, int> porParte)
        {
            string chave = string.Join("|", Catalogo.Ordem.Select(c => porParte.ContainsKey(c) ? porParte[c] : 0)); if (chave == guardado) return; guardado = chave; var s = Quadro("quadroOriginal", "vazio", "Valores originais guardados", null); string[] ics = { "i_energia", "i_jogo", "i_globo", "i_teclado", "i_janela", "i_windows", "i_cadeado", "i_vassoura" }; int maior = Math.Max(1, porParte.Count == 0 ? 1 : porParte.Values.Max());
            for (int i = 0; i < Catalogo.Ordem.Length; i++)
            {
                int n; porParte.TryGetValue(Catalogo.Ordem[i], out n); var g = new Grid { Height = 39 }; foreach (var w in new double[] { 34, 150, 0, 48 }) g.ColumnDefinitions.Add(w == 0 ? new ColumnDefinition() : new ColumnDefinition { Width = new GridLength(w) }); var ic = Icone(ics[i], 17, n > 0 ? "#FF8A33" : "#6E6E75"); ic.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(ic); g.Children.Add(Em(Lado(T(Catalogo.Ordem[i].Replace("&", "e"), 13.5, n > 0 ? "#EBEBEC" : "#8C8C92"), 0), 1));
                var tr = new Grid { Height = 5, VerticalAlignment = VerticalAlignment.Center }; tr.Children.Add(new Border { CornerRadius = new CornerRadius(2.5), Background = P("#1AFFFFFF") }); if (n > 0) { var z = new ScaleTransform(Math.Max(0.04, (double)n / maior), 1); tr.Children.Add(new Border { CornerRadius = new CornerRadius(2.5), Background = P("#FF7A1A"), RenderTransform = z }); if (Animado && Pagina == "original") z.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, z.ScaleX, Dur(0.7)) { EasingFunction = CHEGA, BeginTime = TimeSpan.FromMilliseconds(60 * i) }); } g.Children.Add(Em(tr, 2));
                var q = Lado(T(n > 0 ? n.ToString() : "–", 13.5, n > 0 ? "#FFFFFF" : "#6E6E75", n > 0), 0); q.HorizontalAlignment = HorizontalAlignment.Right; g.Children.Add(Em(q, 3)); s.Children.Add(g);
            }
        }

        // ------------------------------------------------------------ resultados, antes da primeira medição: a comparação que vai aparecer ali
        bool? vazioTem;
        public void SemMedida(bool temAntes)
        {
            if (vazioTem == temAntes) return; bool novo = vazioTem == null; vazioTem = temAntes; var s = Quadro("quadroVazio", "heroi5", "Comparação de desempenho", null); var g = new Grid { Margin = new Thickness(0, 8, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(Em(new Border { Background = P("#1AFFFFFF") }, 1)); var brilho = new List<UIElement>();
            for (int i = 0; i < 2; i++)
            {
                bool ja = i == 0 && temAntes; var c = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center }; var t = T(i == 0 ? "Antes" : "Depois", 14, "#A0A0A7"); t.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(t);
                if (ja) { var o = Icone("i_certo", 54, "#46C878"); o.Margin = new Thickness(0, 24, 0, 22); o.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(o); } else { var b = new Border { Width = 118, Height = 52, CornerRadius = new CornerRadius(10), Background = P(i == 0 ? "#24FFFFFF" : "#40FF7A1A"), Margin = new Thickness(0, 24, 0, 24) }; brilho.Add(b); c.Children.Add(b); }
                var e = T(ja ? "Guardado" : i == 0 ? "O app mede primeiro" : "E de novo no fim", 12.5, ja ? "#46C878" : "#8C8C92"); e.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(e); g.Children.Add(Em(c, i * 2));
            }
            s.Children.Add(g); s.Children.Add(new Border { Height = 1, Background = P("#1AFFFFFF"), Margin = new Thickness(0, 24, 0, 8) }); foreach (var n in new[] { "FPS médio", "1% low", "Tempo de resposta" }) { var l = new Grid { Height = 36 }; l.Children.Add(Lado(T(n, 13, "#A0A0A7"), 0)); var b = new Border { Width = 64, Height = 12, CornerRadius = new CornerRadius(6), Background = P("#1FFFFFFF"), HorizontalAlignment = HorizontalAlignment.Right }; brilho.Add(b); l.Children.Add(b); s.Children.Add(l); }
            brilhos = brilho; if (novo) lacos.Add(new Laco { Pagina = "resultados", Comecar = () => { int k = 0; foreach (var b in brilhos) { var a = Volta(1, 0.42, 1.3, true, 30); a.BeginTime = TimeSpan.FromMilliseconds(160 * k++); b.BeginAnimation(UIElement.OpacityProperty, a); } }, Parar = () => { foreach (var b in brilhos) b.BeginAnimation(UIElement.OpacityProperty, null); } }); Acertar();
        }
        List<UIElement> brilhos = new List<UIElement>();
    }
}
