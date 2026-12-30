// A tela do app em WPF: carrega o visual.xaml, cuida das fotos, das animações, da troca de páginas, dos avisos e das perguntas.
// Não sabe nada de otimização: quem decide o que mostrar é o JanelaVisual.cs, e cada botão só devolve o nome do comando dele.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

namespace REIOtimizador
{
    // o que cada cartão com foto mostra (usado nos estilos do visual.xaml)
    public static class Dados
    {
        static DependencyProperty P(string nome, Type t, object v = null) { return DependencyProperty.RegisterAttached(nome, t, typeof(Dados), new FrameworkPropertyMetadata(v, (o, e) => { if (nome == "Titulo") System.Windows.Automation.AutomationProperties.SetName(o, e.NewValue as string ?? ""); })); } // o leitor de tela lê o nome do cartão
        public static readonly DependencyProperty FotoProperty = P("Foto", typeof(ImageSource)), TituloProperty = P("Titulo", typeof(string)), TextoProperty = P("Texto", typeof(string)),
            DetalheProperty = P("Detalhe", typeof(string)), SeloProperty = P("Selo", typeof(string)), GrupoProperty = P("Grupo", typeof(string)), AlturaProperty = P("Altura", typeof(double), 200.0), LuzProperty = P("Luz", typeof(Point), new Point(-500, -500)), SetaProperty = P("Seta", typeof(bool), false);
        public static Point GetLuz(DependencyObject o) { return (Point)o.GetValue(LuzProperty); } public static void SetLuz(DependencyObject o, Point v) { o.SetValue(LuzProperty, v); } // onde o mouse está dentro do botão
        public static bool GetSeta(DependencyObject o) { return (bool)o.GetValue(SetaProperty); } public static void SetSeta(DependencyObject o, bool v) { o.SetValue(SetaProperty, v); }
        public static ImageSource GetFoto(DependencyObject o) { return (ImageSource)o.GetValue(FotoProperty); } public static void SetFoto(DependencyObject o, ImageSource v) { o.SetValue(FotoProperty, v); }
        public static string GetTitulo(DependencyObject o) { return (string)o.GetValue(TituloProperty); } public static void SetTitulo(DependencyObject o, string v) { o.SetValue(TituloProperty, v); }
        public static string GetTexto(DependencyObject o) { return (string)o.GetValue(TextoProperty); } public static void SetTexto(DependencyObject o, string v) { o.SetValue(TextoProperty, v); }
        public static string GetDetalhe(DependencyObject o) { return (string)o.GetValue(DetalheProperty); } public static void SetDetalhe(DependencyObject o, string v) { o.SetValue(DetalheProperty, v); }
        public static string GetSelo(DependencyObject o) { return (string)o.GetValue(SeloProperty); } public static void SetSelo(DependencyObject o, string v) { o.SetValue(SeloProperty, v); }
        public static string GetGrupo(DependencyObject o) { return (string)o.GetValue(GrupoProperty); } public static void SetGrupo(DependencyObject o, string v) { o.SetValue(GrupoProperty, v); }
        public static double GetAltura(DependencyObject o) { return (double)o.GetValue(AlturaProperty); } public static void SetAltura(DependencyObject o, double v) { o.SetValue(AlturaProperty, v); }
    }

    public partial class Tela8
    {
        public readonly Grid Raiz;
        public Action<string> Comando = c => { }; // nome do botão clicado
        public Action<string> Mudou = p => { }; // página aberta
        public Action<bool> Arrastar = topo => { }; // a pessoa pegou a janela pela barra de cima (topo = pela borda, para esticar)
        public string Pagina { get; private set; }
        readonly bool leve; // placa sem aceleração para WPF: sem zoom lento nem brasas
        readonly Dictionary<string, BitmapImage> fotos = new Dictionary<string, BitmapImage>();
        readonly List<Laco> lacos = new List<Laco>();

        // passo a passo: ocupa a janela inteira, sem o menu
        static readonly HashSet<string> PASSOS = new HashSet<string> { "nivel", "imagem", "confirmar", "rodando", "reiniciar" };
        static readonly string[] MENU = { "inicio", "original", "registro", "ajustes", "quedas", "fino", "resultados", "limpeza", "clipes", "pros", "ranking", "noticias" };

        static readonly string[] ORDEM = { "inicio", "nivel", "imagem", "confirmar", "rodando", "reiniciar", "resultados" }; // para que lado a página nova entra

