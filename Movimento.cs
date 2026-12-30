// O que se mexe na tela de trabalho: o anel de progresso, as brasas e as etapas.
// O anel e as brasas são desenhados por uma thread só deles: com o app ocupado aplicando ajustes, a tela continua lisa.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

namespace REIOtimizador
{
    // um lugar na tela para um desenho que mora em outra thread
    public class Quadro8 : FrameworkElement
    {
        static Dispatcher fio; static readonly object tranca = new object(); static readonly List<VisualTarget> alvos = new List<VisualTarget>(); // guardados: sem isso o coletor de memória apaga o desenho
        readonly ContainerVisual casa; readonly Size tam; readonly bool junto; // junto = na mesma thread da tela (só para a foto de conferência, que não enxerga a outra)
        public Quadro8(double w, double h, bool junto) { tam = new Size(w, h); Width = w; Height = h; this.junto = junto; IsHitTestVisible = false; casa = junto ? new ContainerVisual() : new HostVisual(); AddVisualChild(casa); }
        protected override int VisualChildrenCount { get { return 1; } }
        protected override Visual GetVisualChild(int i) { return casa; }
        protected override Size MeasureOverride(Size s) { return tam; }
        static Dispatcher Fio()
        {
            lock (tranca)
            {
                if (fio != null) return fio; var ok = new ManualResetEvent(false);
                var t = new Thread(() => { fio = Dispatcher.CurrentDispatcher; ok.Set(); Dispatcher.Run(); }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "animação" }; t.SetApartmentState(ApartmentState.STA); t.Start(); ok.WaitOne(); return fio;
            }
        }
        public void Fazer(Action a) { if (junto) a(); else Fio().BeginInvoke(DispatcherPriority.Normal, new Action(() => { try { a(); } catch (Exception e) { Core.Log("aviso: animação: " + e.Message); } })); }
        public void Montar(Func<FrameworkElement> f)
        {
            Fazer(() => { var x = f(); x.Measure(tam); x.Arrange(new Rect(tam)); if (junto) casa.Children.Add(x); else alvos.Add(new VisualTarget((HostVisual)casa) { RootVisual = x }); });
        }
    }

