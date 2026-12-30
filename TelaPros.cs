// Página "Config dos pros": à direita a pessoa escolhe o jogador e arrasta cada parte dele (mira, radar, HUD, viewmodel, sensibilidade) para a configuração dela, à esquerda.
// Clicar na parte faz o mesmo que arrastar, para quem usa teclado ou leitor de tela.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace REIOtimizador
{
    public partial class Tela8
    {
        // ------------------------------------------------------------ peças usadas pelas páginas de CS2
        static readonly Dictionary<string, SolidColorBrush> pinceis = new Dictionary<string, SolidColorBrush>();
        static SolidColorBrush P(string cor) { SolidColorBrush b; if (!pinceis.TryGetValue(cor, out b)) { b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(cor)); b.Freeze(); pinceis[cor] = b; } return b; }
        static TextBlock T(string t, double tam, string cor = "#EBEBEC", bool forte = false) { return new TextBlock { Text = t, FontSize = tam, Foreground = P(cor), FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis }; }
        Path Icone(string nome, double tam, string cor) { return new Path { Data = (Geometry)Raiz.FindResource(nome), Fill = P(cor), Stretch = Stretch.Uniform, Width = tam, Height = tam, VerticalAlignment = VerticalAlignment.Center }; }
        static readonly Dictionary<string, string> COR_TIME = new Dictionary<string, string> { { "FURIA", "#54545C" }, { "Spirit", "#5C6675" }, { "Vitality", "#B99F0A" }, { "Falcons", "#0E8A5C" }, { "NAVI", "#B59A00" }, { "Natus Vincere", "#B59A00" }, { "FaZe", "#B01E38" }, { "MOUZ", "#B3202A" }, { "Aurora", "#148C80" }, { "BETBOOM", "#B0303E" }, { "Legacy", "#A67E08" }, { "MIBR", "#6A6A70" }, { "paiN", "#A32626" }, { "Imperial", "#168A4E" }, { "9z", "#6435BD" }, { "Wildcard", "#A92E40" }, { "BC.Game", "#239A50" }, { "G2", "#5A5A62" }, { "FUT", "#A32A34" }, { "Liquid", "#33507E" }, { "The MongolZ", "#9A7430" } };
        static string CorDo(string time) { string c; return time != null && COR_TIME.TryGetValue(time, out c) ? c : "#7A4A26"; }

        // imagens lidas do CS2 da pessoa, fora da tela para não travar
        readonly Dictionary<string, ImageSource> doJogo = new Dictionary<string, ImageSource>(); static readonly object umaPorVez = new object();
        void DoJogo(string chave, Func<ImageSource> ler, Action<ImageSource> por, Action semEla = null)
        {
            ImageSource b; if (doJogo.TryGetValue(chave, out b)) { if (b != null) por(b); else if (semEla != null) semEla(); return; }
            ThreadPool.QueueUserWorkItem(o => { ImageSource x = null; try { lock (umaPorVez) x = ler(); } catch { } Raiz.Dispatcher.BeginInvoke(new Action(() => { doJogo[chave] = x; if (x != null) por(x); else if (semEla != null) semEla(); })); });
        }
        const string SEM_TIME = "Sem time";
        // escudo oficial em vetor, lido do jogo; sem ele, a inicial do time num círculo
        Grid Escudo(string time, double tam)
        {
            var g = new Grid { Width = tam, Height = tam, VerticalAlignment = VerticalAlignment.Center }; if (string.IsNullOrEmpty(time) || time == SEM_TIME) return g; var i = new Image { Stretch = Stretch.Uniform }; g.Children.Add(i);
            DoJogo("v_" + time, () => ImagensCs2.Vetor(time), b => i.Source = b, () => { var t = T(time.Substring(0, 1).ToUpper(), tam * 0.42, "#D2D2D7", true); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(new Ellipse { Fill = P("#2A2A2E"), Width = tam * 0.92, Height = tam * 0.92 }); g.Children.Add(t); }); return g;
        }

        // onde está o rosto em cada foto (x, y e lado, numa foto de 290 por 362)
        static readonly Dictionary<string, double[]> ROSTO = new Dictionary<string, double[]> { { "coldzera", new double[] { 25, 18, 190 } }, { "donk", new double[] { 43, 18, 205 } }, { "fallen", new double[] { 52, 22, 208 } }, { "flamez", new double[] { 58, 12, 218 } }, { "kyousuke", new double[] { 55, 8, 184 } }, { "m0nesy", new double[] { 62, 10, 184 } }, { "niko", new double[] { 46, 12, 200 } }, { "ropz", new double[] { 43, 18, 208 } }, { "s1mple", new double[] { 14, 2, 232 } }, { "twistzz", new double[] { 30, 12, 208 } }, { "xantares", new double[] { 38, 14, 210 } }, { "zywoo", new double[] { 26, 14, 240 } } };
        readonly Dictionary<string, ImageSource> caras = new Dictionary<string, ImageSource>();
        ImageSource Cara(string id)
        {
            ImageSource r; if (caras.TryGetValue(id, out r)) return r; BitmapSource f = Ler("pro_" + id, 0); double[] q; if (f == null) return caras[id] = null;
            if (!ROSTO.TryGetValue(id, out q)) q = new double[] { 30, 10, 220 }; double k = f.PixelWidth / 290.0; int l = (int)Math.Min(q[2] * k, f.PixelWidth - q[0] * k); f = new CroppedBitmap(f, new Int32Rect((int)(q[0] * k), (int)(q[1] * k), l, l)); var w = new WriteableBitmap(new TransformedBitmap(f, new ScaleTransform(128.0 / l, 128.0 / l))); w.Freeze(); return caras[id] = w;
        }
        static string Iniciais(string nome) { var l = (nome ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return (l.Length == 0 ? "?" : l.Length > 1 && l[1].Length > 0 && char.IsDigit(l[1][0]) ? l[0].Substring(0, 1) + l[1].Substring(0, 1) : l[0].Length > 1 ? l[0].Substring(0, 2) : l[0]).ToUpper(); }
        // foto redonda e pequena; sem foto de uso livre, as iniciais na cor do time
        Grid Avatar(string id, string nome, string time, double d)
        {
            var g = new Grid { Width = d, Height = d, VerticalAlignment = VerticalAlignment.Center }; var f = Cara(id); var cor = (Color)ColorConverter.ConvertFromString(CorDo(time)); var e = new Ellipse { Fill = f != null ? new ImageBrush(f) { Stretch = Stretch.UniformToFill } : (Brush)new LinearGradientBrush(Color.Multiply(cor, 1.15f), Color.Multiply(cor, 0.62f), 90) }; RenderOptions.SetBitmapScalingMode(e, BitmapScalingMode.HighQuality); g.Children.Add(e);
            if (f == null) { var t = T(Iniciais(nome), d * 0.36, "#FFFFFF", true); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(t); } g.Children.Add(new Ellipse { Stroke = P("#24FFFFFF"), StrokeThickness = 1 }); return g;
        }
        static T Lado<T>(T x, double esq, double dir = 0) where T : FrameworkElement { x.Margin = new Thickness(esq, 0, dir, 0); x.VerticalAlignment = VerticalAlignment.Center; return x; }

        // ------------------------------------------------------------ a página
        class Vaga { public string Parte; public Border Fora, Mini; public Path Icone; public TextBlock Titulo; public StackPanel Quem; public Button Tira; public ScaleTransform Cresce = new ScaleTransform(1, 1); }
        class ParteDele { public string Parte; public Button B; public Border Mini; public TextBlock Uso; }
        readonly List<Vaga> vagas = new List<Vaga>(); readonly List<ParteDele> pecas = new List<ParteDele>(); Dictionary<string, string> escolha = new Dictionary<string, string>(), aplicada = new Dictionary<string, string>(); Pros.Jogador jogador;
        static readonly int[] DPIS = { 400, 800, 1600, 3200 }; static readonly string[] ICONE_PARTE = { "i_mira", "i_radar", "i_hud", "i_olho", "i_mouse" }, CORES = { "#C2540A", "#0E7490", "#B45309", "#B91C1C", "#6D28D9" };
        public Dictionary<string, string> EscolhaPros { get { var r = new Dictionary<string, string>(escolha); r[Pros.DPI] = Pros.Perfis.dpi; r[Pros.TECLA] = Pros.Perfis.tecla; return r; } }
        int Dpi { get { int d; return int.TryParse(Pros.Perfis.dpi, out d) ? d : 800; } }

        public void AbrirPros(Dictionary<string, string> atual)
        {
            aplicada = new Dictionary<string, string>(atual); foreach (var p in Pros.PARTES) if (!aplicada.ContainsKey(p)) aplicada[p] = Pros.MINHA;
            if (vagas.Count == 0) MontarPros(); AbrirLista(false); Renomear(false); Texto("prosFonte", "Configurações públicas, conferidas em " + Pros.Conferido + ". Este app não tem vínculo com os jogadores, os times nem a Valve.");
            var c = Pros.Perfis; if (jogador == null && c.jogador != null) jogador = Pros.Achar(c.jogador); else if (jogador != null) jogador = Pros.Achar(jogador.id); foreach (RadioButton r in Achar<StackPanel>("prosDpi").Children) r.IsChecked = (string)r.Content == c.dpi; Achar<Button>("btnProsTecla").Content = c.tecla; MostrarPerfis(); MostrarJogador(false); CarregarPerfil(false);
        }
        void MontarPros()
        {
            var g = Achar<System.Windows.Controls.Primitives.UniformGrid>("prosPartes"); var d = Achar<System.Windows.Controls.Primitives.UniformGrid>("prosPecas"); for (int i = 0; i < Pros.PARTES.Length; i++) { var v = NovaVaga(i); vagas.Add(v); g.Children.Add(v.Fora); var p = NovaPeca(i); pecas.Add(p); d.Children.Add(p.B); }
            foreach (int x in DPIS) { string q = x.ToString(); var r = new RadioButton { Style = (Style)Raiz.FindResource("Aba"), GroupName = "dpi", Content = q, Height = 38, Padding = new Thickness(13, 0, 13, 0) }; System.Windows.Automation.AutomationProperties.SetName(r, q + " DPI"); r.Checked += (s, e) => { if (Pros.Perfis.dpi == q) return; Pros.Perfis.dpi = q; Pros.GuardarPerfis(); foreach (var v in vagas) if (v.Parte == "mouse") Encher(v, escolha[v.Parte]); PreencherPecas(); Situacao(); }; Achar<StackPanel>("prosDpi").Children.Add(r); }
            // janela estreita: a coluna dos nomes encolhe e a prévia sai, para o nome do jogador caber
            Achar<Border>("prosTudo").SizeChanged += (s, e) => { bool fino = e.NewSize.Width < 480; if (fino == estreito) return; estreito = fino; Achar<Border>("prosDivisa").Margin = new Thickness(fino ? 146 : 176, 8, 0, 8); foreach (var v in vagas) { ((Grid)v.Fora.Child).ColumnDefinitions[0].Width = new GridLength(fino ? 144 : 174); v.Mini.Width = fino ? 0 : 76; v.Titulo.Margin = new Thickness(fino ? 10 : 14, 0, 0, 0); v.Quem.Margin = new Thickness(fino ? 14 : 20, 0, 4, 0); } };
            var pagina = Achar<Grid>("p_pros"); var ar = Achar<Canvas>("prosArrasto"); var sel = Achar<Button>("btnProsJogador"); sel.Click += (s, e) => { e.Handled = true; AbrirLista(true); }; PodeArrastar(sel, null); Achar<Button>("btnProsTudo").Click += (s, e) => { e.Handled = true; Voar(null); }; Achar<Button>("btnProsFechar").Click += (s, e) => { e.Handled = true; AbrirLista(false); };
            pagina.MouseMove += (s, e) => { if (arrastando) Levar(e.GetPosition(ar)); }; pagina.MouseLeftButtonUp += (s, e) => { if (arrastando) Soltar(false); }; pagina.LostMouseCapture += (s, e) => { if (arrastando) { alvo = null; paraTudo = false; Soltar(false); } };
            pagina.PreviewMouseDown += (s, e) => { var o = e.OriginalSource as DependencyObject; if (listaAberta && !DentroDe(o, Achar<Border>("prosCaixa"))) AbrirLista(false); if (renomeando && !DentroDe(o, Achar<TextBox>("prosNomeCx"))) Renomear(false); if (esperaTecla && !DentroDe(o, Achar<Button>("btnProsTecla"))) EsperarTecla(false); };
            Raiz.PreviewKeyDown += (s, e) => TeclaNaPagina(e);
            var busca = Achar<TextBox>("prosBusca"); busca.TextChanged += (s, e) => { Ver("prosBuscaDica", busca.Text == ""); Filtrar(); };
            Achar<Button>("btnProsNome").Click += (s, e) => { e.Handled = true; Renomear(true); }; Achar<Button>("btnProsTecla").Click += (s, e) => { e.Handled = true; EsperarTecla(!esperaTecla); };
            MontarOrbita(); var seta = Achar<TranslateTransform>("setaTudo"); lacos.Add(new Laco { Pagina = "pros", Comecar = () => { seta.BeginAnimation(TranslateTransform.XProperty, Volta(2, -4, 1.1, true, 60)); Girar(true); }, Parar = () => { seta.BeginAnimation(TranslateTransform.XProperty, null); Girar(false); } }); Acertar();
        }
        static bool DentroDe(DependencyObject o, DependencyObject pai) { while (o != null && o != pai) o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o); return o != null; }
        void TeclaNaPagina(KeyEventArgs e)
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key; if (Pagina != "pros") return;
            if (esperaTecla)
            {
                e.Handled = true; if (k == Key.Escape) { EsperarTecla(false); return; } string n = k.ToString(); if (!Pros.TECLAS.Contains(n)) return; if (Clipes.Cfg.Ligado && Clipes.TeclaAtual == n) { Texto("prosNota", "A tecla " + n + " já salva os seus clipes. Escolha outra."); return; } if (Pros.UsoDaTecla(n) != null) { Texto("prosNota", "A tecla " + n + " já tem função no seu CS2. Escolha outra."); return; }
                Pros.Perfis.tecla = n; Pros.GuardarPerfis(); EsperarTecla(false); Situacao(); return;
            }
            if (renomeando && (k == Key.Enter || k == Key.Escape)) { e.Handled = true; if (k == Key.Escape) Achar<TextBox>("prosNomeCx").Text = ""; Renomear(false); return; }
            if (listaAberta && k == Key.Escape) { e.Handled = true; AbrirLista(false); return; }
            if (listaAberta && Achar<TextBox>("prosBusca").IsKeyboardFocused && (k == Key.Enter || k == Key.Down)) { var b = Achar<StackPanel>("prosLista").Children.OfType<Button>().FirstOrDefault(); if (b == null) return; e.Handled = true; if (k == Key.Down) b.Focus(); else Selecionar((Pros.Jogador)b.Tag); return; }
            if (arrastando && k == Key.Escape) { e.Handled = true; alvo = null; paraTudo = false; Soltar(false); }
        }

        // ------------------------------------------------------------ minha configuração
        Vaga NovaVaga(int i)
        {
            string parte = Pros.PARTES[i], nome = Pros.NOMES[i]; var v = new Vaga { Parte = parte }; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(174) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel { Orientation = Orientation.Horizontal }; t.Children.Add(v.Icone = Lado(Icone(ICONE_PARTE[i], 19, "#6E6E75"), 8)); v.Titulo = Lado(T(nome, 13.5, "#8C8C92"), 14); v.Titulo.FontWeight = FontWeights.Medium; t.Children.Add(v.Titulo); g.Children.Add(t);
            v.Quem = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(Em(v.Quem, 1)); v.Mini = NovaMini(parte); g.Children.Add(Em(v.Mini, 2));
            v.Tira = new Button { Style = (Style)Raiz.FindResource("SoIcone"), Tag = Raiz.FindResource("i_x"), FontSize = 11, Width = 26, Height = 26, Margin = new Thickness(6, 0, 4, 0), ToolTip = "Tirar" }; System.Windows.Automation.AutomationProperties.SetName(v.Tira, "Tirar " + nome + " do perfil"); v.Tira.Click += (s, e) => { e.Handled = true; Escolher(parte, Pros.MINHA); }; g.Children.Add(Em(v.Tira, 3));
            v.Fora = new Border { CornerRadius = new CornerRadius(10), Background = Brushes.Transparent, BorderThickness = new Thickness(1.5), BorderBrush = Brushes.Transparent, MaxHeight = 76, Margin = new Thickness(0, 1, 0, 1), Child = g, RenderTransform = v.Cresce, RenderTransformOrigin = new Point(0.5, 0.5) }; return v;
        }
        void Encher(Vaga v, string id)
        {
            var j = id == Pros.MINHA ? null : Pros.Achar(id); bool vazia = j == null; v.Icone.Fill = P(vazia ? "#6E6E75" : "#FFFFFF"); v.Titulo.Foreground = P(vazia ? "#8C8C92" : "#FFFFFF"); v.Quem.Children.Clear();
            if (vazia) v.Quem.Children.Add(T("Como está no seu CS2", 12.5, "#5E5E66")); else { if (j.time != SEM_TIME) v.Quem.Children.Add(Lado(Escudo(j.time, 22), 0, 12)); v.Quem.Children.Add(Avatar(j.id, j.nome, j.time, 32)); v.Quem.Children.Add(Lado(T(j.nome, 14, "#FFFFFF", true), 12)); }
            Miniatura(v.Mini, Pros.Valores(vazia ? Pros.MINHA : id, v.Parte, Dpi), vazia); v.Tira.Visibility = vazia ? Visibility.Hidden : Visibility.Visible;
        }
        // prévia pequena de cada parte; parar o mouse nela mostra a grande
        Border NovaMini(string parte)
        {
            var b = new Border { Width = 76, Height = 34, CornerRadius = new CornerRadius(8), Background = P("#0C0C0E"), VerticalAlignment = VerticalAlignment.Center, Uid = "m_" + parte, ToolTip = new ToolTip() }; ToolTipService.SetInitialShowDelay(b, 250); ToolTipService.SetShowDuration(b, 60000);
            b.ToolTipOpening += (s, e) => { var v = b.Tag as Dictionary<string, string>; if (v == null) { e.Handled = true; return; } ((ToolTip)b.ToolTip).Content = Grande(parte, v); }; return b;
        }
        void Miniatura(Border b, Dictionary<string, string> v, bool apagada)
        {
            bool tem = v != null && v.Count > 0; b.Tag = tem ? v : null; b.Visibility = tem ? Visibility.Visible : Visibility.Hidden; b.Opacity = apagada ? 0.6 : 1; b.Child = null; if (!tem) return; string parte = b.Uid.Substring(2);
            if (parte == "mira") { b.Child = Mira(v, 2.2, 13); return; } if (parte == "radar") { b.Child = new Viewbox { Width = 30, Height = 30, Child = Previa(parte, v) }; return; }
            string cor = "#EBEBEC", txt; if (parte == "hud") { cor = TOM_HUD[Math.Max(0, Math.Min(TOM_HUD.Length - 1, (int)Num(v, "cl_hud_color", 0)))]; txt = "+ 100"; } else if (parte == "arma") txt = Br(Num(v, "viewmodel_offset_x", 1), "0.#") + "  " + Br(Num(v, "viewmodel_offset_y", 1), "0.#") + "  " + Br(Num(v, "viewmodel_offset_z", -1), "0.#"); else txt = Br(Num(v, "sensitivity", 1.25), "0.###");
            var t = T(txt, parte == "arma" ? 12 : 12.5, cor, true); t.TextTrimming = TextTrimming.None; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; b.Child = t;
        }
        FrameworkElement Grande(string parte, Dictionary<string, string> v)
        {
            var s = new StackPanel(); var b = new Border { Width = 114, Height = 77, CornerRadius = new CornerRadius(5), Background = P("#101012"), ClipToBounds = true, Child = Previa(parte, v), LayoutTransform = new ScaleTransform(2.1, 2.1) }; s.Children.Add(b); var t = T(Resumo(parte, v), 12, "#C8C8CE"); t.Margin = new Thickness(2, 8, 2, 2); t.MaxWidth = 236; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t);
            if (parte == "mira" || parte == "hud") { var f = Imagem("imagem2"); if (f != null) b.Background = new ImageBrush(f) { Stretch = Stretch.UniformToFill }; DoJogo("mira", () => ImagensCs2.Menor(ImagensCs2.FundoDaMira("mirage"), 0.5), i => b.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill, Viewbox = new Rect(0.25, 0.25, 0.5, 0.5) }); } return s;
        }
        void Escolher(string parte, string id)
        {
            int n = 0; foreach (var v in vagas) if (parte == null || v.Parte == parte) { if (id != Pros.MINHA && Pros.Valores(id, v.Parte, Dpi) == null) continue; escolha[v.Parte] = id; Encher(v, id); if (id != Pros.MINHA) Piscar(v, n++); } Pros.GuardarPerfis(); Situacao();
        }
        public bool ProsPendente { get; private set; } // escolheu e ainda não aplicou
        void Situacao()
        {
            foreach (var p in pecas) { bool usa = jogador != null && escolha[p.Parte] == jogador.id; p.Uso.Text = usa ? "Em uso" : jogador != null && !jogador.partes.ContainsKey(p.Parte) ? "Sem valor conhecido" : ""; p.Uso.Foreground = P(usa ? "#FF9A4D" : "#7C7C82"); }
            string s; bool algum = Pros.PARTES.Any(p => escolha[p] != Pros.MINHA), mudou = ProsPendente = Pros.PARTES.Any(p => escolha[p] != aplicada[p]) || escolha["mouse"] != Pros.MINHA && (!aplicada.TryGetValue(Pros.DPI, out s) || s != Pros.Perfis.dpi) || algum && (!aplicada.TryGetValue(Pros.TECLA, out s) || s != Pros.Perfis.tecla); Pode("btnProsAplicar", mudou); Pode("btnProsVoltar", Pros.Mexeu);
            Texto("prosNota", mudou ? "Nada muda no jogo até você aplicar." : Pros.Mexeu ? "Este perfil está valendo no CS2. A sua configuração original está guardada." : "A sua configuração original fica guardada antes da primeira troca.");
        }
        void Piscar(Vaga v, int n)
        {
            if (!Animado) return; var espera = TimeSpan.FromMilliseconds(70 * n); var b = new SolidColorBrush(Color.FromArgb(0, 0xFF, 0x7A, 0x1A)); var f = new SolidColorBrush(Color.FromArgb(0, 0xFF, 0x7A, 0x1A)); v.Fora.BorderBrush = b; v.Fora.Background = f; Func<byte, ColorAnimationUsingKeyFrames> a = q => { var k = new ColorAnimationUsingKeyFrames { BeginTime = espera, Duration = Dur(0.9) }; k.KeyFrames.Add(new LinearColorKeyFrame(Color.FromArgb(q, 0xFF, 0x7A, 0x1A), KeyTime.FromPercent(0.14))); k.KeyFrames.Add(new EasingColorKeyFrame(Color.FromArgb(0, 0xFF, 0x7A, 0x1A), KeyTime.FromPercent(1), SAI)); return k; };
            b.BeginAnimation(SolidColorBrush.ColorProperty, a(0xFF)); f.BeginAnimation(SolidColorBrush.ColorProperty, a(0x30)); if (n > 0) { v.Quem.Opacity = 0; v.Quem.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.3)) { BeginTime = espera }); }
        }

        // ------------------------------------------------------------ perfis e tecla
        public string NomeDoPerfil { get { return Pros.Perfis.lista[Pros.Perfis.ativo].nome; } }
        public bool PerfilVazio { get { return escolha.Values.All(x => x == Pros.MINHA); } }
        void MostrarPerfis()
        {
            var c = Pros.Perfis; var s = Achar<StackPanel>("prosPerfis"); s.Children.Clear();
            for (int i = 0; i < c.lista.Count; i++) { int q = i; var p = c.lista[i]; var r = new RadioButton { Style = (Style)Raiz.FindResource("PerfilRedondo"), Content = Iniciais(p.nome), Background = P(CORES[Math.Abs(p.cor) % CORES.Length]), ToolTip = p.nome, IsChecked = i == c.ativo }; System.Windows.Automation.AutomationProperties.SetName(r, "Perfil " + p.nome); r.Checked += (o, e) => { if (c.ativo == q) return; c.ativo = q; Pros.GuardarPerfis(); CarregarPerfil(true); }; s.Children.Add(r); }
            if (c.lista.Count < Pros.MAXIMO) { var b = new Button { Style = (Style)Raiz.FindResource("SoIcone"), Tag = Raiz.FindResource("i_mais"), Width = 36, Height = 36, Foreground = P("#A0A0A7"), Margin = new Thickness(3, 0, 0, 0), ToolTip = "Criar outro perfil" }; System.Windows.Automation.AutomationProperties.SetName(b, "Criar outro perfil"); b.Click += (o, e) => { e.Handled = true; NovoPerfil(); }; var g = new Grid { VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(new Ellipse { Fill = P("#1F1F22"), Width = 36, Height = 36, Margin = new Thickness(3, 0, 0, 0) }); g.Children.Add(b); s.Children.Add(g); }
        }
        void CarregarPerfil(bool anima) { escolha = Pros.Perfis.lista[Pros.Perfis.ativo].escolha; Texto("prosNome", NomeDoPerfil); int n = 0; foreach (var v in vagas) { Encher(v, escolha[v.Parte]); if (anima && Animado) { v.Quem.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.3)) { BeginTime = TimeSpan.FromMilliseconds(40 * n++) }); } else { v.Quem.BeginAnimation(UIElement.OpacityProperty, null); v.Quem.Opacity = 1; } } Situacao(); }
        internal void NovoPerfil() { var c = Pros.Perfis; int n = 2; while (c.lista.Any(p => p.nome == "Perfil " + n)) n++; int cor = 0; while (c.lista.Any(p => p.cor == cor)) cor++; c.lista.Add(new Pros.Perfil { nome = "Perfil " + n, cor = cor, escolha = Pros.PARTES.ToDictionary(p => p, p => Pros.MINHA) }); c.ativo = c.lista.Count - 1; Pros.GuardarPerfis(); MostrarPerfis(); CarregarPerfil(true); Renomear(true); }
        public void ApagarPerfil() { var c = Pros.Perfis; if (c.lista.Count == 1) { c.lista[0].nome = "Principal"; foreach (var p in Pros.PARTES) c.lista[0].escolha[p] = Pros.MINHA; } else { c.lista.RemoveAt(c.ativo); c.ativo = Math.Min(c.ativo, c.lista.Count - 1); } Pros.GuardarPerfis(); MostrarPerfis(); CarregarPerfil(true); }
        bool renomeando, esperaTecla, listaAberta, estreito;
        void Renomear(bool sim)
        {
            if (sim == renomeando) return; renomeando = sim; var cx = Achar<TextBox>("prosNomeCx"); if (sim) { cx.Text = NomeDoPerfil; Ver("prosNome", false); Ver("prosNomeCx", true); Raiz.Dispatcher.BeginInvoke(new Action(() => { cx.Focus(); cx.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input); return; }
            string n = cx.Text.Trim(); Ver("prosNomeCx", false); Ver("prosNome", true); if (n != "" && n != NomeDoPerfil) { Pros.Perfis.lista[Pros.Perfis.ativo].nome = n; Pros.GuardarPerfis(); MostrarPerfis(); } Texto("prosNome", NomeDoPerfil);
        }
        void EsperarTecla(bool sim) { esperaTecla = sim; var b = Achar<Button>("btnProsTecla"); b.Content = sim ? "Aperte de F1 a F11" : Pros.Perfis.tecla; if (sim) b.Focus(); else Situacao(); }

        // ------------------------------------------------------------ escolher o jogador
        ParteDele NovaPeca(int i)
        {
            string parte = Pros.PARTES[i], nome = Pros.NOMES[i]; var p = new ParteDele { Parte = parte }; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.Children.Add(Icone(ICONE_PARTE[i], 18, "#EBEBEC"));
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 8, 0), Orientation = Orientation.Horizontal }; var a = T(nome, 13.5, "#EBEBEC"); a.FontWeight = FontWeights.Medium; t.Children.Add(a); t.Children.Add(p.Uso = Lado(T("", 11, "#FF9A4D"), 10)); g.Children.Add(Em(t, 1)); g.Children.Add(Em(p.Mini = NovaMini(parte), 2));
            p.B = new Button { Style = (Style)Raiz.FindResource("Arrasta"), Content = g, Margin = new Thickness(0, 4, 0, 4), MaxHeight = 64 }; System.Windows.Automation.AutomationProperties.SetName(p.B, "Usar " + nome); p.B.Click += (s, e) => { e.Handled = true; Voar(parte); }; PodeArrastar(p.B, parte); return p;
        }
        void MostrarJogador(bool anima)
        {
            var j = jogador; Ver("prosVazio", j == null); Ver("prosPecas", j != null); Ver("btnProsTudo", j != null); Ver("prosTudoTexto", j != null); Girar(Mexe && Pagina == "pros"); var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (j == null) { g.Children.Add(Lado(Icone("i_lupa", 16, "#A0A0A7"), 4)); g.Children.Add(Em(Lado(T("Escolher um jogador", 13.5, "#C8C8CE"), 13), 1)); }
            else { g.Children.Add(Avatar(j.id, j.nome, j.time, 38)); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0) }; t.Children.Add(T(j.nome, 14.5, "#FFFFFF", true)); t.Children.Add(T(j.time + "  ·  " + j.pais, 11.5, "#8C8C92")); g.Children.Add(Em(t, 1)); }
            g.Children.Add(Em(Icone("i_cimabaixo", 15, "#8C8C92"), 2)); Achar<Button>("btnProsJogador").Content = g; Texto("prosDetInfo", j == null ? "" : (string.IsNullOrEmpty(j.info) ? "" : "Joga em " + System.Text.RegularExpressions.Regex.Replace(j.info, @"(\d)x(\d)", "$1×$2") + ". ") + "Dados de " + j.data + "."); PreencherPecas(); if (!anima || !Animado || j == null) return;
            int n = 0; foreach (var p in pecas) { var b = p.B; var x = new TranslateTransform(18, 0); b.RenderTransform = x; var e = TimeSpan.FromMilliseconds(45 * n++); b.Opacity = 0; b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.3)) { BeginTime = e }); x.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(18, 0, Dur(0.45)) { BeginTime = e, EasingFunction = CHEGA }); }
        }
        void PreencherPecas() { if (jogador == null) return; foreach (var p in pecas) { p.B.IsEnabled = jogador.partes.ContainsKey(p.Parte); Miniatura(p.Mini, Pros.Valores(jogador.id, p.Parte, Dpi), false); } }
        public void Detalhe(Pros.Jogador j) { Selecionar(j); }
        void Selecionar(Pros.Jogador j) { jogador = j; Pros.Perfis.jogador = j.id; Pros.GuardarPerfis(); AbrirLista(false); MostrarJogador(true); Situacao(); }
        internal void AbrirLista(bool sim)
        {
            if (sim == listaAberta) return; listaAberta = sim; var cx = Achar<Border>("prosCaixa"); if (!sim) { cx.Visibility = Visibility.Collapsed; return; }
            cx.MaxHeight = Math.Max(240, Achar<Border>("prosLado").ActualHeight - 26); var b = Achar<TextBox>("prosBusca"); b.Text = ""; Filtrar(); Achar<ScrollViewer>("prosRolagem").ScrollToTop(); cx.Visibility = Visibility.Visible; Raiz.Dispatcher.BeginInvoke(new Action(() => b.Focus()), System.Windows.Threading.DispatcherPriority.Input);
            if (!Animado) return; var y = new TranslateTransform(0, -10); cx.RenderTransform = y; y.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, 0, Dur(0.3)) { EasingFunction = CHEGA }); cx.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Dur(0.18)));
        }
        void Filtrar()
        {
            string q = Simples(Achar<TextBox>("prosBusca").Text); var l = Achar<StackPanel>("prosLista"); l.Children.Clear();
            foreach (var t in Pros.Todos.Where(j => q == "" || Simples(j.nome + " " + j.time + " " + j.pais).Contains(q)).GroupBy(j => j.time).OrderBy(x => x.Key == SEM_TIME ? 1 : 0))
            {
                var c = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, l.Children.Count == 0 ? 6 : 12, 0, 5) }; if (t.Key != SEM_TIME) c.Children.Add(Lado(Escudo(t.Key, 16), 0, 8)); c.Children.Add(Lado(T(t.Key, 11.5, "#8C8C92", true), 0)); l.Children.Add(c);
                foreach (var x in t) { var j = x; var g = new DockPanel(); var p = T(j.pais, 11.5, "#6E6E75"); p.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(p, Dock.Right); g.Children.Add(p); var a = Avatar(j.id, j.nome, j.time, 30); DockPanel.SetDock(a, Dock.Left); g.Children.Add(a); g.Children.Add(Lado(T(j.nome, 13.5, "#EBEBEC", true), 12)); var b = new Button { Style = (Style)Raiz.FindResource("ItemLista"), Content = g, Tag = j }; System.Windows.Automation.AutomationProperties.SetName(b, j.nome + ", " + j.time); b.Click += (s, e) => { e.Handled = true; Selecionar(j); }; l.Children.Add(b); }
            }
            Ver("prosNinguem", l.Children.Count == 0);
        }
        static string Simples(string s) { return new string((s ?? "").Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()); }

        // antes de escolher alguém: as partes girando em volta do jogador
        Action<bool> giro; void Girar(bool sim) { if (giro != null) giro(sim && jogador == null); }
        void MontarOrbita()
        {
            var c = Achar<Canvas>("prosOrbita"); double m = 102, r = 80; var roda = new Canvas { Width = 204, Height = 204 }; var gira = new RotateTransform(0, m, m); roda.RenderTransform = gira; var el = new Ellipse { Width = r * 2, Height = r * 2, Stroke = P("#2EFFFFFF"), StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection { 3, 5 } }; Canvas.SetLeft(el, m - r); Canvas.SetTop(el, m - r); roda.Children.Add(el); c.Children.Add(roda); var voltas = new List<RotateTransform>();
            for (int i = 0; i < ICONE_PARTE.Length; i++) { double a = 2 * Math.PI * i / ICONE_PARTE.Length - Math.PI / 2; var t = new RotateTransform(0, 21, 21); voltas.Add(t); var b = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(12), Background = P("#1F1F22"), BorderBrush = P("#1FFFFFFF"), BorderThickness = new Thickness(1), Child = Icone(ICONE_PARTE[i], 18, "#C8C8CE"), RenderTransform = t }; Canvas.SetLeft(b, m + r * Math.Cos(a) - 21); Canvas.SetTop(b, m + r * Math.Sin(a) - 21); roda.Children.Add(b); }
            var luz = new Ellipse { Width = 120, Height = 120, Fill = new RadialGradientBrush(Color.FromArgb(0x38, 0xFF, 0x7A, 0x1A), Color.FromArgb(0, 0xFF, 0x7A, 0x1A)) }; Canvas.SetLeft(luz, m - 60); Canvas.SetTop(luz, m - 60); c.Children.Add(luz); var meio = new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(16), Background = P("#26262A"), BorderBrush = P("#33FFFFFF"), BorderThickness = new Thickness(1), Child = Icone("i_pessoa", 24, "#FFFFFF") }; Canvas.SetLeft(meio, m - 29); Canvas.SetTop(meio, m - 29); c.Children.Add(meio);
            giro = sim => { gira.BeginAnimation(RotateTransform.AngleProperty, sim ? Volta(0, 360, 48, false, 60) : null); foreach (var t in voltas) t.BeginAnimation(RotateTransform.AngleProperty, sim ? Volta(0, -360, 48, false, 60) : null); };
        }

        // ------------------------------------------------------------ prévias
        static double Num(Dictionary<string, string> v, string k, double p) { string s; double d; return v.TryGetValue(k, out s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : p; }
        static bool Sim(Dictionary<string, string> v, string k, bool p) { string s; return v.TryGetValue(k, out s) ? s == "true" || s == "1" : p; }
        static string Br(double v, string f = "0.##") { return v.ToString(f, CultureInfo.InvariantCulture).Replace('.', ','); }
        static readonly string[] COR_HUD = { "cor do time", "branco", "branco brilhante", "azul-claro", "azul", "roxo", "vermelho", "laranja", "amarelo", "verde", "verde-água", "rosa", "cor do parceiro" }, TOM_HUD = { "#D6B26A", "#E4E4E4", "#FFFFFF", "#8FC7F2", "#5B8DF5", "#B77CF0", "#F05050", "#F09A3E", "#EFE04A", "#5FDB5F", "#4FE0C4", "#F48FC4", "#C7E86A" };

        static string Resumo(string parte, Dictionary<string, string> v)
        {
            if (parte == "mira") return "Tamanho " + Br(Num(v, "cl_crosshair_length", 8)) + ", espessura " + Br(Num(v, "cl_crosshair_thickness", 2)) + ", abertura " + Br(Num(v, "cl_crosshair_gap", 4));
            if (parte == "radar") return "Zoom " + Br(Num(v, "cl_radar_scale", 0.7)) + ", tamanho " + Br(Num(v, "cl_hud_radar_scale", 1)) + (Sim(v, "cl_radar_rotate", true) ? ", gira com você" : ", mapa parado");
            if (parte == "hud") return char.ToUpper(Cor_(v)[0]) + Cor_(v).Substring(1) + ", escala " + Br(Num(v, "hud_scaling", 1));
            if (parte == "arma") return "Campo de visão da arma " + Br(Num(v, "viewmodel_fov", 60)); return "Luneta " + Br(Num(v, "zoom_sensitivity_ratio", 1));
        }
        static string Cor_(Dictionary<string, string> v) { return COR_HUD[Math.Max(0, Math.Min(COR_HUD.Length - 1, (int)Num(v, "cl_hud_color", 0)))]; }
        FrameworkElement Previa(string parte, Dictionary<string, string> v)
        {
            if (parte == "mira") return Mira(v, 4);
            if (parte == "radar")
            {
                double d = 66 + (Num(v, "cl_hud_radar_scale", 1) - 0.8) / 0.5 * 16, parteDoMapa = Math.Min(1, 0.26 / Math.Max(0.25, Num(v, "cl_radar_scale", 0.7))); bool gira = Sim(v, "cl_radar_rotate", true); var g = new Grid { Width = d, Height = d }; g.Children.Add(new Ellipse { Fill = P("#26262A") }); var m = new Ellipse(); g.Children.Add(m);
                DoJogo("radar", () => ImagensCs2.Menor(ImagensCs2.Radar("de_mirage"), 0.5), b => m.Fill = new ImageBrush(b) { Viewbox = new Rect(0.52 - parteDoMapa / 2, 0.5 - parteDoMapa / 2, parteDoMapa, parteDoMapa), RelativeTransform = new RotateTransform(gira ? 35 : 0, 0.5, 0.5) });
                g.Children.Add(new Ellipse { Stroke = P("#66FFFFFF"), StrokeThickness = 1 }); g.Children.Add(new Path { Data = Geometry.Parse("M0,-6 L4.5,5 L0,2.5 L-4.5,5 Z"), Fill = P("#FFE04A"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); return g;
            }
            if (parte == "hud")
            {
                double k = Num(v, "hud_scaling", 1); string c = TOM_HUD[Math.Max(0, Math.Min(TOM_HUD.Length - 1, (int)Num(v, "cl_hud_color", 0)))]; var g = new Grid(); g.Children.Add(new Border { Background = P("#7A0C0C0E"), CornerRadius = new CornerRadius(7) }); var l = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(9, 0, 9, 7), LastChildFill = false };
                var a = T("+ 100", 15 * k, c, true); var b = T("30", 15 * k, c, true); var b2 = T(" / 90", 10.5 * k, c); b2.VerticalAlignment = VerticalAlignment.Bottom; b2.Margin = new Thickness(0, 0, 0, 1.5); var d = new StackPanel { Orientation = Orientation.Horizontal }; d.Children.Add(b); d.Children.Add(b2); DockPanel.SetDock(d, Dock.Right); l.Children.Add(a); l.Children.Add(d); g.Children.Add(l);
                g.Children.Add(new Border { Height = 3, Background = P(c), CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Width = 40 * k, Margin = new Thickness(9, 0, 0, 4) }); return g;
            }
            if (parte == "arma")
            {
                var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) }; foreach (var e in new[] { "x", "y", "z" }) { var s = new StackPanel(); var a = T(e.ToUpper(), 11, "#8C8C92"); a.HorizontalAlignment = HorizontalAlignment.Center; var n = T(Br(Num(v, "viewmodel_offset_" + e, e == "z" ? -1 : 1), "0.#"), 16, "#FFFFFF", true); n.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(a); s.Children.Add(n); g.Children.Add(s); } return g;
            }
            var q = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; var u = T(Br(Num(v, "sensitivity", 1.25), "0.###"), 24, "#FFFFFF", true); u.HorizontalAlignment = HorizontalAlignment.Center; var r = T("sensibilidade", 10.5, "#8C8C92"); r.HorizontalAlignment = HorizontalAlignment.Center; q.Children.Add(u); q.Children.Add(r); return q;
        }
        // os tamanhos valem para a altura de tela em que a mira foi feita; o jogo converte para a da pessoa e a prévia faz a mesma conta para 1080
        FrameworkElement Mira(Dictionary<string, string> v, double amplia, double cabe = 38)
        {
            int estilo = (int)Num(v, "cl_crosshairstyle", 7); double f = 1080 / Math.Max(240, Num(v, "cl_crosshair_screen_height", 1080)); Func<string, double, double> px = (k, p) => { double x = Num(v, k, p); return x <= 0 ? x : Math.Max(1, Math.Round(x * f)); };
            double L = px("cl_crosshair_length", 8), E = px("cl_crosshair_thickness", 2), A = px("cl_crosshair_gap", 4), o = Num(v, "cl_crosshair_drawoutline", 0) == 1 ? 1 : Num(v, "cl_crosshair_drawoutline", 0) == 2 ? 0.5 : 0; var rs = new List<Rect>();
            if (E % 2 == 1) A -= 0.5; // espessura ímpar: o jogo centra a mira num pixel, e os braços ficam meio pixel mais perto. Medido em fotos do CS2 em 29/12/2026
            if (estilo == 0 || estilo == 2 || estilo == 4 || estilo == 5) { if (L > 0) { rs.Add(new Rect(A, -E / 2, L, E)); rs.Add(new Rect(-A - L, -E / 2, L, E)); rs.Add(new Rect(-E / 2, A, E, L)); if (!Sim(v, "cl_crosshair_t", false)) rs.Add(new Rect(-E / 2, -A - L, E, L)); } } else if (estilo != 6) { var t = T("Sem prévia deste estilo", 10.5, "#EBEBEC"); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; return t; }
            if (estilo == 6 || Sim(v, "cl_crosshairdot", false)) rs.Add(new Rect(-E / 2, -E / 2, E, E)); double maior = rs.Count == 0 ? 1 : rs.Max(x => Math.Max(x.Right, x.Bottom)) + o; amplia = Math.Min(amplia, cabe / maior);
            Func<string, byte> b = k => (byte)Math.Max(0, Math.Min(255, Num(v, k, 255))); var cor = new SolidColorBrush(Color.FromArgb(b("cl_crosshaircolor_a"), b("cl_crosshaircolor_r"), b("cl_crosshaircolor_g"), b("cl_crosshaircolor_b"))); var fora = new SolidColorBrush(Color.FromArgb(b("cl_crosshairoutline_a"), (byte)Num(v, "cl_crosshairoutline_r", 0), (byte)Num(v, "cl_crosshairoutline_g", 0), (byte)Num(v, "cl_crosshairoutline_b", 0)));
            var c = new Canvas { Width = 0, Height = 0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Action<Rect, Brush> por = (r, br) => { var x = new Rectangle { Width = r.Width * amplia, Height = r.Height * amplia, Fill = br }; Canvas.SetLeft(x, r.X * amplia); Canvas.SetTop(x, r.Y * amplia); c.Children.Add(x); };
            if (o == 0.5) { fora.Opacity = 0.4; foreach (var r in rs) por(new Rect(r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1), fora); } // o contorno fino do jogo só aparece em cima e à esquerda
            else if (o > 0) foreach (var r in rs) por(new Rect(r.X - o, r.Y - o, r.Width + 2 * o, r.Height + 2 * o), fora); foreach (var r in rs) por(r, cor); return c;
        }

        // ------------------------------------------------------------ arrastar, soltar e voar até o lugar
        bool pegando, arrastando, paraTudo; string pegoParte; Point ini; Vaga alvo; Border fantasma; Button origem;
        void PodeArrastar(Button b, string parte)
        {
            var ar = Achar<Canvas>("prosArrasto"); b.PreviewMouseLeftButtonDown += (s, e) => { pegando = jogador != null; ini = e.GetPosition(ar); }; b.PreviewMouseLeftButtonUp += (s, e) => pegando = false;
            b.PreviewMouseMove += (s, e) => { if (!pegando || arrastando || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(ar) - ini).Length < 6) return; e.Handled = true; Pegar(b, parte, e.GetPosition(ar), false); };
        }
        // a etiqueta que acompanha o mouse: a parte e de quem ela é
        Border Etiqueta(string parte)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal }; if (parte != null) { int i = Array.IndexOf(Pros.PARTES, parte); s.Children.Add(Icone(ICONE_PARTE[i], 17, "#FF8A33")); s.Children.Add(Lado(T(Pros.NOMES[i], 13.5, "#FFFFFF", true), 11, 14)); } s.Children.Add(Avatar(jogador.id, jogador.nome, jogador.time, 28)); s.Children.Add(Lado(T(jogador.nome, 13, "#C8C8CE", parte == null), 9));
            var b = new Border { CornerRadius = new CornerRadius(12), Background = P("#26262A"), BorderBrush = P("#FF7A1A"), BorderThickness = new Thickness(1.5), Padding = new Thickness(13, 8, 15, 8), Child = s, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1) }; if (!leve) b.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 8, Opacity = 0.6 }; b.Measure(new Size(600, 100)); return b;
        }
        bool Cabe(Vaga v) { return jogador.partes.ContainsKey(v.Parte) && (pegoParte == null || v.Parte == pegoParte); }
        void Pegar(Button de, string parte, Point p, bool foto)
        {
            pegando = false; pegoParte = parte; origem = de; var cx = Achar<Canvas>("prosArrasto"); cx.Children.Clear(); fantasma = Etiqueta(parte); cx.Children.Add(fantasma); de.Opacity = 0.35; arrastando = true; var pg = Achar<Grid>("p_pros"); if (!foto && !Mouse.Capture(pg)) { Soltar(false); return; } pg.Cursor = Cursors.SizeAll;
            foreach (var v in vagas) { bool c = Cabe(v); v.Fora.Opacity = c ? 1 : 0.35; if (c) v.Fora.BorderBrush = P("#66FF7A1A"); } Achar<Border>("prosTudo").BorderBrush = P("#80FF7A1A"); Levar(p);
        }
        Rect Onde(FrameworkElement x) { return x.TransformToVisual(Achar<Canvas>("prosArrasto")).TransformBounds(new Rect(0, 0, x.ActualWidth, x.ActualHeight)); }
        void Levar(Point p)
        {
            Canvas.SetLeft(fantasma, p.X - fantasma.DesiredSize.Width / 2); Canvas.SetTop(fantasma, p.Y - fantasma.DesiredSize.Height / 2); bool dentro = Onde(Achar<Border>("prosTudo")).Contains(p);
            var novo = !dentro ? null : pegoParte != null ? vagas.First(v => v.Parte == pegoParte) : vagas.FirstOrDefault(v => Cabe(v) && Onde(v.Fora).Contains(p)); bool tudo = dentro && pegoParte == null && novo == null;
            if (tudo != paraTudo) { paraTudo = tudo; foreach (var v in vagas) if (Cabe(v)) Provar(v, tudo); } if (novo == alvo) return; if (alvo != null) Provar(alvo, false); alvo = novo; if (alvo != null) Provar(alvo, true);
        }
        // mostra como ficaria, antes de soltar
        void Provar(Vaga v, bool sim)
        {
            Encher(v, sim ? jogador.id : escolha[v.Parte]); v.Fora.BorderBrush = P(sim ? "#FF7A1A" : "#66FF7A1A"); v.Fora.Background = sim ? P("#24FF7A1A") : Brushes.Transparent; Animar(v.Cresce, ScaleTransform.ScaleXProperty, sim && !paraTudo ? 1.015 : 1, 0.15); Animar(v.Cresce, ScaleTransform.ScaleYProperty, sim && !paraTudo ? 1.05 : 1, 0.15);
        }
        void Soltar(bool ja)
        {
            arrastando = false; var para = alvo; bool tudo = paraTudo; string parte = pegoParte; alvo = null; paraTudo = false; Mouse.Capture(null); Achar<Grid>("p_pros").Cursor = null; if (origem != null) { origem.BeginAnimation(UIElement.OpacityProperty, null); origem.Opacity = 1; } Achar<Border>("prosTudo").BorderBrush = P("#14FFFFFF");
            foreach (var v in vagas) { v.Fora.Opacity = 1; v.Fora.BorderBrush = v.Fora.Background = Brushes.Transparent; Animar(v.Cresce, ScaleTransform.ScaleXProperty, 1, 0.15); Animar(v.Cresce, ScaleTransform.ScaleYProperty, 1, 0.15); }
            var f = fantasma; fantasma = null; string id = jogador.id; if (tudo || para != null) { Ate(f, ja, Meio(tudo ? (FrameworkElement)Achar<Border>("prosTudo") : para.Quem), null); Escolher(tudo ? null : para.Parte, id); return; }
            foreach (var v in vagas) Encher(v, escolha[v.Parte]); Ate(f, ja, origem == null ? ini : Meio(origem), null);
        }
        Point Meio(FrameworkElement x) { var r = Onde(x); return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }
        // clicar em vez de arrastar: a etiqueta voa sozinha até o lugar
        void Voar(string parte)
        {
            if (jogador == null) return; var de = parte == null ? Achar<Button>("btnProsJogador") : pecas.First(p => p.Parte == parte).B; var para = parte == null ? (FrameworkElement)Achar<Border>("prosTudo") : vagas.First(v => v.Parte == parte).Quem; string id = jogador.id;
            var f = Etiqueta(parte); Achar<Canvas>("prosArrasto").Children.Add(f); var m = Meio(de); Canvas.SetLeft(f, m.X - f.DesiredSize.Width / 2); Canvas.SetTop(f, m.Y - f.DesiredSize.Height / 2); Ate(f, false, Meio(para), () => Escolher(parte, id));
        }
        void Ate(Border f, bool ja, Point p, Action fim)
        {
            var cx = Achar<Canvas>("prosArrasto"); if (f == null || ja || !Animado) { if (f != null) cx.Children.Remove(f); if (fim != null) fim(); return; } var d = Dur(fim == null ? 0.24 : 0.36); var z = (ScaleTransform)f.RenderTransform; f.Effect = null;
            var some = new DoubleAnimation(0, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; some.Completed += (s, e) => { cx.Children.Remove(f); if (fim != null) fim(); }; f.BeginAnimation(UIElement.OpacityProperty, some); f.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(p.X - f.DesiredSize.Width / 2, d) { EasingFunction = CHEGA }); f.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(p.Y - f.DesiredSize.Height / 2, d) { EasingFunction = CHEGA }); z.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.7, d)); z.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.7, d));
        }

        // só para a conferência visual: mostra o arrasto no meio do caminho
        internal void FotoDoArrasto(string id, string parte) { Selecionar(Pros.Achar(id)); foreach (var x in pecas) { x.B.BeginAnimation(UIElement.OpacityProperty, null); x.B.Opacity = 1; x.B.RenderTransform = Transform.Identity; } Raiz.UpdateLayout(); var v = vagas.First(x => x.Parte == parte); var r = Onde(v.Fora); Pegar(pecas.First(x => x.Parte == parte).B, parte, new Point(r.Right - 60, r.Bottom + 6), true); }
        internal void FotoSolta() { if (arrastando) Soltar(true); }
    }
}