        public Tela8(bool simulacao, bool conferencia = false)
        {
            mesmaThread = conferencia;
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; // registra o endereço pack:// usado pela fonte e pelas fotos
            using (var s = Recurso("visual.xaml")) Raiz = (Grid)XamlReader.Load(s);
            leve = (RenderCapability.Tier >> 16) < 1;
            Raiz.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) => { var b = e.OriginalSource as ButtonBase; var c = b == null ? null : b.CommandParameter as string; if (c != null) { e.Handled = true; Comando(c); } }));
            Raiz.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((s, e) => { var b = e.OriginalSource as RadioButton; var c = b == null ? null : b.CommandParameter as string; if (c != null && c.Contains(":")) Comando(c); })); // escolha pelo leitor de tela não passa pelo clique
            Raiz.SizeChanged += (s, e) => Ajustar();
            Achar<ScrollViewer>("rolagem").SizeChanged += (s, e) => Esticar(); Achar<FrameworkElement>("p_inicio").SizeChanged += (s, e) => Esticar();
            try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"); b.DecodePixelWidth = 72; b.EndInit(); b.Freeze(); Achar<Image>("logo").Source = b; } catch { }
            Ver("simulacao", simulacao);
            var topo = Achar<Grid>("topo");
            topo.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2) { Comando("maximizar"); return; }
                Arrastar(e.GetPosition(topo).Y < 5);
            };
            topo.MouseMove += (s, e) => topo.Cursor = e.GetPosition(topo).Y < 5 && !Maximizada ? Cursors.SizeNS : null;
            MontarHeroi(); MontarVivos(); MontarEtapas(); MontarBrilhos(); MontarAurora(); MontarDicas(); SeguirMouse(Raiz);
        }
        public bool Maximizada;

        static Stream Recurso(string nome) { return Application.GetResourceStream(new Uri("pack://application:,,,/OtimizadorGabriel;component/" + nome)).Stream; }
        public T Achar<T>(string nome) where T : class { return Raiz.FindName(nome) as T; }
        public void Texto(string nome, string t) { var x = Achar<TextBlock>(nome); if (x != null && x.Text != (t ?? "")) x.Text = t ?? ""; }
        public void Ver(string nome, bool sim) { var x = Achar<UIElement>(nome); var v = sim ? Visibility.Visible : Visibility.Collapsed; if (x != null && x.Visibility != v) x.Visibility = v; }
        public void Pode(string nome, bool sim) { var x = Achar<UIElement>(nome); if (x != null) x.IsEnabled = sim; }
        public void Botao(string nome, string t) { var x = Achar<ContentControl>(nome); if (x != null && !Equals(x.Content, t)) x.Content = t; }

        // tudo cresce e encolhe junto com a janela, como num jogo: nada some em tela pequena nem fica perdido em tela grande
        double fator = 1;
        void Ajustar()
        {
            double w = Raiz.ActualWidth, h = Raiz.ActualHeight; if (w < 10 || h < 10) return;
            fator = Math.Max(0.78, Math.Min(1.9, Math.Min(w / 1280, h / 800)));
            var z = Achar<ScaleTransform>("zoom"); if (Math.Abs(z.ScaleX - fator) > 0.004) z.ScaleX = z.ScaleY = fator; if (foto < 0) Trocar(0); Cresceu();
            Raiz.Dispatcher.BeginInvoke(new Action(() => Fita(false)), DispatcherPriority.Loaded);
        }

        // no Início, a foto grande ocupa a altura que sobra (avisos e faixas mudam essa sobra)
        void Esticar()
        {
            if (Pagina == "pros") { double t = Math.Max(532, Achar<ScrollViewer>("rolagem").ActualHeight - 32); var g = Achar<Grid>("p_pros"); if (double.IsNaN(g.Height) || Math.Abs(g.Height - t) > 1) g.Height = t; return; }
            if (Pagina != "inicio") return;
            var h = Achar<Grid>("heroi"); double cabe = Achar<ScrollViewer>("rolagem").ActualHeight - (Achar<FrameworkElement>("p_inicio").DesiredSize.Height - h.Height);
            double a = Math.Max(312, Math.Min(480, Math.Floor(cabe))); if (Math.Abs(a - h.Height) > 1) h.Height = a;
        }

        // ------------------------------------------------------------ fotos
        // cada uma é aberta no tamanho em que aparece: inteira, uma foto ocuparia até 5 MB, e em dobro (na memória e na placa de vídeo)
        static readonly Dictionary<string, double> LARGURA = new Dictionary<string, double> { { "heroi", 1250 }, { "atalho", 290 }, { "nivel", 320 }, { "imagem", 400 }, { "limpa", 360 }, { "quedas", 640 }, { "fino", 640 }, { "pronto", 1080 }, { "reiniciar", 1450 }, { "rodando", 1450 }, { "vazio", 1100 } };
        double Escala { get { var s = PresentationSource.FromVisual(Raiz); double dpi = s == null || s.CompositionTarget == null ? 1 : s.CompositionTarget.TransformToDevice.M11; return fator * dpi * Math.Max(1, Raiz.ActualWidth / fator / 1280); } }
        int Caber(string nome, double largura) { double u = largura; if (u <= 0 && !LARGURA.TryGetValue(nome.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'), out u)) return 0; return (int)Math.Ceiling(u * Escala / 32) * 32; }
        static string Chave(string nome, double largura) { return largura > 0 ? nome + "@" + (int)largura : nome; }
        // largura = em quanto ela aparece, quando não é a de sempre
        public BitmapImage Imagem(string nome, double largura = 0) { BitmapImage b; string k = Chave(nome, largura); if (fotos.TryGetValue(k, out b)) return b; return fotos[k] = Ler(nome, Caber(nome, largura)); }
        static BitmapImage Ler(string nome, int largura)
        {
            try
            {
                using (var s = Recurso("fotos/" + nome + ".jpg"))
                {
                    if (largura > 0) { if (BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).PixelWidth <= largura) largura = 0; s.Position = 0; }
                    var b = new BitmapImage(); b.BeginInit(); b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; if (largura > 0) b.DecodePixelWidth = largura; b.EndInit(); b.Freeze(); return b;
                }
            }
            catch { return null; }
        }
        // abrir uma foto grande leva alguns centésimos: na thread da tela, isso é um engasgo no meio da animação
        void Pegar(string nome, Action<BitmapImage, bool> usar, double largura = 0)
        {
            BitmapImage b; string k = Chave(nome, largura); if (fotos.TryGetValue(k, out b) || mesmaThread) { usar(b ?? Imagem(nome, largura), false); return; }
            int px = Caber(nome, largura); System.Threading.ThreadPool.QueueUserWorkItem(o => { var x = Ler(nome, px); Raiz.Dispatcher.BeginInvoke(new Action(() => { if (!fotos.TryGetValue(k, out b) || b == null) fotos[k] = b = x ?? Ler(nome, px); usar(b, true); }), DispatcherPriority.Background); });
        }
        public void SoltarFotos() { fotos.Clear(); daRede.Clear(); } // as que estão desenhadas continuam; as guardadas voltam a ser lidas quando precisar
        void Soltar(params string[] nomes) { foreach (var n in nomes) fotos.Remove(n); }
        // a janela cresceu: as fotos que estão na tela são abertas de novo, maiores, e as outras quando a página delas abrir
        double fotosEm; DispatcherTimer cresceu; readonly HashSet<string> velhas = new HashSet<string>();
        void Cresceu()
        {
            if (mesmaThread) return; double e = Escala; if (fotosEm == 0) { fotosEm = e; return; } if (e < fotosEm * 1.12) { if (cresceu != null) cresceu.Stop(); return; }
            if (cresceu == null) { cresceu = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; cresceu.Tick += (s, a) => { cresceu.Stop(); fotosEm = Escala; fotos.Clear(); foreach (var d in new[] { "atalho1", "atalho2", "atalho3", "atalho4", "nivel0", "nivel1", "nivel2", "nivel3", "imagem0", "imagem1", "imagem2", "limpa1", "limpa2", "limpa3", "fotoResultado" }) velhas.Add(d); FotosDa(Pagina); int n = foto; if (n >= 0) Pegar(HEROI[n], (f, veio) => { var i = Atual.Background as ImageBrush; if (n == foto && i != null) i.ImageSource = f; }); }; }
            cresceu.Stop(); cresceu.Start();
        }
        // as da próxima página vêm antes de a pessoa chegar nela
        static readonly Dictionary<string, string[]> DEPOIS = new Dictionary<string, string[]> { { "inicio", new[] { "nivel1", "nivel2", "nivel3", "nivel4" } }, { "nivel", new[] { "imagem1", "imagem2", "imagem3" } }, { "imagem", new[] { "heroi1" } }, { "confirmar", new[] { "rodando" } }, { "rodando", new[] { "heroi5", "reiniciar" } } };
        void Adiantar(string p) { string[] l; if (!mesmaThread && DEPOIS.TryGetValue(p, out l)) foreach (var n in l) if (!fotos.ContainsKey(n)) Pegar(n, (b, veio) => { }); }
        void Foto(string onde, string nome, bool fundo = false, bool topo = false)
        {
            var b = Achar<Border>(onde); if (b == null) return; if (b.Background != null) { if (velhas.Remove(onde)) Pegar(nome, (f, veio) => { var a = b.Background as ImageBrush; if (a != null) a.ImageSource = f; }); return; }
            Pegar(nome, (f, veio) => { if (b.Background != null) return; var i = new ImageBrush(f) { Stretch = Stretch.UniformToFill, AlignmentY = topo ? AlignmentY.Top : AlignmentY.Center, RelativeTransform = new ScaleTransform(1, 1, 0.5, 0.5) }; b.Background = i; if (veio && Animado) i.BeginAnimation(Brush.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.45))); });
        }
        void FotosDa(string p)
        {
            if (p == "inicio") for (int i = 1; i <= 4; i++) Cartao("atalho" + i, "atalho" + i);
            else if (p == "nivel") for (int i = 0; i < 4; i++) Cartao("nivel" + i, "nivel" + (i + 1));
            else if (p == "imagem") for (int i = 0; i < 3; i++) Cartao("imagem" + i, "imagem" + (i + 1));
            else if (p == "limpeza") for (int i = 1; i <= 3; i++) Cartao("limpa" + i, "limpa" + i);
            else if (p == "reiniciar") QuadroReinicio(); else if (p == "clipes") QuadroClipes();
            else if (p == "quedas") QuadroQuedas(); else if (p == "fino") QuadroFino();
            else if (p == "resultados") Foto("fotoResultado", "pronto", false, true); else if (p == "rodando") Foto("fotoRodando", "rodando", true);
        }
        void Cartao(string nome, string foto) { var c = Achar<DependencyObject>(nome); if (c != null && (Dados.GetFoto(c) == null | velhas.Remove(nome))) Pegar(foto, (f, veio) => Dados.SetFoto(c, f)); }

        // ------------------------------------------------------------ páginas
        public void Ir(string p)
        {
            if (p == Pagina) return;
            var de = Pagina == null ? null : Achar<FrameworkElement>("p_" + Pagina); var para = Achar<FrameworkElement>("p_" + p); if (para == null) return;
            string era = Pagina; Pagina = p; Mudou(p); Animar(Achar<Canvas>("aurora"), UIElement.OpacityProperty, p == "rodando" ? 0 : 1, 0.6); FotosDa(p); if (p == "pros") Esticar();
            if (de != null) { de.Visibility = Visibility.Collapsed; foreach (var x in Partes(de)) Parado(x); } if (era == "rodando") LimparFundo();
            para.Visibility = Visibility.Visible; Achar<ScrollViewer>("rolagem").ScrollToTop();
            foreach (var m in MENU) { var r = Achar<RadioButton>("m_" + m); if (r != null) r.IsChecked = m == p; }
            Achar<RadioButton>("m_nivel").IsChecked = false;
            Largo(PASSOS.Contains(p)); Fita(true); Entrar(para, PASSOS.Contains(p) && era != null ? Math.Sign(Array.IndexOf(ORDEM, p) - Array.IndexOf(ORDEM, era)) : 0); Acertar(); Raiz.Dispatcher.BeginInvoke(new Action(() => Adiantar(p)), DispatcherPriority.ApplicationIdle);
        }

        // o menu sai para a esquerda no passo a passo e volta no fim
        bool largo;
        public void Largo(bool sim)
        {
            Ver("cabPassos", sim); if (sim == largo) return; largo = sim;
            Raiz.Background = new SolidColorBrush(sim ? Color.FromRgb(0x11, 0x11, 0x13) : Color.FromRgb(0x1C, 0x1C, 0x1F));
            Achar<Border>("painel").CornerRadius = new CornerRadius(sim ? 0 : 12, 0, 0, 0); Achar<Border>("painel").BorderThickness = new Thickness(sim ? 0 : 1, sim ? 0 : 1, 0, 0);
            Achar<Canvas>("lateral").Width = sim ? 0 : 232; Animar(Achar<TranslateTransform>("menuX"), TranslateTransform.XProperty, sim ? -240 : 0, 0.42); // a largura muda de uma vez e só o desenho do menu desliza: mudar a largura a cada quadro refazia a página inteira
        }

        // a barrinha laranja desliza até o item aberto
        void Fita(bool desliza)
        {
            var f = Achar<Border>("fita"); var r = Pagina == null ? null : Achar<RadioButton>("m_" + Pagina); bool item = r != null && r.Style == Raiz.FindResource("ItemMenu");
            if (!item) { Animar(f, UIElement.OpacityProperty, 0, 0.15); return; }
            double y; try { y = r.TranslatePoint(new Point(0, (r.ActualHeight - 24) / 2), Achar<Grid>("menu")).Y; } catch { return; }
            var t = Achar<TranslateTransform>("fitaY"); if (f.Opacity < 0.05 || !desliza) { t.BeginAnimation(TranslateTransform.YProperty, null); t.Y = y; } else Animar(t, TranslateTransform.YProperty, y, 0.28);
            Animar(f, UIElement.OpacityProperty, 1, 0.2);
        }

        // cada parte da página (Uid e1, e2…) entra subindo, uma depois da outra
        static IEnumerable<FrameworkElement> Partes(DependencyObject de)
        {
            foreach (var o in LogicalTreeHelper.GetChildren(de))
            {
                var d = o as DependencyObject; if (d == null) continue; var fe = d as FrameworkElement;
                if (fe != null && fe.Uid.Length > 1 && fe.Uid[0] == 'e') yield return fe;
                foreach (var x in Partes(d)) yield return x;
            }
        }
        static void Parado(FrameworkElement x) { x.BeginAnimation(UIElement.OpacityProperty, null); x.Opacity = 1; x.RenderTransform = Transform.Identity; }
        void Entrar(FrameworkElement p, int lado = 0)
        {
            foreach (var x in Partes(p))
            {
                if (!Animado) { Parado(x); continue; }
                int n; int.TryParse(x.Uid.Substring(1), out n); var espera = TimeSpan.FromMilliseconds(65 * (n - 1)); var fe = x; double dx = 70 * lado, dy = lado == 0 ? 22 : 0; var t = new TranslateTransform(dx, dy); var z = new ScaleTransform(0.975, 0.975); var g = new TransformGroup { Children = { z, t } }; x.RenderTransformOrigin = new Point(0.5, 0.5); x.RenderTransform = g;
                var o = new DoubleAnimation(0, 1, Dur(0.42)) { BeginTime = espera, EasingFunction = SAI, FillBehavior = FillBehavior.HoldEnd }; x.Opacity = 0; Func<double, DoubleAnimation> ate = de => new DoubleAnimation(de, de == 0.975 ? 1 : 0, Dur(0.62)) { BeginTime = espera, EasingFunction = CHEGA };
                var fim = ate(0.975); fim.Completed += (s, e) => { if (ReferenceEquals(fe.RenderTransform, g)) Parado(fe); }; // solta a animação: parada, ela ainda ocuparia memória da placa
                x.BeginAnimation(UIElement.OpacityProperty, o); if (dx != 0) t.BeginAnimation(TranslateTransform.XProperty, ate(dx)); if (dy != 0) t.BeginAnimation(TranslateTransform.YProperty, ate(dy)); z.BeginAnimation(ScaleTransform.ScaleXProperty, fim); z.BeginAnimation(ScaleTransform.ScaleYProperty, ate(0.975));
            }
        }

        // bolinhas do passo a passo
        public void Passos(int n, int total, string titulo, bool volta)
        {
            var b = Achar<StackPanel>("bolinhas");
            if (b.Children.Count != total) { b.Children.Clear(); for (int i = 0; i < total; i++) b.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Margin = new Thickness(6, 0, 6, 0) }); }
            // a de agora é comprida e as que passaram continuam acesas
            for (int i = 0; i < total; i++)
            {
                var x = (Border)b.Children[i]; int q = i < n - 1 ? 1 : i == n - 1 ? 2 : 0; if (Equals(x.Tag, q)) continue; bool novo = x.Tag == null; x.Tag = q; x.Background = q == 0 ? P("#2A2A2D") : q == 1 ? P("#C4560E") : (Brush)Raiz.FindResource("TextoLaranja");
                if (novo) x.Width = q == 2 ? 30 : 10; else Animar(x, FrameworkElement.WidthProperty, q == 2 ? 30 : 10, 0.45);
            }
            Texto("contaPassos", n + " / " + total); Texto("tituloPassos", titulo); var v = Achar<Button>("btnVoltarPasso"); v.IsHitTestVisible = v.Focusable = volta; v.Tag = volta ? Raiz.FindResource("i_esq") : null;
        }

        // ------------------------------------------------------------ animações
        static readonly IEasingFunction SAI = new CubicEase { EasingMode = EasingMode.EaseOut }, CHEGA = new QuinticEase { EasingMode = EasingMode.EaseOut };
        static Duration Dur(double s) { return new Duration(TimeSpan.FromSeconds(s)); }
        bool ligadas = true, olhando = true, medindo; bool Mexe { get { return ligadas && olhando && !medindo; } } // medindo = o app está medindo o processador e a placa: a animação mudaria o resultado (placa 7,5% menor, medido em 29/12)
        public bool Animado { get { return ligadas; } }
        // param quando a pessoa sai do app, com ele minimizado e enquanto ele mede: não podem mexer no resultado nem gastar placa durante o jogo
        public void Animacoes(bool? ligar = null, bool? olha = null, bool? mede = null) { ligadas = ligar ?? ligadas; olhando = olha ?? olhando; medindo = mede ?? medindo; Acertar(); }
        void Animar(IAnimatable o, DependencyProperty p, double para, double s)
        {
            if (!Animado) { o.BeginAnimation(p, null); ((DependencyObject)o).SetValue(p, para); return; }
            o.BeginAnimation(p, new DoubleAnimation(para, Dur(s)) { EasingFunction = SAI });
        }

        // animação que se repete enquanto a página dela está aberta
        class Laco { public string Pagina; public Action Comecar, Parar; public bool Rodando; } // página "*" = todas
        void Acertar()
        {
            foreach (var l in lacos)
            {
                bool deve = Mexe && (l.Pagina == Pagina || l.Pagina == "*"); if (deve == l.Rodando) continue;
                l.Rodando = deve; if (deve) l.Comecar(); else l.Parar();
            }
            bool roda = ligadas && olhando && Pagina == "rodando"; hud.Ligar(roda, leve ? 30 : (int?)null); hud.Calar(medindo); if (fagulhas != null) fagulhas.Ligar(roda && !medindo);
        }
        // sem limite, a animação acompanha o monitor; placa fraca fica em 30 por segundo
        void Cadencia(Timeline a, int? max = null) { int? q = leve ? 30 : max; if (q != null) Timeline.SetDesiredFrameRate(a, q); }
        DoubleAnimation Volta(double de, double para, double s, bool vaiEvolta, int fps)
        {
            var a = new DoubleAnimation(de, para, Dur(s)) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = vaiEvolta }; Cadencia(a, fps < 60 ? fps : (int?)null);
            if (vaiEvolta) a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }; return a;
        }
        // duas luzes fracas passeando atrás das páginas
        void MontarAurora()
        {
            if (leve) return; var tela = Achar<Canvas>("aurora"); var l = new List<Action<bool>>();
            foreach (var d in new[] { new { cor = Color.FromRgb(0xFF, 0x6A, 0x10), a = (byte)0x1C, x0 = 0.45, x1 = 0.95, y0 = -0.35, y1 = 0.15, s = 23.0 }, new { cor = Color.FromRgb(0xFF, 0xA0, 0x40), a = (byte)0x0E, x0 = -0.35, x1 = 0.2, y0 = 0.5, y1 = 0.95, s = 31.0 } })
            {
                var q = d; var b = new RadialGradientBrush(); b.GradientStops.Add(new GradientStop(Color.FromArgb(q.a, q.cor.R, q.cor.G, q.cor.B), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(q.a / 3), q.cor.R, q.cor.G, q.cor.B), 0.5)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, q.cor.R, q.cor.G, q.cor.B), 1)); b.Freeze();
                var e = new Ellipse { Width = 900, Height = 760, Fill = b }; var t = new TranslateTransform(q.x0 * 1280, q.y0 * 760); e.RenderTransform = t; tela.Children.Add(e);
                l.Add(sim => { t.BeginAnimation(TranslateTransform.XProperty, sim ? Volta(q.x0 * 1280, q.x1 * 1280 - 300, q.s, true, 15) : null); t.BeginAnimation(TranslateTransform.YProperty, sim ? Volta(q.y0 * 760, q.y1 * 760, q.s * 0.7, true, 15) : null); });
            }
            lacos.Add(new Laco { Pagina = "*", Comecar = () => l.ForEach(a => a(true)), Parar = () => l.ForEach(a => a(false)) });
        }

        // ------------------------------------------------------------ o que já terminou e as dicas
        public void LimparFeitos() { Achar<StackPanel>("feitos").Children.Clear(); Ver("feitos", true); }
        // a linha nova entra por cima e empurra as outras, que vão apagando
        public void Feito(string t, bool certo = true)
        {
            var c = Achar<StackPanel>("feitos"); while (c.Children.Count > 5) c.Children.RemoveAt(c.Children.Count - 1);
            var ic = new Path { Data = (Geometry)Raiz.FindResource(certo ? "i_certo" : "i_menos"), Fill = P(certo ? "#46C878" : "#7C7C82"), Stretch = Stretch.Uniform, Width = 16, Height = certo ? 16 : 3, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5) }; var tx = new TextBlock { Text = t, FontSize = 13.5, Foreground = P("#EBEBEC"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) };
            var l = new DockPanel { Height = 28 }; l.Children.Add(ic); l.Children.Add(tx); c.Children.Insert(0, l);
            for (int i = 1; i < c.Children.Count; i++) Animar(c.Children[i], UIElement.OpacityProperty, Math.Max(0.12, 0.72 - 0.17 * (i - 1)), 0.3);
            if (!Mexe) return;
            l.BeginAnimation(FrameworkElement.HeightProperty, new DoubleAnimation(0, 28, Dur(0.26)) { EasingFunction = SAI }); l.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.3)));
            var z = new ScaleTransform(0, 0); ic.RenderTransform = z; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) z.BeginAnimation(p, new DoubleAnimation(0.2, 1, Dur(0.45)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.9 } });
            var m = new TranslateTransform(); tx.RenderTransform = m; m.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-14, 0, Dur(0.4)) { EasingFunction = SAI });
        }
        // o que o app está fazendo agora: a frase nova entra por baixo. Só mudou o número (contagem)? troca sem animar
        string fraseAntes = ""; DateTime fraseQuando;
        public void Agora(string t)
        {
            var b = Achar<TextBlock>("rodaTexto"); if (b.Text == t) return; string so = System.Text.RegularExpressions.Regex.Replace(t, @"\d+", "#"); bool mudou = so != fraseAntes; fraseAntes = so; b.Text = t; if (!mudou || !Mexe) return;
            bool corrido = (DateTime.UtcNow - fraseQuando).TotalSeconds < 0.25; fraseQuando = DateTime.UtcNow; if (corrido) return;
            var m = new TranslateTransform(); b.RenderTransform = m; b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.28))); m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, Dur(0.34)) { EasingFunction = SAI });
        }
        // a faixa do cadeado enche enquanto a pessoa segura Esc
        bool segurando;
        public void Segurar(int falta) { if (falta > 0 == segurando) return; segurando = falta > 0; var z = Achar<ScaleTransform>("escParte"); if (Animado) z.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(segurando ? 1 : 0, Dur(segurando ? falta : 0.25))); else z.ScaleX = segurando ? 1 : 0; }
        const double DICA = 9; static readonly string[] FOTO_DICA = { "atalho4", "nivel1", "nivel3", "atalho2", "imagem2", "atalho1", "nivel4", "atalho3", "imagem3", "nivel2", "imagem1" }, FUNDO_DICA = { "heroi5", "reiniciar", "heroi1", "heroi4" };
        public string[][] Dicas; DispatcherTimer passa; int dica = -1; bool fundoB;
        void MontarDicas()
        {
            passa = new DispatcherTimer { Interval = TimeSpan.FromSeconds(DICA) }; passa.Tick += (s, e) => { if (Pagina != "rodando") passa.Stop(); else if ((olhando || !ligadas) && !medindo) ProximaDica(); };
            lacos.Add(new Laco { Pagina = "rodando", Comecar = () => { if (dica < 0) return; Correr(); if (passa.IsEnabled) { passa.Stop(); passa.Start(); } }, Parar = () => { Prender(Achar<Border>("dicaBarra").RenderTransform as ScaleTransform); Mover("fotoRodando", false); Mover("fotoRodandoB", false); } });
        }
        public void ComecarDicas() { if (Dicas == null || Dicas.Length == 0) { Ver("dica", false); return; } if (dica < 0) dica = new Random().Next(Dicas.Length); MostrarDica(); passa.Stop(); passa.Start(); }
        public void ProximaDica()
        {
            dica++; if (!Mexe) { MostrarDica(); return; }
            var d = Achar<Grid>("dicaDentro"); var m = new TranslateTransform(); d.RenderTransform = m; var some = new DoubleAnimation(0, Dur(0.22));
            some.Completed += (s, e) => { MostrarDica(); d.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, Dur(0.4)) { EasingFunction = SAI }); m.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(26, 0, Dur(0.45)) { EasingFunction = SAI }); };
            d.BeginAnimation(UIElement.OpacityProperty, some); m.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-26, Dur(0.22)));
        }
        void MostrarDica()
        {
            var d = Achar<Grid>("dicaDentro"); if (!Mexe) { d.BeginAnimation(UIElement.OpacityProperty, null); d.Opacity = 1; d.RenderTransform = Transform.Identity; }
            var t = Dicas[dica % Dicas.Length]; Texto("dicaTipo", t[0]); Texto("dicaTexto", t[1]); int qual = dica; Pegar(FOTO_DICA[dica % FOTO_DICA.Length], (f, veio) => { if (qual == dica) Achar<Border>("dicaFoto").Background = new ImageBrush(f) { Stretch = Stretch.UniformToFill }; });
            if (Mexe) { Correr(); if (dica % 2 == 1) { int de = dica; Pegar(FUNDO_DICA[(dica / 2) % FUNDO_DICA.Length], (f, veio) => { if (de == dica && olhando) TrocarFundo(f); }); } }
        }
        void Correr() { var b = Achar<Border>("dicaBarra"); var a = new DoubleAnimation(0, 1, Dur(DICA)); Cadencia(a); var z = b.RenderTransform as ScaleTransform; if (z == null || z.IsFrozen) b.RenderTransform = z = new ScaleTransform(0, 1); b.Width = 676; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); Mover(fundoB ? "fotoRodandoB" : "fotoRodando", true); }
        // a foto do fundo troca devagar e se aproxima aos poucos
        void TrocarFundo(ImageSource f)
        {
            fundoB = !fundoB; var entra = Achar<Border>(fundoB ? "fotoRodandoB" : "fotoRodando"); var sai = Achar<Border>(fundoB ? "fotoRodando" : "fotoRodandoB");
            entra.Background = new ImageBrush(f) { Stretch = Stretch.UniformToFill, RelativeTransform = new ScaleTransform(1, 1, 0.5, 0.5) };
            entra.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.75, Dur(1.4))); sai.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, Dur(1.4))); Mover(fundoB ? "fotoRodandoB" : "fotoRodando", true);
        }
        void LimparFundo() { foreach (var n in new[] { "fotoRodando", "fotoRodandoB" }) { var b = Achar<Border>(n); b.BeginAnimation(UIElement.OpacityProperty, null); b.Background = null; } fundoB = false; Soltar("rodando", "heroi1", "heroi4", "heroi5"); }
        // para no ponto em que está: voltar ao começo daria um pulo na tela
        static void Prender(ScaleTransform z) { if (z == null || z.IsFrozen || !z.HasAnimatedProperties) return; double x = z.ScaleX, y = z.ScaleY; z.BeginAnimation(ScaleTransform.ScaleXProperty, null); z.BeginAnimation(ScaleTransform.ScaleYProperty, null); z.ScaleX = x; z.ScaleY = y; }
        void Mover(string nome, bool sim)
        {
            var b = Achar<Border>(nome).Background as ImageBrush; var z = b == null || b.IsFrozen ? null : b.RelativeTransform as ScaleTransform; if (z == null || z.IsFrozen) return;
            if (!sim || leve) { Prender(z); return; }
            if (z.HasAnimatedProperties) return; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) { double de = Math.Max(1, z.ScaleX); var a = new DoubleAnimation(de, 1.12, Dur(Math.Max(1, 24 * (1.12 - de) / 0.12))); Cadencia(a, 60); z.BeginAnimation(p, a); }
        }

        // ------------------------------------------------------------ destaque do Início: fotos que se revezam, zoom lento, brasas
        static readonly string[] HEROI = { "heroi1", "heroi2", "heroi3", "heroi4", "heroi5" };
        int foto = -1; bool noA; DispatcherTimer troca; readonly List<Action> brasas = new List<Action>();
        void MontarHeroi()
        {
            var pontos = Achar<StackPanel>("pontosFoto");
            for (int i = 0; i < HEROI.Length; i++)
            {
                int n = i; var r = new Border { Width = 18, Height = 3, CornerRadius = new CornerRadius(1.5), Background = Brushes.White, Opacity = 0.25 }; var alvo = new Border { Background = Brushes.Transparent, Padding = new Thickness(0, 8, 6, 8), Child = r, Cursor = Cursors.Hand };
                alvo.MouseLeftButtonDown += (s, e) => { Trocar(n); if (troca != null) { troca.Stop(); troca.Start(); } }; pontos.Children.Add(alvo);
            }
            troca = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) }; troca.Tick += (s, e) => Trocar((foto + 1) % HEROI.Length);
            var heroi = Achar<Grid>("heroi"); // a foto acompanha o mouse de leve
            heroi.MouseMove += (s, e) => { if (leve || !Animado) return; var p = e.GetPosition(heroi); Mexer((p.X / heroi.ActualWidth - 0.5) * -0.016, (p.Y / heroi.ActualHeight - 0.5) * -0.03); };
            heroi.MouseLeave += (s, e) => Mexer(0, 0);
            var tela = Achar<Canvas>("brasas"); var sorte = new Random(7);
            for (int i = 0; i < 22; i++)
            {
                double t = 1.5 + sorte.NextDouble() * 2.5, x = 380 + sorte.NextDouble() * 640, dura = 5 + sorte.NextDouble() * 6, atraso = sorte.NextDouble() * 8, lado = -40 + sorte.NextDouble() * 110;
                var e = new Ellipse { Width = t, Height = t, Fill = new SolidColorBrush(Color.FromRgb(0xFF, (byte)(120 + sorte.Next(90)), 60)), Opacity = 0 }; var an = new TranslateTransform(x, 320); e.RenderTransform = an; tela.Children.Add(e);
                brasas.Add(() =>
                {
                    var sobe = new DoubleAnimation(320, 20 + 90 * (t - 1.5), Dur(dura)) { BeginTime = TimeSpan.FromSeconds(atraso), RepeatBehavior = RepeatBehavior.Forever }; var vai = new DoubleAnimation(x, x + lado, Dur(dura)) { BeginTime = sobe.BeginTime, RepeatBehavior = RepeatBehavior.Forever };
                    var some = new DoubleAnimationUsingKeyFrames { BeginTime = sobe.BeginTime, Duration = Dur(dura), RepeatBehavior = RepeatBehavior.Forever }; some.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0))); some.KeyFrames.Add(new LinearDoubleKeyFrame(0.85, KeyTime.FromPercent(0.2))); some.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
                    foreach (var q in new Timeline[] { sobe, vai, some }) Cadencia(q, 60); // lentas: acima de 60 por segundo ninguém vê diferença e o processador trabalha três vezes mais
                    an.BeginAnimation(TranslateTransform.YProperty, sobe); an.BeginAnimation(TranslateTransform.XProperty, vai); e.BeginAnimation(UIElement.OpacityProperty, some);
                });
            }
            lacos.Add(new Laco { Pagina = "inicio", Comecar = () => { troca.Start(); if (leve) return; Zoom(); foreach (var b in brasas) b(); },
                Parar = () => { troca.Stop(); Zoom(true); foreach (Ellipse e in tela.Children) { e.BeginAnimation(UIElement.OpacityProperty, null); var a = (TranslateTransform)e.RenderTransform; a.BeginAnimation(TranslateTransform.XProperty, null); a.BeginAnimation(TranslateTransform.YProperty, null); } } });
        }
        Border Atual { get { return Achar<Border>(noA ? "fotoA" : "fotoB"); } }
        static T Parte<T>(Border b, int i) where T : Transform { return (T)((TransformGroup)((ImageBrush)b.Background).RelativeTransform).Children[i]; }
        void Trocar(int n)
        {
            if (n == foto) return; if (foto >= 0 && !mesmaThread && !fotos.ContainsKey(HEROI[n])) { Pegar(HEROI[n], (f, veio) => Trocar(n)); return; } var sai = foto < 0 ? null : Atual; foto = n; noA = !noA; var entra = Atual;
            entra.Background = new ImageBrush(Imagem(HEROI[n])) { Stretch = Stretch.UniformToFill, RelativeTransform = new TransformGroup { Children = { new ScaleTransform(1.05, 1.05, 0.5, 0.5), new TranslateTransform() } } };
            Panel.SetZIndex(entra, 0); if (sai == null) entra.Opacity = 1;
            else { Animar(entra, UIElement.OpacityProperty, 1, 1.1); if (!Animado) { Animar(sai, UIElement.OpacityProperty, 0, 0); sai.Background = null; } else { var some = new DoubleAnimation(0, Dur(1.1)) { EasingFunction = SAI }; some.Completed += (o, e) => { if (sai != Atual) sai.Background = null; }; sai.BeginAnimation(UIElement.OpacityProperty, some); } }
            foreach (var h in HEROI) if (h != HEROI[n]) fotos.Remove(h); // só a que está na tela fica aberta
            var pontos = Achar<StackPanel>("pontosFoto"); for (int i = 0; i < pontos.Children.Count; i++) { var r = ((Border)pontos.Children[i]).Child; Animar(r, UIElement.OpacityProperty, i == n ? 1 : 0.25, 0.4); Animar(r, FrameworkElement.WidthProperty, i == n ? 30 : 18, 0.4); }
            if (lacos.Any(l => l.Pagina == "inicio" && l.Rodando) && !leve) Zoom();
        }
        void Zoom(bool para = false)
        {
            if (foto < 0) return; var z = Parte<ScaleTransform>(Atual, 0);
            if (para) { double v = z.ScaleX; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) z.BeginAnimation(p, null); z.ScaleX = z.ScaleY = v; return; } // fica onde está
            foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) { var a = new DoubleAnimation(1.14, Dur(8.5)); Cadencia(a, 60); z.BeginAnimation(p, a); }
        }
        void Mexer(double x, double y) { if (foto < 0) return; var t = Parte<TranslateTransform>(Atual, 1); Animar(t, TranslateTransform.XProperty, x, 0.7); Animar(t, TranslateTransform.YProperty, y, 0.7); }

        // ------------------------------------------------------------ números
        // conta de zero até o valor, devagar no fim
        readonly Dictionary<string, EventHandler> contas = new Dictionary<string, EventHandler>();
        void Quadros(string chave, double s, Action<double> f)
        {
            EventHandler velho; if (contas.TryGetValue(chave, out velho)) CompositionTarget.Rendering -= velho; if (f == null) { contas.Remove(chave); return; }
            var ini = DateTime.UtcNow; EventHandler h = null; h = (o, e) => { double p = Math.Min(1, (DateTime.UtcNow - ini).TotalSeconds / s); f(p); if (p >= 1) { CompositionTarget.Rendering -= h; contas.Remove(chave); } }; contas[chave] = h; CompositionTarget.Rendering += h;
        }
        public void Contar(string nome, double v, Func<double, string> f = null, double s = 2.2)
        {
            var t = Achar<TextBlock>(nome); if (t == null) return; f = f ?? (z => Math.Round(z).ToString("F0")); Quadros(nome, 0, null);
            if (double.IsNaN(v)) { t.Text = "–"; return; } if (!Mexe) { t.Text = f(v); return; }
            t.Text = f(0); Quadros(nome, s, p => { string x = f(v * (1 - Math.Pow(1 - p, 4))); if (t.Text != x) t.Text = x; });
        }

        // anel do Início: quantos ajustes estão ligados
        double arcoEm = -1;
        public void Arco(double parte, bool animar)
        {
            parte = Math.Max(0, Math.Min(1, parte)); if (Math.Abs(parte - arcoEm) < 0.0005) return; double de = Math.Max(0, arcoEm); arcoEm = parte; Quadros("arco", 0, null);
            if (!animar || !Animado) { Achar<Path>("arco").Data = Curva(parte); return; }
            Quadros("arco", 1.4, p => Achar<Path>("arco").Data = Curva(de + (parte - de) * (1 - Math.Pow(1 - p, 3))));
        }
        // contagem do reinício: anda sem pulos de um segundo para o outro
        double arco2Em = 1; public void Arco2(double parte) { double de = arco2Em; arco2Em = parte; if (!Animado || parte >= de) { Quadros("arco2", 0, null); Achar<Path>("arcoReinicio").Data = Curva(parte); return; } Quadros("arco2", 1, p => Achar<Path>("arcoReinicio").Data = Curva(de + (parte - de) * p)); }
        static Geometry Curva(double p)
        {
            const double R = 59.5, C = 64; if (p <= 0.001) return Geometry.Empty; if (p >= 0.999) return new EllipseGeometry(new Point(C, C), R, R);
            double a = 2 * Math.PI * p; var g = new PathGeometry(); var f = new PathFigure { StartPoint = new Point(C, C - R) }; f.Segments.Add(new ArcSegment(new Point(C + R * Math.Sin(a), C - R * Math.Cos(a)), new Size(R, R), 0, p > 0.5, SweepDirection.Clockwise, true)); g.Figures.Add(f); g.Freeze(); return g;
        }

        // título da tela de trabalho: o antigo sobe e some, o novo entra por baixo
        string titulo;
        public void Titulo(string t)
        {
            if (t == titulo) return; titulo = t; var b = Achar<TextBlock>("rodaTitulo"); if (!Mexe || b.Text == "") { b.BeginAnimation(UIElement.OpacityProperty, null); b.Opacity = 1; b.RenderTransform = Transform.Identity; b.Text = t; return; }
            var m = new TranslateTransform(); b.RenderTransform = m; var some = new DoubleAnimation(0, Dur(0.18)); some.Completed += (s, e) => { b.Text = titulo; b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, Dur(0.3)) { EasingFunction = SAI }); m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, Dur(0.35)) { EasingFunction = SAI }); };
            b.BeginAnimation(UIElement.OpacityProperty, some); m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-16, Dur(0.18)));
        }
        // barras de uso do PC no Início (-1 = sem leitura)
        public void Medidor(int n, double pct, string detalhe = null)
        {
            Ver("pc_t" + n, true); var t = Achar<Border>("pc_t" + n); t.Visibility = pct < 0 ? Visibility.Hidden : Visibility.Visible; Texto("pc_p" + n, pct < 0 ? "" : Math.Round(pct) + "%"); if (detalhe != null) Texto("pc_d" + n, detalhe);
            if (pct >= 0 && t.ActualWidth > 0) Animar(Achar<Border>("pc_b" + n), FrameworkElement.WidthProperty, t.ActualWidth * Math.Min(100, pct) / 100, 0.6);
        }

        // ------------------------------------------------------------ aviso no canto
        DispatcherTimer fimAviso;
        public void Avisar(string tit, string msg, string icone, Color cor)
        {
            var a = Achar<Border>("aviso"); var x = Achar<TranslateTransform>("avisoX"); Texto("avisoTitulo", tit); Texto("avisoTexto", msg); var p = Achar<Path>("avisoIcone"); p.Data = (Geometry)Raiz.FindResource(icone); p.Fill = new SolidColorBrush(cor);
            if (a.Visibility != Visibility.Visible) { x.BeginAnimation(TranslateTransform.XProperty, null); x.X = 430; } a.Visibility = Visibility.Visible; Animar(x, TranslateTransform.XProperty, 0, 0.35);
            if (fimAviso == null) { fimAviso = new DispatcherTimer(); fimAviso.Tick += (s, e) => { if (!a.IsMouseOver) FecharAviso(); }; }
            fimAviso.Stop(); fimAviso.Interval = TimeSpan.FromSeconds(Math.Max(6, Math.Min(25, 3 + msg.Length / 14.0))); fimAviso.Start(); // o tempo de ler
        }
        public void FecharAviso()
        {
            if (fimAviso != null) fimAviso.Stop(); var a = Achar<Border>("aviso"); var x = Achar<TranslateTransform>("avisoX"); if (!Animado) { a.Visibility = Visibility.Collapsed; return; }
            var s = new DoubleAnimation(430, Dur(0.25)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; s.Completed += (o, e) => { if (!fimAviso.IsEnabled) a.Visibility = Visibility.Collapsed; }; x.BeginAnimation(TranslateTransform.XProperty, s);
        }

        // linhas da tabela "Todos os números": título de grupo tem só o primeiro texto
        public void Linhas(IEnumerable<KeyValuePair<string[], Color?>> l)
        {
            var p = Achar<StackPanel>("resLinhas"); p.Children.Clear();
            foreach (var k in l)
            {
                var t = k.Key; var g = new Grid { Margin = new Thickness(0, 0, 10, 0) }; bool so = t.Length < 4 || (t[1] == "" && t[2] == "" && t[3] == "");
                if (so) { g.Children.Add(new TextBlock { Text = t[0].Trim(), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(k.Value ?? Color.FromRgb(0x8C, 0x8C, 0x92)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 4) }); p.Children.Add(g); continue; }
                foreach (var w in new[] { new GridLength(1, GridUnitType.Star), new GridLength(62), new GridLength(62), new GridLength(104) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
                for (int i = 0; i < 4; i++) { var b = new TextBlock { Text = t[i].Trim(), FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right, Foreground = new SolidColorBrush(i == 3 ? k.Value ?? Color.FromRgb(0xA0, 0xA0, 0xA7) : i == 0 ? Color.FromRgb(0xC8, 0xC8, 0xCE) : Color.FromRgb(0xEB, 0xEB, 0xEC)), Margin = new Thickness(0, 5, 0, 5) }; Grid.SetColumn(b, i); g.Children.Add(b); }
                p.Children.Add(new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(0, 0, 0, 1), Child = g });
            }
        }

        // ------------------------------------------------------------ foto da tela (conferência visual) e imagem do resultado
        public void Salvar(string arq, FrameworkElement e = null, double escala = 1)
        {
            e = e ?? Raiz; e.UpdateLayout(); var b = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * escala), (int)Math.Ceiling(e.ActualHeight * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32); b.Render(e);
            var c = new PngBitmapEncoder(); c.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(arq)) c.Save(f);
        }

        // imagem 1200 x 675 com o resultado, para mandar no Discord ou postar
        public byte[] Cartao(DadosFps d, string pc, string versao)
        {
            Func<string, double, FontWeight, Color, TextBlock> T = (t, s, w, c) => new TextBlock { Text = t, FontSize = s, FontWeight = w, Foreground = new SolidColorBrush(c), TextTrimming = TextTrimming.CharacterEllipsis };
            Color branco = Color.FromRgb(0xF4, 0xF4, 0xF5), cinza = Color.FromRgb(0xB4, 0xB4, 0xBA), laranja = Color.FromRgb(0xFF, 0x8A, 0x32);
            var g = new Grid { Width = 1200, Height = 675, Background = new ImageBrush(Imagem("cartao")) { Stretch = Stretch.UniformToFill } }; TextElement.SetFontFamily(g, TextElement.GetFontFamily(Raiz));
            g.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(0xF0, 0x0E, 0x0E, 0x10), Color.FromArgb(0x59, 0x0E, 0x0E, 0x10), 0) }); g.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(0x26, 0x0E, 0x0E, 0x10), Color.FromArgb(0xCC, 0x0E, 0x0E, 0x10), 90) });
            var topo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(60, 46, 0, 0), VerticalAlignment = VerticalAlignment.Top }; topo.Children.Add(new Image { Source = Achar<Image>("logo").Source, Width = 44, Height = 44 }); var nome = T("Otimizador Gabriel", 24, FontWeights.SemiBold, branco); nome.Margin = new Thickness(16, 0, 0, 0); nome.VerticalAlignment = VerticalAlignment.Center; topo.Children.Add(nome); g.Children.Add(topo);
            var c1 = new StackPanel { Margin = new Thickness(60, 122, 60, 0) }; c1.Children.Add(T("Meu FPS " + d.No, 50, FontWeights.Bold, branco)); var lp = T(pc, 21, FontWeights.Medium, cinza); lp.Margin = new Thickness(0, 6, 0, 0); c1.Children.Add(lp);
            var q = new Grid { Margin = new Thickness(0, 34, 0, 0), Width = 760, HorizontalAlignment = HorizontalAlignment.Left };
            for (int i = 0; i < 3; i++)
            {
                q.ColumnDefinitions.Add(new ColumnDefinition()); bool dif = i == 2; var s = new StackPanel(); Grid.SetColumn(s, i); Func<double, string> n = v => double.IsNaN(v) ? "–" : Math.Round(v).ToString("F0"); Func<string, string> ganho = z => z.StartsWith("≈") ? "igual" : z == "" ? "–" : z.Replace('.', ',');
                s.Children.Add(T(new[] { "SEM", "COM", "DIFERENÇA" }[i], 17, FontWeights.SemiBold, cinza)); s.Children.Add(T(i == 0 ? n(d.FpsA) : i == 1 ? n(d.FpsD) : ganho(d.GanhoFps), dif ? 58 : 92, FontWeights.Bold, i == 0 ? branco : laranja)); if (dif) ((TextBlock)s.Children[1]).Margin = new Thickness(0, 22, 0, 19);
                s.Children.Add(T("FPS médio", 18, FontWeights.Medium, cinza)); var l = T(i == 0 ? n(d.LowA) : i == 1 ? n(d.LowD) : ganho(d.GanhoLow), 42, FontWeights.SemiBold, i == 0 ? branco : laranja); l.Margin = new Thickness(0, 20, 0, 0); s.Children.Add(l); s.Children.Add(T("1% low", 18, FontWeights.Medium, cinza)); q.Children.Add(s);
            }
            c1.Children.Add(q); g.Children.Add(c1); var pe = T("Medido no próprio PC em " + d.Data + (string.IsNullOrEmpty(d.Nota) ? "" : ". " + d.Nota) + ". Versão " + versao, 17, FontWeights.Medium, cinza); pe.Margin = new Thickness(60, 0, 60, 34); pe.VerticalAlignment = VerticalAlignment.Bottom; g.Children.Add(pe);
            g.Measure(new Size(1200, 675)); g.Arrange(new Rect(0, 0, 1200, 675)); g.UpdateLayout(); var b = new RenderTargetBitmap(1200, 675, 96, 96, PixelFormats.Pbgra32); b.Render(g); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
        }

        // ------------------------------------------------------------ perguntas
        // opcoes: texto do botão, explicação (pode ser nula) e o valor devolvido; a primeira é a principal. Fechar com Esc devolve "sair"
        public class Opcao { public string Texto, Explica; public int Valor; }
        public FrameworkElement MontarPergunta(string tit, string msg, List<Opcao> ops, string icone, Color cor, double larg, Action<int> fim)
        {
            var fora = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xB8, 0x08, 0x08, 0x0A)), UseLayoutRounding = true }; TextElement.SetFontFamily(fora, TextElement.GetFontFamily(Raiz)); TextElement.SetForeground(fora, new SolidColorBrush(Color.FromRgb(0xEB, 0xEB, 0xEC))); TextElement.SetFontSize(fora, 13);
            bool cartoes = ops.Any(o => o.Explica != null); var pilha = new StackPanel(); var topo = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            topo.Children.Add(new Path { Data = (Geometry)Raiz.FindResource(icone), Style = (Style)Raiz.FindResource("Icone"), Fill = new SolidColorBrush(cor), Width = 22, Height = 22, Margin = new Thickness(0, 0, 14, 0) }); topo.Children.Add(new TextBlock { Text = tit, FontSize = 19, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }); pilha.Children.Add(topo);
            if (msg != "") pilha.Children.Add(new ScrollViewer { MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = new TextBlock { Text = msg, TextWrapping = TextWrapping.Wrap, LineHeight = 20, Foreground = new SolidColorBrush(Color.FromRgb(0xC8, 0xC8, 0xCE)), Margin = new Thickness(0, 0, 8, 0) } });
            var fila = new StackPanel { Orientation = cartoes ? Orientation.Vertical : Orientation.Horizontal, HorizontalAlignment = cartoes ? HorizontalAlignment.Stretch : HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            for (int i = 0; i < ops.Count; i++)
            {
                var o = ops[i]; var b = new Button { Tag = null, MinWidth = 104 };
                if (o.Explica == null) { b.Content = o.Texto; b.Style = (Style)Raiz.FindResource(cartoes ? "Texto" : i == 0 ? "Acento" : "Escuro"); b.Margin = new Thickness(cartoes ? 0 : 10, cartoes ? 6 : 0, 0, 0); if (cartoes) b.HorizontalAlignment = HorizontalAlignment.Center; }
                else
                {   // cada resposta com a explicação dela, em vez de um texto comprido e botões "Sim" e "Não"
                    var s = new StackPanel { Width = larg - 110, Margin = new Thickness(0, 12, 0, 12) }; s.Children.Add(new TextBlock { Text = o.Texto, FontSize = 14, FontWeight = FontWeights.SemiBold }); s.Children.Add(new TextBlock { Text = o.Explica, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Normal, FontSize = 12.5, LineHeight = 18, Opacity = 0.82, Margin = new Thickness(0, 4, 0, 0) });
                    b.Content = s; b.Style = (Style)Raiz.FindResource(i == 0 ? "Acento" : "Escuro"); b.Height = double.NaN; b.Padding = new Thickness(18, 0, 18, 0); b.Margin = new Thickness(0, i == 0 ? 0 : 10, 0, 0);
                }
                int v = o.Valor; b.Click += (x, e) => { e.Handled = true; fim(v); }; fila.Children.Add(b); // Tab e Enter funcionam: são botões de verdade
            }
            pilha.Children.Add(fila);
            var cx = new Grid { Width = larg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, LayoutTransform = new ScaleTransform(fator, fator) }; cx.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1F)), BorderBrush = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1) }); cx.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = (Brush)Raiz.FindResource("LuzCanto"), Padding = new Thickness(28, 26, 28, 26), Child = pilha });
            fora.Children.Add(cx); fora.Tag = cx; return fora;
        }

        public int Perguntar(IntPtr dona, System.Drawing.Rectangle onde, string tit, string msg, List<Opcao> ops, int padrao, int sair, string icone, Color cor)
        {
            int r = sair; var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.Manual, Title = tit, UseLayoutRounding = true };
            var corpo = MontarPergunta(tit, msg, ops, icone, cor, 540, v => { r = v; w.Close(); }); w.Content = corpo; w.Resources.MergedDictionaries.Add(Raiz.Resources); new WindowInteropHelper(w).Owner = dona; SeguirMouse(corpo);
            double k; using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) k = 96.0 / g.DpiX; w.Left = onde.X * k; w.Top = onde.Y * k; w.Width = onde.Width * k; w.Height = onde.Height * k;
            w.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; w.Close(); } }; // Alt+F4 também devolve "sair"
            w.Loaded += (s, e) =>
            {
                var bs = ((StackPanel)((StackPanel)((Border)((Grid)corpo.Tag).Children[1]).Child).Children.OfType<StackPanel>().Last()).Children.OfType<Button>().ToList(); int i = ops.FindIndex(o => o.Valor == padrao); if (i >= 0) bs[i].Focus();
                if (!Animado) return; corpo.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.16))); var cx = (Grid)corpo.Tag; var t = new TranslateTransform(0, 18); var z = new ScaleTransform(0.96, 0.96); cx.RenderTransformOrigin = new Point(0.5, 0.5); cx.RenderTransform = new TransformGroup { Children = { z, t } }; t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, Dur(0.36)) { EasingFunction = CHEGA }); foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) z.BeginAnimation(p, new DoubleAnimation(0.96, 1, Dur(0.36)) { EasingFunction = CHEGA });
            };
            w.ShowDialog(); return r;
        }
    }
}
