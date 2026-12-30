using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace REIOtimizador
{
    // Os números do teste na tela. No meio do ciclo, o resultado do ANTES, que espera a pessoa clicar em Continuar. No fim, a comparação:
    // a mesma foto do CS2 em cinza (ANTES) e em cores (DEPOIS), com uma alça no meio. Puxar para um lado abre os números daquele lado.
    // Só entra número medido neste PC. A curva é o FPS de cada trecho do voo, que é o mesmo caminho nos dois testes.
    public partial class Tela8
    {
        // onde a alça está, de 0 a 1. Fica num objeto só dela para poder ser animada
        class Puxada : FrameworkElement
        {
            public static readonly DependencyProperty ParteProperty = DependencyProperty.Register("Parte", typeof(double), typeof(Puxada), new PropertyMetadata(0.5, (o, e) => { var p = (Puxada)o; if (p.Mudou != null) p.Mudou(); }));
            public Action Mudou; public double Parte { get { return (double)GetValue(ParteProperty); } }
        }

        // a curva do voo: passa por todos os trechos medidos, sem quinas
        static double NoVoo(double[] v, double x)
        {
            double p = Math.Max(0, Math.Min(1, x)) * (v.Length - 1); int i = Math.Min(v.Length - 2, (int)p); double f = p - i, a = v[Math.Max(0, i - 1)], b = v[i], c = v[i + 1], d = v[Math.Min(v.Length - 1, i + 2)];
            return Math.Max(0, b + 0.5 * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a))));
        }
        static Geometry Risco(double[] v, double w, double h, double topo, bool cheio)
        {
            var g = new StreamGeometry(); int n = (v.Length - 1) * 6; Func<int, Point> em = i => new Point(w * i / n, h - h * NoVoo(v, (double)i / n) / topo);
            using (var c = g.Open()) { c.BeginFigure(cheio ? new Point(0, h) : em(0), cheio, cheio); for (int i = 0; i <= n; i++) c.LineTo(em(i), !cheio, true); if (cheio) c.LineTo(new Point(w, h), false, true); } g.Freeze(); return g;
        }
        static Brush Descendo(string cor) { var c = (Color)ColorConverter.ConvertFromString(cor); var b = new LinearGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B), 90); b.Freeze(); return b; }
        static double Entre(double v, double a, double b) { return Math.Max(a, Math.Min(b, v)); }
        internal static string Porcento(string g) { return g.Replace('.', ',').Replace(",0%", "%"); } // "+22.0%" vira "+22%"
        static string N0(double v) { return double.IsNaN(v) ? "–" : Math.Round(v, MidpointRounding.AwayFromZero).ToString("F0"); }

        // ------------------------------------------------------------ a comparação
        class Lado2 { public Grid Bloco; public TextBlock Numero; public ScaleTransform Esc; public TranslateTransform Vai; public Path Area, Linha; public double[] Voo; public Ellipse Ponto; public TranslateTransform PontoEm, FalaEm; public Border Fala; public TextBlock FalaTexto; public FrameworkElement Selo; public double Fps; }
        class Cortina
        {
            const double LADO = 380, PEGA = 84; // largura do bloco de números e da área da alça
            readonly Tela8 t; readonly bool fixa; public readonly Grid Caixa; readonly Puxada onde = new Puxada { Width = 0, Height = 0 }; readonly Lado2 antes, depois; readonly RectangleGeometry corte = new RectangleGeometry(); readonly Grid alca, risco; readonly ScaleTransform botao = new ScaleTransform(1, 1); readonly TranslateTransform alcaX = new TranslateTransform(), bandeiraX = new TranslateTransform(); readonly Border bandeira; readonly Ellipse onda; readonly ScaleTransform ondaZ = new ScaleTransform(1, 1); readonly TranslateTransform dentro = new TranslateTransform(); double bolaEm; // o botão não sai da foto nas pontas
            double L, A, topo; public bool Puxou, Espera; double altoVoo { get { return A * 0.27; } }

            // fixa = desenho parado, para a imagem de compartilhar
            public Cortina(Tela8 t, DadosFps d, bool fixa)
            {
                this.t = t; this.fixa = fixa; Caixa = new Grid { Background = Brushes.Transparent, Focusable = !fixa, Cursor = fixa ? null : Cursors.SizeWE, FocusVisualStyle = (Style)t.Raiz.FindResource("Foco") };
                antes = new Lado2 { Voo = d.VooA, Fps = d.FpsA }; depois = new Lado2 { Voo = d.VooD, Fps = d.FpsD }; if (antes.Voo == null || depois.Voo == null) antes.Voo = depois.Voo = null; else topo = Math.Max(antes.Voo.Max(), depois.Voo.Max()) * 1.06;
                // DEPOIS embaixo, em cores; ANTES por cima, em cinza, cortado onde a alça está
                var cd = Camada(depois, "#0FFF7A1A"); var ca = Camada(antes, "#4D0D0D0F"); ca.Clip = corte; Caixa.Children.Add(cd); Caixa.Children.Add(ca); Bloco(cd, depois, true, d.LowD, d.Low01D); Bloco(ca, antes, false, d.LowA, d.Low01A);
                Action<BitmapImage, bool> foto = (b, veio) => { if (b == null) return; Pintar(cd, b, veio); var c = new FormatConvertedBitmap(b, PixelFormats.Gray8, null, 0); c.Freeze(); Pintar(ca, c, veio); }; if (fixa) foto(Ler("pronto", 0), false); else t.Pegar("pronto", foto, 1120);
                Caixa.Children.Add(new Border { CornerRadius = new CornerRadius(14), BorderBrush = P("#24FFFFFF"), BorderThickness = new Thickness(1), IsHitTestVisible = false });
                Selo(antes, "ANTES", 1, HorizontalAlignment.Left); Selo(depois, "DEPOIS", 0, HorizontalAlignment.Right);

                // a alça: o risco de cima a baixo, o botão que se pega e a bandeira com o ganho
                alca = new Grid { Width = PEGA, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = alcaX, IsHitTestVisible = false }; var brilho = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; foreach (var g in new[] { new { c = "#00FF7A1A", o = 0.0 }, new { c = "#66FF7A1A", o = 0.5 }, new { c = "#00FF7A1A", o = 1.0 } }) brilho.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(g.c), g.o)); brilho.Freeze();
                risco = new Grid(); risco.Children.Add(new Rectangle { Width = 44, Fill = brilho }); risco.Children.Add(new Rectangle { Width = 3, Fill = Brushes.White }); alca.Children.Add(risco);
                onda = new Ellipse { Width = 58, Height = 58, Stroke = P("#FF9A4D"), StrokeThickness = 2, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TransformGroup { Children = { ondaZ, dentro } } }; alca.Children.Add(onda);
                var bola = new Grid { Width = 58, Height = 58, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TransformGroup { Children = { botao, dentro } } }; bola.Children.Add(new Ellipse { Fill = P("#66000000"), Margin = new Thickness(-4, -2, -4, -6) }); bola.Children.Add(new Ellipse { Fill = (Brush)t.Raiz.FindResource("FundoAcento"), Stroke = Brushes.White, StrokeThickness = 3 });
                var setas = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var se = t.Icone("i_esq", 14, "#FFFFFF"); se.Margin = new Thickness(0, 0, 7, 0); setas.Children.Add(se); setas.Children.Add(t.Icone("i_dir", 14, "#FFFFFF")); bola.Children.Add(setas); alca.Children.Add(bola); Caixa.Children.Add(alca); if (antes.Voo != null) { Marca(antes, "#E4E4E8", "#E61A1A1D", false); Marca(depois, "#FF9A4D", "#E62A1608", true); }
                string g0 = d.GanhoFps; bool sobe = g0.StartsWith("+") && g0 != "+0.0%", cai = g0.StartsWith("-") && g0 != "-0.0%"; var bt = T(sobe || cai ? Porcento(g0) + " de FPS" : "Mesmo FPS", 15, sobe ? "#7CEBA8" : cai ? "#FF9C9C" : "#EBEBEC", true);
                bandeira = new Border { CornerRadius = new CornerRadius(17), Height = 34, Padding = new Thickness(16, 0, 16, 1), Background = P(sobe ? "#F0143322" : cai ? "#F03A1616" : "#F0232327"), BorderBrush = P(sobe ? "#804AD080" : cai ? "#80F05C5C" : "#40FFFFFF"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 18, 0, 0), RenderTransform = bandeiraX, IsHitTestVisible = false, Child = bt }; bt.VerticalAlignment = VerticalAlignment.Center;
                bandeira.SizeChanged += (s, e) => Acertar(); Caixa.Children.Add(bandeira); onde.Mudou = Acertar; Caixa.Children.Add(onde); Caixa.SizeChanged += (s, e) => { L = Caixa.ActualWidth; A = Caixa.ActualHeight; Curvas(); Acertar(); };
                if (fixa) return; AutomationProperties.SetName(Caixa, "Comparação do FPS médio: antes " + N0(d.FpsA) + ", depois " + N0(d.FpsD) + ". Use as setas do teclado para puxar."); Pegar();
            }

            Grid Camada(Lado2 l, string tinta)
            {
                var g = new Grid(); g.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = P("#161618") }); g.Children.Add(new Border { CornerRadius = new CornerRadius(14) }); g.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = P(tinta) });
                bool dep = ReferenceEquals(l, depois); var v = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; v.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(dep ? 0x1F : 0x59), 0x0D, 0x0D, 0x0F), 0)); v.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(dep ? 0x33 : 0x66), 0x0D, 0x0D, 0x0F), 0.55)); v.GradientStops.Add(new GradientStop(Color.FromArgb(0xE6, 0x0D, 0x0D, 0x0F), 1)); v.Freeze(); g.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = v });
                if (l.Voo == null) return g; l.Area = new Path { Fill = Descendo(dep ? "#73FF7A1A" : "#40FFFFFF"), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left }; l.Linha = new Path { Stroke = P(dep ? "#FF9A4D" : "#D2D2D7"), StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left };
                g.Children.Add(l.Area); g.Children.Add(l.Linha); return g;
            }
            void Pintar(Grid camada, BitmapSource b, bool veio) { var i = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }; ((Border)camada.Children[1]).Background = i; if (veio && t.Animado) i.BeginAnimation(Brush.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.45))); }
            void Bloco(Grid camada, Lado2 l, bool dep, double low, double low01)
            {
                l.Esc = new ScaleTransform(1, 1); l.Vai = new TranslateTransform(); var g = l.Bloco = new Grid { Width = LADO, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, l.Voo == null ? 0 : 46), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TransformGroup { Children = { l.Esc, l.Vai } }, IsHitTestVisible = false };
                var som = new RadialGradientBrush(); som.GradientStops.Add(new GradientStop(Color.FromArgb(0xB8, 0x0A, 0x0A, 0x0C), 0)); som.GradientStops.Add(new GradientStop(Color.FromArgb(0x80, 0x0A, 0x0A, 0x0C), 0.55)); som.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0x0A, 0x0A, 0x0C), 1)); som.Freeze(); g.Children.Add(new Ellipse { Margin = new Thickness(-60, -54, -60, -54), Fill = som });
                var s = new StackPanel(); l.Numero = T(N0(l.Fps), 92, "#F4F4F5", true); l.Numero.FontWeight = FontWeights.Bold; l.Numero.LineHeight = 96; l.Numero.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; l.Numero.HorizontalAlignment = HorizontalAlignment.Center; if (dep) l.Numero.Foreground = (Brush)t.Raiz.FindResource("TextoLaranja"); s.Children.Add(l.Numero);
                var n = T("FPS médio", 15, "#EBEBEC", true); n.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(n); var q = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
                foreach (var x in new[] { new KeyValuePair<string, double>("1% low", low), new KeyValuePair<string, double>("0,1% low", low01) }.Where(x => !double.IsNaN(x.Value)))
                { var c = new StackPanel { Margin = new Thickness(18, 0, 18, 0) }; var v = T(N0(x.Value), 26, dep ? "#FFB27A" : "#EBEBEC", true); v.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(v); var e = T(x.Key, 12.5, "#C8C8CE"); e.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(e); q.Children.Add(c); }
                s.Children.Add(q); g.Children.Add(s); camada.Children.Add(g);
            }
            // o ponto em cima da curva, com o FPS daquele instante do voo
            void Marca(Lado2 l, string cor, string fundo, bool direita)
            {
                l.PontoEm = new TranslateTransform(); l.FalaEm = new TranslateTransform(); l.Ponto = new Ellipse { Width = 11, Height = 11, Fill = P(cor), Stroke = Brushes.White, StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransform = l.PontoEm, IsHitTestVisible = false }; l.FalaTexto = T("", 12.5, cor, true); l.FalaTexto.HorizontalAlignment = HorizontalAlignment.Center;
                l.Fala = new Border { Width = 70, Height = 24, CornerRadius = new CornerRadius(12), Background = P(fundo), BorderBrush = P("#33FFFFFF"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransform = l.FalaEm, IsHitTestVisible = false, Child = l.FalaTexto }; l.FalaTexto.VerticalAlignment = VerticalAlignment.Center; Caixa.Children.Add(l.Fala); Caixa.Children.Add(l.Ponto);
            }
            // o nome de cada lado também é um botão: abre aquele lado inteiro
            void Selo(Lado2 l, string nome, double vai, HorizontalAlignment onde2)
            {
                var b = new Button { Style = (Style)t.Raiz.FindResource("Escuro"), Content = nome, Height = 34, Padding = new Thickness(16, 0, 16, 0), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(18), HorizontalAlignment = onde2, VerticalAlignment = VerticalAlignment.Top, Focusable = false, IsHitTestVisible = !fixa };
                if (vai == 0) { b.Background = P("#E6D9560A"); b.Foreground = Brushes.White; } else b.Background = P("#E61A1A1D"); b.Click += (s, e) => { e.Handled = true; Mexeu(); Levar(Math.Abs(onde.Parte - vai) < 0.02 ? 0.5 : vai, 0.55); }; l.Selo = b; Caixa.Children.Add(b);
            }

            void Curvas()
            {
                if (antes.Voo == null || L < 10) return; foreach (var l in new[] { antes, depois }) { l.Area.Data = Risco(l.Voo, L, altoVoo, topo, true); l.Linha.Data = Risco(l.Voo, L, altoVoo, topo, false); foreach (var p in new[] { l.Area, l.Linha }) { p.Width = L; p.Height = altoVoo; } }
            }
            void Acertar()
            {
                if (L < 10) return; double x = onde.Parte * L; corte.Rect = new Rect(0, 0, Math.Max(0, x), A); alcaX.X = x - PEGA / 2; bolaEm = Entre(x, 40, L - 40); dentro.X = bolaEm - x; risco.Opacity = Entre((Math.Min(x, L - x) - 4) / 26, 0, 1); double b = bandeira.ActualWidth; bandeiraX.X = Entre(x - b / 2, 18, Math.Max(18, L - b - 18)); Por(antes, x / 2, x); Por(depois, (x + L) / 2, L - x);
                if (antes.Voo == null) return; double p = Entre(onde.Parte, 0, 1); Seguir(antes, x, p, -1); Seguir(depois, x, p, 1);
            }
            void Por(Lado2 l, double meio, double larg)
            {
                double m = L / 2, z = larg < m ? 0.55 + 0.45 * Entre((larg - 150) / (m - 150), 0, 1) : 1 + 0.26 * (larg - m) / m; l.Esc.ScaleX = l.Esc.ScaleY = z * (fixa ? 1.12 : Entre(m / 440, 0.8, 1)); l.Vai.X = meio - LADO / 2; l.Bloco.Opacity = Entre((larg - 160) / 120, 0, 1);
                double o = Entre((larg - 130) / 60, 0, 1); l.Selo.Opacity = o; l.Selo.IsHitTestVisible = !fixa && o > 0.5;
            }
            void Seguir(Lado2 l, double x, double p, int lado)
            {
                double f = NoVoo(l.Voo, p), y = A - altoVoo * f / topo, cabe = lado < 0 ? x : L - x, o = Entre((cabe - 90) / 40, 0, 1); l.PontoEm.X = x - 5.5; l.PontoEm.Y = y - 5.5; l.Ponto.Opacity = risco.Opacity; l.FalaEm.X = lado < 0 ? x - 84 : x + 14; l.FalaEm.Y = Entre(y - 12, 0, A - 30); l.Fala.Opacity = o; string s = N0(f) + " FPS"; if (l.FalaTexto.Text != s) l.FalaTexto.Text = s;
            }

            // ---- puxar: com o mouse, clicando num ponto da foto ou com as setas do teclado
            void Pegar()
            {
                bool pegou = false; double folga = 0; Action<double> tam = z => { t.Animar(botao, ScaleTransform.ScaleXProperty, z, 0.18); t.Animar(botao, ScaleTransform.ScaleYProperty, z, 0.18); };
                Caixa.MouseEnter += (s, e) => { if (!pegou) tam(1.1); }; Caixa.MouseLeave += (s, e) => { if (!pegou) tam(1); };
                Caixa.MouseLeftButtonDown += (s, e) => { double x = e.GetPosition(Caixa).X, a = onde.Parte * L; Caixa.Focus(); Mexeu(); pegou = Caixa.CaptureMouse(); tam(0.94); if (Math.Abs(x - bolaEm) <= PEGA / 2) folga = a - x; else { folga = 0; Levar(Entre(x / L, 0, 1), 0.22); } e.Handled = true; };
                Caixa.MouseMove += (s, e) => { if (!pegou) return; double p = Entre((e.GetPosition(Caixa).X + folga) / L, 0, 1); if (Math.Abs(p - onde.Parte) * L < 0.3) return; Soltar(p); };
                Action solta = () => { if (!pegou) return; pegou = false; Caixa.ReleaseMouseCapture(); tam(Caixa.IsMouseOver ? 1.1 : 1); double p = onde.Parte; if (p > 0 && p < 0.07) Levar(0, 0.2); else if (p > 0.93 && p < 1) Levar(1, 0.2); };
                Caixa.MouseLeftButtonUp += (s, e) => solta(); Caixa.LostMouseCapture += (s, e) => solta();
                Caixa.PreviewKeyDown += (s, e) => { double p = onde.Parte; if (e.Key == Key.Left) p -= 0.06; else if (e.Key == Key.Right) p += 0.06; else if (e.Key == Key.Home) p = 0; else if (e.Key == Key.End) p = 1; else return; e.Handled = true; Mexeu(); Levar(Entre(p, 0, 1), 0.2); };
            }
            void Mexeu() { if (Espera) return; Puxou = true; if (rodando) Parar(); Pulsar(false); }
            void Soltar(double p) { onde.BeginAnimation(Puxada.ParteProperty, null); onde.SetValue(Puxada.ParteProperty, p); }
            public void Levar(double p, double s)
            {
                if (!t.Animado || s <= 0) { Soltar(p); return; } var a = new DoubleAnimation(onde.Parte, p, Dur(s)) { EasingFunction = SAI }; onde.BeginAnimation(Puxada.ParteProperty, a);
            }

            // ---- a entrada: mostra o ANTES inteiro, corre até o DEPOIS e para no meio
            bool rodando; int vez;
            public void Entrar()
            {
                Espera = false; if (!t.Mexe) { Parar(); return; } rodando = true; int minha = ++vez; const double F = 4.6; var a = new DoubleAnimationUsingKeyFrames { Duration = Dur(F) }; Func<double, KeyTime> em = s => KeyTime.FromTimeSpan(TimeSpan.FromSeconds(s)); var vai = new CubicEase { EasingMode = EasingMode.EaseInOut };
                a.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, em(0))); a.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, em(1.3))); a.KeyFrames.Add(new EasingDoubleKeyFrame(0, em(2.6), vai)); a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, em(3.5))); a.KeyFrames.Add(new EasingDoubleKeyFrame(0.5, em(F), vai)); a.Completed += (s, e) => { if (rodando && minha == vez) { Parar(); Pulsar(true); } };
                antes.Numero.Text = depois.Numero.Text = "0"; onde.BeginAnimation(Puxada.ParteProperty, a); t.Quadros("cortina", F, p => { double s = p * F; Conta(antes, (s - 0.1) / 1.1); Conta(depois, (s - 1.6) / 1.4); });
            }
            void Conta(Lado2 l, double p) { string x = N0(l.Fps * (1 - Math.Pow(1 - Entre(p, 0, 1), 4))); if (l.Numero.Text != x) l.Numero.Text = x; }
            public void Parar() { double p = rodando ? Puxou ? onde.Parte : 0.5 : onde.Parte; rodando = false; t.Quadros("cortina", 0, null); Soltar(p); Conta(antes, 1); Conta(depois, 1); }
            // o anel em volta do botão chama para puxar, até a pessoa puxar a primeira vez
            public void Pulsar(bool sim)
            {
                if (!sim || Puxou || rodando) { onda.BeginAnimation(UIElement.OpacityProperty, null); onda.Opacity = 0; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) ondaZ.BeginAnimation(p, null); return; }
                Func<double, double, DoubleAnimation> seis = (de, para) => { var a = t.Volta(de, para, 1.6, false, 60); a.RepeatBehavior = new RepeatBehavior(6); return a; }; // seis vezes e para: a tela parada não gasta placa
                onda.BeginAnimation(UIElement.OpacityProperty, seis(0.9, 0)); foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) ondaZ.BeginAnimation(p, seis(1, 1.75));
            }
        }

        Cortina cortina; string comparado; Laco lacoCortina;
        // entrar = acabou de medir: a comparação entra se mexendo
        public void Comparar(DadosFps d, bool entrar)
        {
            string chave = string.Join("|", new[] { d.FpsA, d.FpsD, d.LowA, d.LowD, d.Low01A, d.Low01D, d.LentoA, d.LentoD }.Select(v => v.ToString("R"))) + d.GanhoFps + (d.VooD == null ? 0 : d.VooD.Length);
            if (chave != comparado)
            {
                comparado = chave; if (cortina != null) { cortina.Parar(); cortina.Pulsar(false); } var g = Achar<Grid>("lugarComparar"); g.Children.Clear(); cortina = new Cortina(this, d, false); g.Children.Add(cortina.Caixa); Placar(d);
                Texto("resComo", d.VooA != null && d.VooD != null ? "Puxe a alça para os lados. A curva é o FPS em cada momento do voo, no mesmo caminho nos dois testes." : "Puxe a alça para os lados para comparar.");
                if (lacoCortina == null) lacos.Add(lacoCortina = new Laco { Pagina = "resultados", Comecar = () => { if (cortina.Espera) { cortina.Entrar(); foreach (var a in barras) a(true); } else cortina.Pulsar(true); }, Parar = () => { cortina.Parar(); cortina.Pulsar(false); } });
            }
            if (!entrar) { Acertar(); return; } cortina.Puxou = false; cortina.Espera = Animado; if (lacoCortina.Rodando) lacoCortina.Comecar(); else Acertar(); // com o app atrás de outra janela, a entrada espera a pessoa olhar
        }
        public void Puxar(double parte) { if (cortina != null) cortina.Levar(parte, 0); } // para a foto de conferência

        // embaixo: cada medida com as duas barras
        readonly List<Action<bool>> barras = new List<Action<bool>>();
        void Placar(DadosFps d)
        {
            var u = Achar<System.Windows.Controls.Primitives.UniformGrid>("resPlacar"); u.Children.Clear(); barras.Clear();
            var l = new[] { new { n = "FPS médio", e = d.No == "no CS2" ? "no voo inteiro" : "no teste inteiro", a = d.FpsA, d = d.FpsD, g = d.GanhoFps, f = "F0" }, new { n = "1% low", e = "nas quedas", a = d.LowA, d = d.LowD, g = d.GanhoLow, f = "F0" }, new { n = "0,1% low", e = "nas travadas", a = d.Low01A, d = d.Low01D, g = d.GanhoLow01, f = "F0" }, new { n = "Quadros lentos", e = "em milissegundos", a = d.LentoA, d = d.LentoD, g = d.GanhoLento, f = "F1" } }.Where(x => !double.IsNaN(x.a) && !double.IsNaN(x.d)).ToList(); u.Columns = Math.Max(1, l.Count); int i = 0;
            foreach (var x in l)
            {
                bool igual = x.g == "" || x.g.StartsWith("≈") || x.g == "+0.0%" || x.g == "-0.0%", sobe = !igual && x.g.StartsWith("+"); var cx = new Border { CornerRadius = new CornerRadius(12), Background = P("#161618"), BorderBrush = P("#1FFFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(18, 14, 18, 15), Margin = new Thickness(i == 0 ? 0 : 6, 0, i == l.Count - 1 ? 0 : 6, 0) }; var s = new StackPanel(); cx.Child = s;
                var c = new DockPanel(); var selo = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 2, 9, 3), VerticalAlignment = VerticalAlignment.Center, Background = P(igual ? "#1FFFFFFF" : sobe ? "#244AD080" : "#24F05C5C"), Child = T(igual ? "igual" : x.f == "F1" ? Porcento(x.g).Substring(1) + (sobe ? " menos" : " mais") : Porcento(x.g), 12.5, igual ? "#C8C8CE" : sobe ? "#6BE49B" : "#FF8F8F", true) }; DockPanel.SetDock(selo, Dock.Right); c.Children.Add(selo);
                var no = new StackPanel(); no.Children.Add(T(x.n, 14, "#FFFFFF", true)); no.Children.Add(T(x.e, 12, "#8C8C92")); c.Children.Add(no); s.Children.Add(c); double m = Math.Max(x.a, x.d); if (m <= 0) m = 1;
                for (int k = 0; k < 2; k++)
                {
                    double v = k == 0 ? x.a : x.d; var g = new Grid { Height = 22, Margin = new Thickness(0, k == 0 ? 11 : 1, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) }); var z = new ScaleTransform(v / m, 1);
                    g.Children.Add(new Border { Height = 7, CornerRadius = new CornerRadius(3.5), Background = P("#14FFFFFF") }); g.Children.Add(new Border { Height = 7, CornerRadius = new CornerRadius(3.5), Background = k == 0 ? P("#8C8C92") : (Brush)Raiz.FindResource("TextoLaranja"), RenderTransform = z });
                    var n = T(v.ToString(x.f).Replace('.', ','), k == 0 ? 13.5 : 15, k == 0 ? "#C8C8CE" : "#FFA14D", true); n.HorizontalAlignment = HorizontalAlignment.Right; n.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(Em(n, 1)); s.Children.Add(g); int q = i, w = k; double ate = v / m;
                    barras.Add(sim => { if (Animado) z.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, ate, Dur(0.9)) { BeginTime = TimeSpan.FromSeconds(0.25 + 0.09 * q + 0.18 * w), EasingFunction = CHEGA, FillBehavior = FillBehavior.HoldEnd }); });
                }
                u.Children.Add(cx); i++;
            }
        }

        // ------------------------------------------------------------ o resultado do ANTES, que espera o Continuar
        public void MostrarAntes(DadosFps d, string titulo, string texto, string depois)
        {
            Texto("antesTitulo", titulo); Texto("antesTexto", texto); Texto("antesDepois", depois); Ir("antes"); Contar("antesFps", d.FpsA, null, 1.8); Contar("antesLow", d.LowA, null, 1.8); Contar("antesLow01", d.Low01A, null, 1.8); Contar("antesLento", d.LentoA, v => v.ToString("F1").Replace('.', ','), 1.8);
            Ver("antesTem01", !double.IsNaN(d.Low01A)); Ver("antesTemLento", !double.IsNaN(d.LentoA)); var g = Achar<Grid>("lugarVoo"); g.Children.Clear(); Ver("antesVoo", d.VooA != null);
            if (d.VooA != null)
            {
                const double L = 440, H = 104; double topo = d.VooA.Max() * 1.06, m = d.VooA.Average(); var tudo = new Grid { Width = L, Height = H }; for (int i = 1; i < 4; i++) tudo.Children.Add(new Rectangle { Height = 1, Fill = P("#12FFFFFF"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, H * i / 4, 0, 0) });
                var c = new Grid { Width = L, Height = H }; c.Children.Add(new Path { Data = Risco(d.VooA, L, H, topo, true), Fill = Descendo("#66FF7A1A") }); c.Children.Add(new Path { Data = Risco(d.VooA, L, H, topo, false), Stroke = P("#FF9A4D"), StrokeThickness = 2.4, StrokeLineJoin = PenLineJoin.Round }); var r = new RectangleGeometry(new Rect(0, -6, L, H + 12)); c.Clip = r; tudo.Children.Add(c); g.Children.Add(tudo);
                if (Mexe) r.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(new Rect(0, -6, 0, H + 12), new Rect(0, -6, L, H + 12), Dur(1.9)) { BeginTime = TimeSpan.FromSeconds(0.35), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
            }
            var b = Achar<Button>("btnSeguir"); Raiz.Dispatcher.BeginInvoke(new Action(() => { if (Pagina == "antes") b.Focus(); }), System.Windows.Threading.DispatcherPriority.Input);
        }
    }
}