    // desenho refeito na hora. Fora de uma janela o WPF não refaz o layout sozinho: OnRender e TextBlock ficariam parados no primeiro desenho
    class Tinta : FrameworkElement
    {
        readonly DrawingVisual d = new DrawingVisual(); public Tinta() { AddVisualChild(d); }
        protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return d; }
        protected void Pintar(Action<DrawingContext> f) { using (var c = d.RenderOpen()) f(c); }
    }
    // o que está escrito no meio do anel: o número, o % e a linha de baixo
    class Letreiro : Tinta
    {
        public FontFamily Fonte; public Brush Branco, Laranja, Cinza; string n = "", b = ""; bool pct;
        FormattedText T(string s, double t, FontWeight p, Brush c) { return new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Fonte, FontStyles.Normal, p, FontStretches.Normal), t, c, null, TextFormattingMode.Ideal); }
        public string Numero { get { return n; } }
        public void Por(string numero, bool porcento, string baixo)
        {
            if (numero == n && porcento == pct && baixo == b) return; n = numero; pct = porcento; b = baixo;
            Pintar(d => { double c = Width / 2; if (n == "") return; var x = T(n, pct ? 60 : 46, FontWeights.Bold, Branco); var s = pct ? T("%", 23, FontWeights.SemiBold, Laranja) : null; double w = x.WidthIncludingTrailingWhitespace + (s == null ? 0 : 4 + s.Width), y = c - x.Height / 2 - (b == "" ? 0 : 9); d.DrawText(x, new Point(c - w / 2, y)); if (s != null) d.DrawText(s, new Point(c + w / 2 - s.Width, y + x.Baseline - s.Baseline)); if (b != "") { var z = T(b, 12.5, FontWeights.Medium, Cinza); d.DrawText(z, new Point(c - z.Width / 2, y + x.Height - 5)); } });
        }
    }

    // arco que cresce com a parte feita (0 a 1), com a ponta acesa
    class Anel : Tinta
    {
        public static readonly DependencyProperty ParteProperty = DependencyProperty.Register("Parte", typeof(double), typeof(Anel), new PropertyMetadata(0.0, (o, e) => { var a = (Anel)o; a.Pintar(a.Desenhar); if (a.Mudou != null) a.Mudou((double)e.NewValue); }));
        public double R; public Pen Traco, Halo; public Brush Ponta; public Action<double> Mudou;
        public static Point Em(double c, double r, double parte) { double a = 2 * Math.PI * parte; return new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)); }
        public static Geometry Arco(double c, double r, double de, double ate)
        {
            if (ate - de >= 0.9995) return new EllipseGeometry(new Point(c, c), r, r);
            var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(Em(c, r, de), false, false); x.ArcTo(Em(c, r, ate), new Size(r, r), 0, ate - de > 0.5, SweepDirection.Clockwise, true, false); } g.Freeze(); return g;
        }
        void Desenhar(DrawingContext d)
        {
            double p = (double)GetValue(ParteProperty), c = Width / 2; if (p <= 0.0015) return; var g = Arco(c, R, 0, Math.Min(1, p)); d.DrawGeometry(null, Halo, g); d.DrawGeometry(null, Traco, g);
            var q = Em(c, R, p); d.DrawEllipse(Ponta, null, q, 17, 17); d.DrawEllipse(Brushes.White, null, q, 3.2, 3.2);
        }
    }

    // arco (ou risquinhos) que some para trás, como um cometa: desenhado uma vez, só gira
    class Cauda : FrameworkElement
    {
        public double R, Grosso, Volta; public int Partes; public bool Riscos; public Color Cor;
        protected override void OnRender(DrawingContext d)
        {
            double c = Width / 2;
            for (int i = 0; i < Partes; i++)
            {
                double k = (i + 1.0) / Partes; var b = new SolidColorBrush(Color.FromArgb((byte)(255 * k * k), Cor.R, Cor.G, Cor.B)); b.Freeze(); var pen = new Pen(b, Grosso) { EndLineCap = !Riscos && i == Partes - 1 ? PenLineCap.Round : PenLineCap.Flat }; pen.Freeze(); double a = Volta * i / Partes;
                if (Riscos) d.DrawLine(pen, Anel.Em(c, R - 4, a), Anel.Em(c, R + 4, a)); else d.DrawGeometry(null, pen, Anel.Arco(c, R, a, a + Volta / Partes * 1.04));
            }
        }
    }

    // o anel grande da tela de trabalho. Tudo aqui dentro roda na thread da animação
    class Hud
    {
        const double T = 360, C = 180, R = 122; readonly Quadro8 v; Anel anel; UIElement cometa; Letreiro letra; string baixo = ""; bool sabe; int? fps; bool ligado, calado, roda; Canvas atras, frente; UIElement fixa; DispatcherTimer cala;
        readonly List<Action> liga = new List<Action>(), desliga = new List<Action>();
        static readonly Color LAR = Color.FromRgb(0xFF, 0x7A, 0x1A), CLARO = Color.FromRgb(0xFF, 0xC0, 0x8A);

        public Hud(Quadro8 v, FontFamily fonte) { this.v = v; v.Montar(() => Desenho(fonte)); }
        static Brush Luz(Color c, byte meio, double ate) { var b = new RadialGradientBrush(); b.GradientStops.Add(new GradientStop(Color.FromArgb(meio, c.R, c.G, c.B), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(meio / 3), c.R, c.G, c.B), ate * 0.55)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), ate)); b.Freeze(); return b; }
        static Brush Cheio(byte a, Color c) { var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); b.Freeze(); return b; }
        static Ellipse Bola(double r) { var e = new Ellipse { Width = 2 * r, Height = 2 * r }; Canvas.SetLeft(e, C - r); Canvas.SetTop(e, C - r); return e; }
        DoubleAnimation Sempre(double de, double para, double s, bool vaiEvolta = false, double atraso = 0)
        {
            var a = new DoubleAnimation(de, para, new Duration(TimeSpan.FromSeconds(s))) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = vaiEvolta, BeginTime = TimeSpan.FromSeconds(atraso) }; if (vaiEvolta) a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }; if (fps != null) Timeline.SetDesiredFrameRate(a, fps); return a;
        }
        // guardado como imagem na placa de vídeo: girar ou crescer uma imagem não custa processador; redesenhar 60 arcos por quadro custa
        static T Guarda<T>(T e, double escala = 1.5) where T : UIElement { var b = new BitmapCache(escala); b.Freeze(); e.CacheMode = b; return e; }
        void Gira(FrameworkElement e, double s, double de = 0) { var r = new RotateTransform(de, double.IsNaN(e.Width) ? C : e.Width / 2, double.IsNaN(e.Height) ? C : e.Height / 2); e.RenderTransform = r; liga.Add(() => r.BeginAnimation(RotateTransform.AngleProperty, Sempre(de, s > 0 ? de + 360 : de - 360, Math.Abs(s)))); desliga.Add(() => r.BeginAnimation(RotateTransform.AngleProperty, null)); }
        void Pulsa(UIElement e, double de, double para, double s) { e.Opacity = (de + para) / 2; liga.Add(() => e.BeginAnimation(UIElement.OpacityProperty, Sempre(de, para, s, true))); desliga.Add(() => e.BeginAnimation(UIElement.OpacityProperty, null)); }

        FrameworkElement Desenho(FontFamily fonte)
        {
            var tela = new Canvas { Width = T, Height = T }; TextOptions.SetTextRenderingMode(tela, TextRenderingMode.Grayscale); TextOptions.SetTextHintingMode(tela, TextHintingMode.Animated);
            atras = new Canvas { Width = T, Height = T }; frente = new Canvas { Width = T, Height = T }; // o que se mexe fica em duas camadas, que somem juntas quando o app mede
            var parada = Bola(C); parada.Fill = Luz(LAR, 0x4D, 1); parada.Opacity = 0; tela.Children.Add(Guarda(parada, 1)); fixa = parada; tela.Children.Add(atras);
            var luz = Bola(C); luz.Fill = Luz(LAR, 0x66, 1); atras.Children.Add(Guarda(luz, 1)); Pulsa(luz, 0.45, 1, 1.7);
            // ondas que saem do anel e somem
            for (int i = 0; i < 2; i++)
            {
                var o = Bola(R); o.Stroke = Cheio(0xB0, LAR); o.StrokeThickness = 1.5; o.Opacity = 0; var z = new ScaleTransform(1, 1, R, R); o.RenderTransform = z; atras.Children.Add(Guarda(o)); double atraso = 1.7 * i;
                liga.Add(() => { z.BeginAnimation(ScaleTransform.ScaleXProperty, Sempre(1, 1.44, 3.4, false, atraso)); z.BeginAnimation(ScaleTransform.ScaleYProperty, Sempre(1, 1.44, 3.4, false, atraso)); o.BeginAnimation(UIElement.OpacityProperty, Sempre(0.55, 0, 3.4, false, atraso)); });
                desliga.Add(() => { z.BeginAnimation(ScaleTransform.ScaleXProperty, null); z.BeginAnimation(ScaleTransform.ScaleYProperty, null); o.BeginAnimation(UIElement.OpacityProperty, null); });
            }
            // régua de risquinhos, com um trecho aceso passando por ela
            var regua = new Cauda { Width = T, Height = T, R = 150, Grosso = 1.4, Volta = 1, Partes = 90, Riscos = true, Cor = Colors.White, Opacity = 0.16 }; atras.Children.Add(Guarda(regua)); Gira(regua, 70);
            var passa = new Cauda { Width = T, Height = T, R = 150, Grosso = 1.8, Volta = 0.3, Partes = 27, Riscos = true, Cor = LAR }; atras.Children.Add(Guarda(passa)); Gira(passa, 5.5);
            var fundo = Bola(R + 9); fundo.Fill = Cheio(0xD9, Color.FromRgb(0x0D, 0x0D, 0x0F)); tela.Children.Add(Guarda(fundo)); var trilho = Bola(R + 5); trilho.Stroke = Cheio(0x17, Colors.White); trilho.StrokeThickness = 10; tela.Children.Add(Guarda(trilho));
            // arcos finos de dentro, cada um para um lado
            tela.Children.Add(frente);
            var d1 = new Cauda { Width = T, Height = T, R = 103, Grosso = 2, Volta = 0.34, Partes = 34, Cor = CLARO, Opacity = 0.75 }; frente.Children.Add(Guarda(d1)); Gira(d1, 3.1); var d2 = new Cauda { Width = T, Height = T, R = 96, Grosso = 1.5, Volta = 0.22, Partes = 24, Cor = LAR, Opacity = 0.7 }; var dd = new Canvas { Width = T, Height = T, RenderTransform = new ScaleTransform(-1, 1, C, C) }; dd.Children.Add(Guarda(d2)); frente.Children.Add(dd); Gira(d2, 4.3);
            // sem previsão de quanto falta: um cometa dá voltas no lugar do progresso
            var cm = new Cauda { Width = T, Height = T, R = R, Grosso = 10, Volta = 0.42, Partes = 60, Cor = LAR }; frente.Children.Add(Guarda(cm)); Gira(cm, 1.5); cometa = cm;
            var tinta = new LinearGradientBrush(LAR, CLARO, 45); tinta.Freeze(); var pt = new Pen(tinta, 10) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; pt.Freeze(); var ph = new Pen(Cheio(0x38, LAR), 22) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; ph.Freeze();
            anel = new Anel { Width = T, Height = T, R = R, Traco = pt, Halo = ph, Ponta = Luz(CLARO, 0xE6, 1), Opacity = 0, Mudou = p => { if (sabe && !calado) letra.Por(Inteiro(p), true, baixo); } }; tela.Children.Add(anel);
            // faíscas em órbita
            for (int i = 0; i < 5; i++) { double r = 1.4 + i % 3 * 0.7, raio = 140 + i * 8; var orb = new Canvas { Width = T, Height = T }; var f = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = Cheio(0xFF, i % 2 == 0 ? CLARO : LAR) }; Canvas.SetLeft(f, C - r); Canvas.SetTop(f, C - raio - r); orb.Children.Add(f); frente.Children.Add(orb); Gira(orb, (i % 2 == 0 ? 1 : -1) * (5.2 + i * 1.9), 72 * i); Pulsa(f, 0.25, 1, 0.8 + i * 0.3); }
            letra = new Letreiro { Width = T, Height = T, Fonte = fonte, Branco = Cheio(0xFF, Color.FromRgb(0xF4, 0xF4, 0xF5)), Laranja = Cheio(0xFF, Color.FromRgb(0xFF, 0xA1, 0x4D)), Cinza = Cheio(0xFF, Color.FromRgb(0xA0, 0xA0, 0xA7)) }; tela.Children.Add(letra);
            return tela;
        }
        static string Inteiro(double p) { return ((int)Math.Floor(Math.Max(0, p) * 100 + 0.0001)).ToString(); }
        static void Some(UIElement e, double para) { e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(para, new Duration(TimeSpan.FromSeconds(0.45)))); }

        // parte NaN = sem previsão: aparece o cometa e, no meio, o tempo que já passou
        public void Andar(double parte, double seg, string tempo, string rotulo)
        {
            v.Fazer(() =>
            {
                baixo = rotulo ?? ""; bool agora = !double.IsNaN(parte);
                if (agora != sabe || letra.Numero == "") { sabe = agora; if (ligado) { Some(anel, sabe ? 1 : 0); Some(cometa, sabe ? 0 : 1); } else { anel.BeginAnimation(UIElement.OpacityProperty, null); cometa.BeginAnimation(UIElement.OpacityProperty, null); anel.Opacity = sabe ? 1 : 0; cometa.Opacity = sabe ? 0 : 1; } }
                letra.Por(sabe ? Inteiro((double)anel.GetValue(Anel.ParteProperty)) : tempo, sabe, baixo); if (!sabe) return;
                double era = (double)anel.GetValue(Anel.ParteProperty); if (!ligado || parte < era - 0.02) { anel.BeginAnimation(Anel.ParteProperty, null); anel.SetValue(Anel.ParteProperty, ligado ? era : parte); if (!ligado) return; }
                var a = new DoubleAnimation(parte, new Duration(TimeSpan.FromSeconds(seg))) { EasingFunction = seg < 0.9 ? new CubicEase { EasingMode = EasingMode.EaseOut } : null }; if (seg == 1) Timeline.SetDesiredFrameRate(a, 12); else if (fps != null) Timeline.SetDesiredFrameRate(a, fps); anel.BeginAnimation(Anel.ParteProperty, a); // medindo, o arco anda uma fração de grau por segundo
            });
        }
        public void Zerar() { v.Fazer(() => { anel.BeginAnimation(Anel.ParteProperty, null); anel.SetValue(Anel.ParteProperty, 0.0); letra.Por("", false, ""); }); }
        public void Ligar(bool sim, int? quadros) { v.Fazer(() => { ligado = sim; fps = quadros; Acertar(); }); }
        // o app mede em silêncio: o que gira some aos poucos, para, e fica só o anel com a contagem, que muda uma vez por segundo
        public void Calar(bool sim) { v.Fazer(() => { if (sim == calado) return; calado = sim; if (ligado) { Some(atras, sim ? 0 : 1); Some(frente, sim ? 0 : 1); Some(fixa, sim ? 1 : 0); } else foreach (var x in new[] { atras, frente, fixa }) { x.BeginAnimation(UIElement.OpacityProperty, null); x.Opacity = x == fixa == sim ? 1 : 0; } Acertar(); }); }
        void Acertar()
        {
            if (cala != null) { cala.Stop(); cala = null; } bool deve = ligado && !calado; if (deve == roda) return;
            if (deve || !ligado) { roda = deve; foreach (var a in deve ? liga : desliga) a(); return; }
            cala = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.5) }; cala.Tick += (s, e) => { cala.Stop(); cala = null; roda = false; foreach (var a in desliga) a(); }; cala.Start();
        }
        public void Contagem(int falta, double parte) { v.Fazer(() => { sabe = true; cometa.BeginAnimation(UIElement.OpacityProperty, null); cometa.Opacity = 0; anel.BeginAnimation(UIElement.OpacityProperty, null); anel.Opacity = 1; anel.BeginAnimation(Anel.ParteProperty, null); anel.SetValue(Anel.ParteProperty, parte); letra.Por(falta.ToString(), false, falta == 1 ? "segundo" : "segundos"); }); }
    }

    // brasas subindo por toda a tela
    class Fagulhas
    {
        Canvas tela; DispatcherTimer cala; readonly Quadro8 v; readonly List<Action> liga = new List<Action>(), desliga = new List<Action>(); bool ligado;
        public Fagulhas(Quadro8 v, double w, double h, int quantas)
        {
            this.v = v; v.Montar(() =>
            {
                tela = new Canvas { Width = w, Height = h }; var s = new Random(11);
                for (int i = 0; i < quantas; i++)
                {
                    double t = 1.4 + s.NextDouble() * s.NextDouble() * 4.5, x = s.NextDouble() * w, dura = 6 + s.NextDouble() * 8, atraso = -s.NextDouble() * dura, lado = -60 + s.NextDouble() * 200, forte = 0.35 + s.NextDouble() * 0.6; var cor = Color.FromRgb(0xFF, (byte)(110 + s.Next(100)), (byte)(30 + s.Next(60)));
                    var tinta = new RadialGradientBrush(); tinta.GradientStops.Add(new GradientStop(cor, 0)); tinta.GradientStops.Add(new GradientStop(cor, 0.25)); tinta.GradientStops.Add(new GradientStop(Color.FromArgb(0, cor.R, cor.G, cor.B), 1)); tinta.Freeze();
                    var e = new Ellipse { Width = 3 * t, Height = 3 * t, Fill = tinta, Opacity = 0, CacheMode = new BitmapCache(1.5) }; var an = new TranslateTransform(x, h); e.RenderTransform = an; tela.Children.Add(e);
                    liga.Add(() =>
                    {
                        var sobe = new DoubleAnimation(h + 10, h * 0.12, new Duration(TimeSpan.FromSeconds(dura))) { BeginTime = TimeSpan.FromSeconds(atraso), RepeatBehavior = RepeatBehavior.Forever }; var vai = new DoubleAnimation(x, x + lado, sobe.Duration) { BeginTime = sobe.BeginTime, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                        var some = new DoubleAnimationUsingKeyFrames { BeginTime = sobe.BeginTime, Duration = sobe.Duration, RepeatBehavior = RepeatBehavior.Forever }; some.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0))); some.KeyFrames.Add(new LinearDoubleKeyFrame(forte, KeyTime.FromPercent(0.15))); some.KeyFrames.Add(new LinearDoubleKeyFrame(forte * 0.6, KeyTime.FromPercent(0.6))); some.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
                        an.BeginAnimation(TranslateTransform.YProperty, sobe); an.BeginAnimation(TranslateTransform.XProperty, vai); e.BeginAnimation(UIElement.OpacityProperty, some);
                    });
                    desliga.Add(() => { an.BeginAnimation(TranslateTransform.YProperty, null); an.BeginAnimation(TranslateTransform.XProperty, null); e.BeginAnimation(UIElement.OpacityProperty, null); });
                }
                return tela;
            });
        }
        public void Ligar(bool sim)
        {
            v.Fazer(() =>
            {
                if (sim == ligado) return; ligado = sim; bool rodando = cala != null; if (rodando) { cala.Stop(); cala = null; } tela.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(sim ? 1 : 0, new Duration(TimeSpan.FromSeconds(0.45))));
                if (sim) { if (!rodando) foreach (var a in liga) a(); return; } cala = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.5) }; cala.Tick += (s, e) => { cala.Stop(); cala = null; foreach (var a in desliga) a(); }; cala.Start();
            });
        }
    }

    public partial class Tela8
    {
        Hud hud; Fagulhas fagulhas; readonly bool mesmaThread;
        void MontarVivos()
        {
            var lh = Achar<Grid>("lugarHud"); var v = new Quadro8(360, 360, mesmaThread) { Margin = new Thickness(-30) }; lh.Children.Add(v); hud = new Hud(v, TextElement_(Raiz));
            var lb = Achar<Canvas>("lugarBrasas"); if (!leve) { var b = new Quadro8(1700, 900, mesmaThread); lb.Children.Add(b); fagulhas = new Fagulhas(b, 1700, 900, 34); }
        }
        static FontFamily TextElement_(DependencyObject o) { return System.Windows.Documents.TextElement.GetFontFamily(o); }
        // progresso da tela de trabalho. parte NaN = sem previsão; seg = em quanto tempo chega lá (1 s seguido de 1 s vira movimento contínuo)
        public void Andar(double parte, double seg, string tempo, string rotulo) { hud.Andar(parte, seg, tempo, rotulo); }
        public void Zerar() { hud.Zerar(); }
        public void Contagem(int falta, double parte) { hud.Contagem(falta, parte); }

        // ------------------------------------------------------------ luz que segue o mouse nos botões e cartões
        internal void SeguirMouse(UIElement onde)
        {
            onde.PreviewMouseMove += (s, e) => { if (!Animado) return; var d = e.OriginalSource as DependencyObject; while (d != null && !(d is System.Windows.Controls.Primitives.ButtonBase)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); var c = d as UIElement; if (c != null) Dados.SetLuz(c, e.GetPosition(c)); };
        }

        // brilho que passa de tempos em tempos no botão principal da página, e a luz que dá a volta no cartão escolhido
        static T Peca<T>(Control c, string nome) where T : class { if (c == null) return null; c.ApplyTemplate(); return c.Template == null ? null : c.Template.FindName(nome, c) as T; }
        void MontarBrilhos()
        {
            foreach (var par in new[] { new[] { "inicio", "btnHeroi" }, new[] { "confirmar", "btnComecar" }, new[] { "reiniciar", "btnReiniciarJa" }, new[] { "quedas", "btnGravar" }, new[] { "fino", "btnFinoNovo" }, new[] { "resultados", "btnVazio" } })
            {
                string nome = par[1]; TranslateTransform t = null; DispatcherTimer vez = null; // só anima enquanto o brilho passa: os 3,4 s de espera custavam o mesmo que a passagem
                Action passa = () => { var a = new DoubleAnimation(-1, 1, Dur(1.2)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop }; Cadencia(a); t.BeginAnimation(TranslateTransform.XProperty, a); };
                lacos.Add(new Laco { Pagina = par[0], Comecar = () => { if (t == null) t = Faixa(Peca<Border>(Achar<Button>(nome), "ronda")); if (t == null) return; if (vez == null) { vez = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.4) }; vez.Tick += (s, e) => { vez.Interval = TimeSpan.FromSeconds(4.6); passa(); }; } vez.Interval = TimeSpan.FromSeconds(3.4); vez.Start(); }, Parar = () => { if (vez != null) vez.Stop(); if (t != null) t.BeginAnimation(TranslateTransform.XProperty, null); } });
            }
            foreach (var par in new[] { new[] { "nivel", "4" }, new[] { "imagem", "3" } })
            {
                string pre = par[0]; int n = int.Parse(par[1]); var giros = new List<RotateTransform>();
                lacos.Add(new Laco { Pagina = pre, Comecar = () => { if (giros.Count == 0) for (int i = 0; i < n; i++) { var b = Peca<Border>(Achar<RadioButton>(pre + i), "contorno"); if (b == null) continue; var g = new RotateTransform(0, 0.5, 0.5); b.BorderBrush = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0xFF, 0xD9, 0xB0), 0), new GradientStop(Color.FromRgb(0xFF, 0x7A, 0x1A), 0.3), new GradientStop(Color.FromRgb(0x8A, 0x34, 0x00), 0.65), new GradientStop(Color.FromRgb(0xFF, 0x7A, 0x1A), 1) }, new Point(0, 0), new Point(1, 1)) { RelativeTransform = g }; giros.Add(g); } foreach (var g in giros) g.BeginAnimation(RotateTransform.AngleProperty, Volta(0, 360, 5, false, 60)); }, Parar = () => { foreach (var g in giros) g.BeginAnimation(RotateTransform.AngleProperty, null); } });
            }
            // o título da tela de trabalho tem uma luz correndo por dentro das letras
            var luz = new TranslateTransform(-1, 0); Achar<TextBlock>("rodaTitulo").Foreground = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0xFF, 0x8A, 0x32), 0), new GradientStop(Color.FromRgb(0xFF, 0x8A, 0x32), 0.35), new GradientStop(Color.FromRgb(0xFF, 0xF0, 0xE0), 0.5), new GradientStop(Color.FromRgb(0xFF, 0x8A, 0x32), 0.65), new GradientStop(Color.FromRgb(0xFF, 0x8A, 0x32), 1) }, new Point(0, 0), new Point(1, 0.12)) { RelativeTransform = luz };
            lacos.Add(new Laco { Pagina = "rodando", Comecar = () => luz.BeginAnimation(TranslateTransform.XProperty, Volta(-0.9, 0.9, 2.4, false, 60)), Parar = () => luz.BeginAnimation(TranslateTransform.XProperty, null) });
        }
        static TranslateTransform Faixa(Border b)
        {
            if (b == null) return null; var t = new TranslateTransform(-1, 0);
            b.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.36), new GradientStop(Color.FromArgb(0x73, 255, 255, 255), 0.5), new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.64) }, new Point(0, 0), new Point(1, 0.4)) { RelativeTransform = t }; return t;
        }

        // ------------------------------------------------------------ etapas (Preparar, Medir, Aplicar, Reiniciar, Comparar)
        static readonly string[] ETAPAS = { "Preparar", "Medir", "Aplicar", "Reiniciar", "Comparar" }, ICONES = { "i_escudo", "i_grafico", "i_raio", "i_reiniciar", "i_trofeu" };
        readonly List<Border> casas = new List<Border>(), fios = new List<Border>(); readonly List<Path> sinais = new List<Path>(); readonly List<TextBlock> nomes = new List<TextBlock>(); int etapa = -2; Border halo;
        void MontarEtapas()
        {
            var g = Achar<Grid>("etapas");
            for (int i = 0; i < ETAPAS.Length; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) }); if (i < ETAPAS.Length - 1) g.ColumnDefinitions.Add(new ColumnDefinition()); }
            halo = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(23), BorderThickness = new Thickness(1.5), BorderBrush = P("#99FF7A1A"), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -6, 0, 0), Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5) }; var z = new ScaleTransform(1, 1); halo.RenderTransform = z; g.Children.Add(halo);
            for (int i = 0; i < ETAPAS.Length; i++)
            {
                var p = new Path { Data = (Geometry)Raiz.FindResource(ICONES[i]), Style = (Style)Raiz.FindResource("Icone"), Width = 15, Height = 15 }; var c = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), BorderThickness = new Thickness(1), Child = p, HorizontalAlignment = HorizontalAlignment.Center }; var t = new TextBlock { Text = ETAPAS[i], FontSize = 11.5, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
                var s = new StackPanel { VerticalAlignment = VerticalAlignment.Top }; s.Children.Add(c); s.Children.Add(t); Grid.SetColumn(s, 2 * i); g.Children.Add(s); casas.Add(c); sinais.Add(p); nomes.Add(t);
                if (i == ETAPAS.Length - 1) break; var tr = new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = P("#1FFFFFFF"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-8, 16, -8, 0) }; Grid.SetColumn(tr, 2 * i + 1); g.Children.Add(tr);
                var f = new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = P("#FF7A1A"), VerticalAlignment = VerticalAlignment.Top, Margin = tr.Margin, RenderTransformOrigin = new Point(0, 0.5), RenderTransform = new ScaleTransform(0, 1) }; Grid.SetColumn(f, 2 * i + 1); g.Children.Add(f); fios.Add(f);
            }
            lacos.Add(new Laco { Pagina = "rodando", Comecar = () => { foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) z.BeginAnimation(p, Volta(0.8, 1.12, 0.95, true, 60)); }, Parar = () => { foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) z.BeginAnimation(p, null); } });
        }
        public void Etapa(int n)
        {
            Ver("etapas", n >= 0); if (n == etapa) return; etapa = n; if (n < 0) return; Grid.SetColumn(halo, 2 * n); Animar(halo, UIElement.OpacityProperty, 1, 0.4);
            for (int i = 0; i < casas.Count; i++)
            {
                bool foi = i < n, agora = i == n; casas[i].Background = foi ? P("#FF7A1A") : agora ? P("#3DFF7A1A") : P("#B31C1C1F"); casas[i].BorderBrush = P(foi || agora ? "#FF7A1A" : "#26FFFFFF"); sinais[i].Data = (Geometry)Raiz.FindResource(foi ? "i_ok" : ICONES[i]); sinais[i].Fill = P(foi ? "#1A0D03" : agora ? "#FFC08A" : "#7C7C82");
                nomes[i].Foreground = P(agora ? "#FFFFFF" : foi ? "#FFA14D" : "#8C8C92"); if (i < fios.Count) Animar((ScaleTransform)fios[i].RenderTransform, ScaleTransform.ScaleXProperty, foi ? 1 : 0, 0.7);
            }
        }
    }
}
