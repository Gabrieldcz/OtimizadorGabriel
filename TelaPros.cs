// Página "Config dos pros": a pessoa arrasta um jogador até a parte da config que quer copiar dele (mira, radar, HUD, arma, sensibilidade) e vê a prévia na hora.
// Clicar no jogador faz o mesmo com botões, para quem usa teclado ou leitor de tela.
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
        readonly Dictionary<string, BitmapSource> doJogo = new Dictionary<string, BitmapSource>(); static readonly object umaPorVez = new object();
        void DoJogo(string chave, Func<BitmapSource> ler, Action<BitmapSource> por, Action semEla = null)
        {
            BitmapSource b; if (doJogo.TryGetValue(chave, out b)) { if (b != null) por(b); else if (semEla != null) semEla(); return; }
            ThreadPool.QueueUserWorkItem(o => { BitmapSource x = null; try { lock (umaPorVez) x = ler(); } catch { } Raiz.Dispatcher.BeginInvoke(new Action(() => { doJogo[chave] = x; if (x != null) por(x); else if (semEla != null) semEla(); })); });
        }
        // sem escudo nos adesivos do jogo: a inicial do time num círculo
        Grid Escudo(string time, double tam)
        {
            var g = new Grid { Width = tam, Height = tam }; if (string.IsNullOrEmpty(time)) return g; var i = new Image { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); g.Children.Add(i);
            DoJogo("t_" + time, () => ImagensCs2.Menor(ImagensCs2.Escudo(time), 0.6), b => i.Source = b, () => { var t = T(time.Substring(0, 1).ToUpper(), tam * 0.4, "#D2D2D7", true); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(new Ellipse { Fill = P("#2A2A2E"), Width = tam * 0.8, Height = tam * 0.8 }); g.Children.Add(t); }); return g;
        }
        Image Assinatura(string id, double w, Action achou) { var a = new Image { Width = w, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(a, BitmapScalingMode.HighQuality); DoJogo("a_" + id, () => ImagensCs2.Menor(ImagensCs2.Autografo(id), 0.7), b => { a.Source = b; if (achou != null) achou(); }); return a; }

        // foto do jogador; sem foto de uso livre, entra o autógrafo dele nos adesivos do CS2, sobre o escudo do time
        Grid Retrato(string id, string nome, string time, double w, double h, double canto = 10)
        {
            var g = new Grid { Width = w, Height = h }; var foto = Imagem("pro_" + id); var cor = (Color)ColorConverter.ConvertFromString(CorDo(time));
            if (foto != null) g.Children.Add(new Border { CornerRadius = new CornerRadius(canto), Background = new ImageBrush(foto) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } });
            else
            {
                g.Children.Add(new Border { CornerRadius = new CornerRadius(canto), Background = P("#17171A") }); g.Children.Add(new Border { CornerRadius = new CornerRadius(canto), Opacity = 0.3, Background = new ImageBrush(Imagem("cartao")) { Stretch = Stretch.UniformToFill } }); g.Children.Add(new Border { CornerRadius = new CornerRadius(canto), Background = new RadialGradientBrush(Color.FromArgb(0xB0, cor.R, cor.G, cor.B), Color.FromArgb(0x28, cor.R, cor.G, cor.B)) { Center = new Point(0.5, 0.34), GradientOrigin = new Point(0.5, 0.3), RadiusX = 0.85, RadiusY = 0.62 } });
                var letra = T(nome.Substring(0, 1).ToUpper(), h * 0.4, "#66FFFFFF", true); letra.HorizontalAlignment = HorizontalAlignment.Center; letra.Margin = new Thickness(0, h * 0.1, 0, 0); g.Children.Add(letra);
                // o adesivo tem sobra dos lados: maior que o cartão e cortado nele
                var a = Assinatura(id, w * 1.24, () => letra.Visibility = Visibility.Collapsed); var ca = new Canvas { Width = w, Height = h, Clip = new RectangleGeometry(new Rect(0, 0, w, h), canto, canto) }; Canvas.SetLeft(a, -w * 0.12); Canvas.SetTop(a, h * 0.02); ca.Children.Add(a); g.Children.Add(ca);
            }
            g.Children.Add(new Border { CornerRadius = new CornerRadius(canto), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 0, 0, 0), foto != null ? 0.45 : 0.62), new GradientStop(Color.FromArgb(0xE6, 0x0A, 0x0A, 0x0C), 1) }, 90) });
            return g;
        }

        // ------------------------------------------------------------ a página
        class Vaga { public string Parte; public Border Fora, Previa, Rosto; public TextBlock Dono, Resumo; public Button Tira; public StackPanel Dpi; public ScaleTransform Cresce = new ScaleTransform(1, 1); }
        class Ficha { public Pros.Jogador J; public Button B; public Border Selo; public TextBlock SeloT; public double W; }
        readonly List<Vaga> vagas = new List<Vaga>(); readonly List<Ficha> fichas = new List<Ficha>(); Dictionary<string, string> escolha = new Dictionary<string, string>(), aplicada = new Dictionary<string, string>(); static readonly int[] DPIS = { 400, 800, 1600, 3200 };
        public Dictionary<string, string> EscolhaPros { get { return new Dictionary<string, string>(escolha); } }
        int Dpi { get { int d; string s; return escolha.TryGetValue(Pros.DPI, out s) && int.TryParse(s, out d) ? d : 800; } }

        public void AbrirPros(Dictionary<string, string> atual)
        {
            escolha = new Dictionary<string, string>(atual); foreach (var p in Pros.PARTES) { string id; if (!escolha.TryGetValue(p, out id) || id != Pros.MINHA && Pros.Achar(id) == null) escolha[p] = Pros.MINHA; } if (!escolha.ContainsKey(Pros.DPI)) escolha[Pros.DPI] = "800"; aplicada = new Dictionary<string, string>(escolha);
            if (vagas.Count == 0) MontarPros(); Ver("prosDetalhe", false); Texto("prosFonte", "Configurações públicas, conferidas em " + Pros.Conferido + ". Sem vínculo com os jogadores, os times ou a Valve."); Fichas(); foreach (var v in vagas) Encher(v, escolha[v.Parte]); Situacao();
        }
        void MontarPros()
        {
            var g = Achar<System.Windows.Controls.Primitives.UniformGrid>("prosPartes"); for (int i = 0; i < Pros.PARTES.Length; i++) { var v = NovaVaga(Pros.PARTES[i], Pros.NOMES[i]); vagas.Add(v); g.Children.Add(v.Fora); }
            var pagina = Achar<Grid>("p_pros"); var ar = Achar<Canvas>("prosArrasto");
            pagina.MouseMove += (s, e) => { if (arrastando) Levar(e.GetPosition(ar)); }; pagina.MouseLeftButtonUp += (s, e) => { if (arrastando) Soltar(); }; pagina.LostMouseCapture += (s, e) => { if (arrastando) { alvo = null; paraTudo = false; Soltar(); } };
            Raiz.PreviewKeyDown += (s, e) => { if (arrastando && e.Key == Key.Escape) { e.Handled = true; alvo = null; paraTudo = false; Soltar(); } };
            var busca = Achar<TextBox>("prosBusca"); busca.TextChanged += (s, e) => { Ver("prosBuscaDica", busca.Text == ""); Filtrar(); }; Achar<ScrollViewer>("prosRolagem").SizeChanged += (s, e) => Medidas();
        }
        Vaga NovaVaga(string parte, string nome)
        {
            var v = new Vaga { Parte = parte }; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            v.Previa = new Border { CornerRadius = new CornerRadius(7), Background = P("#101012"), ClipToBounds = true, Margin = new Thickness(0, 0, 13, 0) }; g.Children.Add(v.Previa);
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(t, 1); t.Children.Add(T(nome, 12, "#8C8C92")); t.Children.Add(v.Dono = T("", 16, "#FFFFFF", true)); v.Resumo = T("", 11.5, "#A0A0A7"); v.Resumo.TextWrapping = TextWrapping.Wrap; v.Resumo.MaxHeight = 32; v.Resumo.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(v.Resumo);
            if (parte == "mouse") { v.Dpi = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed }; foreach (int d in DPIS) { int q = d; var r = new RadioButton { Style = (Style)Raiz.FindResource("Aba"), GroupName = "dpi", Content = d.ToString(), Height = 21, FontSize = 10.5, Padding = new Thickness(d < 1000 ? 7 : 5, 0, d < 1000 ? 7 : 5, 0), Margin = new Thickness(0, 0, 3, 0) }; System.Windows.Automation.AutomationProperties.SetName(r, d + " DPI"); r.Checked += (s, e) => { if (escolha[Pros.DPI] == q.ToString()) return; escolha[Pros.DPI] = q.ToString(); Encher(v, escolha[parte]); Situacao(); }; v.Dpi.Children.Add(r); } t.Children.Add(v.Dpi); }
            g.Children.Add(t); var lado = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(lado, 2); v.Rosto = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1.5), BorderBrush = P("#FF7A1A"), HorizontalAlignment = HorizontalAlignment.Center }; lado.Children.Add(v.Rosto);
            v.Tira = new Button { Style = (Style)Raiz.FindResource("Texto"), Content = "Tirar", FontSize = 11.5, Padding = new Thickness(6, 4, 6, 0), HorizontalAlignment = HorizontalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(v.Tira, "Voltar a " + nome + " à sua"); v.Tira.Click += (s, e) => { e.Handled = true; Escolher(parte, Pros.MINHA); }; lado.Children.Add(v.Tira); g.Children.Add(lado);
            v.Fora = new Border { CornerRadius = new CornerRadius(10), Background = P("#1C1C1F"), BorderThickness = new Thickness(1.5), BorderBrush = P("#1FFFFFFF"), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8), Child = g, RenderTransform = v.Cresce, RenderTransformOrigin = new Point(0.5, 0.5) }; return v;
        }

        // ------------------------------------------------------------ jogadores
        void Fichas()
        {
            var l = Achar<WrapPanel>("prosLista"); if (fichas.Count == Pros.Todos.Count && fichas.Select(f => f.J).SequenceEqual(Pros.Todos)) return; l.Children.Clear(); fichas.Clear();
            foreach (var x in Pros.Todos)
            {
                var j = x; var f = new Ficha { J = j, B = new Button { Style = (Style)Raiz.FindResource("Solto"), Margin = new Thickness(0, 0, 10, 10), ToolTip = j.foto } }; System.Windows.Automation.AutomationProperties.SetName(f.B, j.nome + ", " + j.time); ToolTipService.SetInitialShowDelay(f.B, 900);
                f.B.Click += (s, e) => { e.Handled = true; Detalhe(j); }; var ar = Achar<Canvas>("prosArrasto");
                f.B.PreviewMouseLeftButtonDown += (s, e) => { pego = j; ini = e.GetPosition(ar); }; f.B.PreviewMouseLeftButtonUp += (s, e) => pego = null;
                f.B.PreviewMouseMove += (s, e) => { if (pego != j || arrastando || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(ar) - ini).Length < 6) return; e.Handled = true; Pegar(f, e.GetPosition(ar)); }; fichas.Add(f); l.Children.Add(f.B);
            }
            Medidas(); Filtrar();
        }
        Grid CaraDa(Ficha f, double w)
        {
            var j = f.J; var g = Retrato(j.id, j.nome, j.time, w, Math.Round(w * 1.24)); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(11, 0, 8, 9) }; t.Children.Add(T(j.nome, 15.5, "#FFFFFF", true)); t.Children.Add(T(j.time + "  ·  " + j.pais, 11, "#B9B9BF")); g.Children.Add(t);
            f.SeloT = T("", 10.5, "#1A0E05", true); f.Selo = new Border { CornerRadius = new CornerRadius(5), Background = P("#FF7A1A"), Padding = new Thickness(7, 2, 7, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8), Child = f.SeloT, Visibility = Visibility.Collapsed }; g.Children.Add(f.Selo); return g;
        }
        void Medidas()
        {
            double w = Achar<ScrollViewer>("prosRolagem").ActualWidth - 14; if (w < 200) return; int n = Math.Max(3, (int)Math.Round(w / 156)); double c = Math.Floor(w / n) - 10; bool mudou = false;
            foreach (var f in fichas) if (Math.Abs(f.W - c) > 0.5) { f.W = c; f.B.Content = CaraDa(f, c); mudou = true; } if (mudou) Selos();
        }
        void Filtrar()
        {
            string q = Simples(Achar<TextBox>("prosBusca").Text); foreach (var f in fichas) f.B.Visibility = q == "" || Simples(f.J.nome + " " + f.J.time + " " + f.J.pais).Contains(q) ? Visibility.Visible : Visibility.Collapsed;
        }
        static string Simples(string s) { return new string((s ?? "").Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()); }
        void Selos() { foreach (var f in fichas) { if (f.Selo == null) continue; var l = Pros.PARTES.Where(p => escolha.ContainsKey(p) && escolha[p] == f.J.id).Select(p => p == "arma" ? "Arma" : p == "mouse" ? "Mouse" : Pros.NOMES[Array.IndexOf(Pros.PARTES, p)]).ToList(); f.Selo.Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed; f.SeloT.Text = l.Count == Pros.PARTES.Length ? "Tudo" : string.Join(" · ", l); f.Selo.MaxWidth = Math.Max(40, f.W - 16); } }

        public void Detalhe(Pros.Jogador j)
        {
            Texto("prosDetNome", j.nome); Texto("prosDetInfo", (string.IsNullOrEmpty(j.info) ? "" : "Joga em " + j.info.Replace("sensibilidade", "sens.") + "  ·  ") + "dados de " + j.data); var w = Achar<WrapPanel>("prosDetBotoes"); w.Children.Clear();
            Action<string, string, string> b = (t, parte, estilo) => { var x = new Button { Style = (Style)Raiz.FindResource(estilo), Content = t, Height = 32, FontSize = 12.5, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 0, 12, 0) }; x.IsEnabled = parte == null || j.partes.ContainsKey(parte); if (!x.IsEnabled) { x.ToolTip = "Sem valor conhecido"; ToolTipService.SetShowOnDisabled(x, true); } x.Click += (s, e) => { e.Handled = true; Escolher(parte, j.id); }; w.Children.Add(x); };
            b("Usar tudo", null, "Acento"); for (int i = 0; i < Pros.PARTES.Length; i++) b(Pros.PARTES[i] == "arma" ? "Arma" : Pros.NOMES[i], Pros.PARTES[i], "Escuro"); Ver("prosDetalhe", true);
        }

        // ------------------------------------------------------------ escolher
        void Escolher(string parte, string id)
        {
            foreach (var v in vagas) if (parte == null || v.Parte == parte) { if (id != Pros.MINHA && Pros.Valores(id, v.Parte, Dpi) == null) continue; escolha[v.Parte] = id; Encher(v, id); Piscar(v); } Situacao();
        }
        public bool ProsPendente { get; private set; } // escolheu e ainda não aplicou
        void Situacao()
        {
            Selos(); bool mudou = ProsPendente = Pros.PARTES.Any(p => escolha[p] != aplicada[p]) || escolha["mouse"] != Pros.MINHA && escolha[Pros.DPI] != aplicada[Pros.DPI]; Pode("btnProsAplicar", mudou); Pode("btnProsVoltar", mudou || Pros.Mexeu);
            Texto("prosNota", mudou ? "Prévia aproximada. Nada muda no jogo até você aplicar." : Pros.Mexeu ? "A sua config original está guardada. Um clique devolve." : "A sua config fica guardada antes da primeira troca.");
        }
        void Piscar(Vaga v) { if (!Animado) return; var b = new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x1A)); v.Fora.BorderBrush = b; var fim = v; var a = new ColorAnimation(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF), Dur(0.9)); a.Completed += (s, e) => { if (ReferenceEquals(fim.Fora.BorderBrush, b)) fim.Fora.BorderBrush = P("#1FFFFFFF"); }; b.BeginAnimation(SolidColorBrush.ColorProperty, a); }

        void Encher(Vaga v, string id)
        {
            bool dela = id == Pros.MINHA; var j = dela ? null : Pros.Achar(id); var val = Pros.Valores(id, v.Parte, Dpi); v.Fora.Opacity = 1; v.Dono.Text = dela ? "A sua" : j.nome; bool tem = val != null && val.Count > 0;
            v.Resumo.Text = tem ? Resumo(v.Parte, val) : dela ? "Abra o CS2 uma vez para o app ler a sua." : "Sem valor conhecido."; v.Previa.Child = tem ? Previa(v.Parte, val) : null; v.Previa.Background = P("#101012"); if (tem) Fundo(v);
            v.Rosto.Visibility = v.Tira.Visibility = dela ? Visibility.Collapsed : Visibility.Visible; if (!dela) { var f = Imagem("pro_" + id); v.Rosto.Background = f != null ? new ImageBrush(f) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } : (Brush)P(CorDo(j.time)); var cx = new Grid(); if (f == null) cx.Children.Add(Escudo(j.time, 30)); v.Rosto.Child = cx; }
            if (v.Dpi != null) { v.Dpi.Visibility = dela ? Visibility.Collapsed : Visibility.Visible; v.Resumo.Visibility = dela ? Visibility.Visible : Visibility.Collapsed; foreach (RadioButton r in v.Dpi.Children) r.IsChecked = (string)r.Content == escolha[Pros.DPI]; if (!dela) v.Dono.Text = j.nome; }
        }
        void Fundo(Vaga v)
        {
            if (v.Parte == "mira" || v.Parte == "hud") { var f = Imagem("imagem2"); if (f != null) v.Previa.Background = new ImageBrush(f) { Stretch = Stretch.UniformToFill }; DoJogo("mira", () => ImagensCs2.Menor(ImagensCs2.FundoDaMira("mirage"), 0.5), b => { if (v.Previa.Child != null) v.Previa.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill, Viewbox = new Rect(0.25, 0.25, 0.5, 0.5) }; }); }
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
        FrameworkElement Mira(Dictionary<string, string> v, double amplia)
        {
            int estilo = (int)Num(v, "cl_crosshairstyle", 7); double f = 1080 / Math.Max(240, Num(v, "cl_crosshair_screen_height", 1080)); Func<string, double, double> px = (k, p) => { double x = Num(v, k, p); return x <= 0 ? x : Math.Max(1, Math.Round(x * f)); };
            double L = px("cl_crosshair_length", 8), E = px("cl_crosshair_thickness", 2), A = px("cl_crosshair_gap", 4), o = Num(v, "cl_crosshair_drawoutline", 0) == 1 ? 1 : Num(v, "cl_crosshair_drawoutline", 0) == 2 ? 0.5 : 0; var rs = new List<Rect>();
            if (E % 2 == 1) A -= 0.5; // espessura ímpar: o jogo centra a mira num pixel, e os braços ficam meio pixel mais perto. Medido em fotos do CS2 em 29/12/2026
            if (estilo == 0 || estilo == 2 || estilo == 4 || estilo == 5) { if (L > 0) { rs.Add(new Rect(A, -E / 2, L, E)); rs.Add(new Rect(-A - L, -E / 2, L, E)); rs.Add(new Rect(-E / 2, A, E, L)); if (!Sim(v, "cl_crosshair_t", false)) rs.Add(new Rect(-E / 2, -A - L, E, L)); } } else if (estilo != 6) { var t = T("Sem prévia deste estilo", 10.5, "#EBEBEC"); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; return t; }
            if (estilo == 6 || Sim(v, "cl_crosshairdot", false)) rs.Add(new Rect(-E / 2, -E / 2, E, E)); double maior = rs.Count == 0 ? 1 : rs.Max(x => Math.Max(x.Right, x.Bottom)) + o; amplia = Math.Min(amplia, 38 / maior);
            Func<string, byte> b = k => (byte)Math.Max(0, Math.Min(255, Num(v, k, 255))); var cor = new SolidColorBrush(Color.FromArgb(b("cl_crosshaircolor_a"), b("cl_crosshaircolor_r"), b("cl_crosshaircolor_g"), b("cl_crosshaircolor_b"))); var fora = new SolidColorBrush(Color.FromArgb(b("cl_crosshairoutline_a"), (byte)Num(v, "cl_crosshairoutline_r", 0), (byte)Num(v, "cl_crosshairoutline_g", 0), (byte)Num(v, "cl_crosshairoutline_b", 0)));
            var c = new Canvas { Width = 0, Height = 0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Action<Rect, Brush> por = (r, br) => { var x = new Rectangle { Width = r.Width * amplia, Height = r.Height * amplia, Fill = br }; Canvas.SetLeft(x, r.X * amplia); Canvas.SetTop(x, r.Y * amplia); c.Children.Add(x); };
            if (o == 0.5) { fora.Opacity = 0.4; foreach (var r in rs) por(new Rect(r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1), fora); } // o contorno fino do jogo só aparece em cima e à esquerda
            else if (o > 0) foreach (var r in rs) por(new Rect(r.X - o, r.Y - o, r.Width + 2 * o, r.Height + 2 * o), fora); foreach (var r in rs) por(r, cor); return c;
        }

        // ------------------------------------------------------------ arrastar e soltar
        Pros.Jogador pego; Point ini; bool arrastando, paraTudo; Vaga alvo; Grid fantasma; Ficha levada;
        void Pegar(Ficha f, Point p)
        {
            levada = f; var cx = Achar<Canvas>("prosArrasto"); cx.Children.Clear(); fantasma = CaraDa(new Ficha { J = f.J, W = 120 }, 120); fantasma.Children.Add(new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), BorderBrush = P("#FF7A1A") }); fantasma.RenderTransformOrigin = new Point(0.5, 0.5); fantasma.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new RotateTransform(-4) } };
            if (!leve) fantasma.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 26, ShadowDepth = 8, Opacity = 0.7 }; cx.Children.Add(fantasma); f.B.Opacity = 0.35; arrastando = true; if (!Mouse.Capture(Achar<Grid>("p_pros"))) { Soltar(); return; } Achar<Grid>("p_pros").Cursor = Cursors.SizeAll;
            foreach (var v in vagas) { bool tem = f.J.partes.ContainsKey(v.Parte); v.Fora.Opacity = tem ? 1 : 0.35; if (tem) v.Fora.BorderBrush = P("#99FF7A1A"); } Texto("prosTudoTitulo", "Solte aqui para usar tudo de " + f.J.nome); Texto("prosDica", "Ou solte em cima da parte que você quer."); Achar<Border>("prosTudo").BorderBrush = P("#99FF7A1A"); Levar(p);
        }
        void Levar(Point p)
        {
            Canvas.SetLeft(fantasma, p.X - 60); Canvas.SetTop(fantasma, p.Y - 60); var cx = Achar<Canvas>("prosArrasto"); Func<FrameworkElement, bool> em = x => x.TransformToVisual(cx).TransformBounds(new Rect(0, 0, x.ActualWidth, x.ActualHeight)).Contains(p);
            var novo = vagas.FirstOrDefault(v => em(v.Fora) && levada.J.partes.ContainsKey(v.Parte)); bool tudo = em(Achar<Border>("prosTudo")); Achar<Border>("prosTudo").Background = tudo ? P("#33FF7A1A") : Brushes.Transparent;
            if (tudo != paraTudo) { paraTudo = tudo; foreach (var v in vagas) if (levada.J.partes.ContainsKey(v.Parte)) Provar(v, tudo); } if (novo == alvo) return; if (alvo != null) Provar(alvo, false); alvo = novo; if (alvo != null) Provar(alvo, true);
        }
        // mostra como ficaria, antes de soltar
        void Provar(Vaga v, bool sim)
        {
            Encher(v, sim ? levada.J.id : escolha[v.Parte]); v.Fora.BorderBrush = P(sim ? "#FF7A1A" : "#99FF7A1A"); v.Fora.Background = P(sim ? "#2A1C12" : "#1C1C1F"); Animar(v.Cresce, ScaleTransform.ScaleXProperty, sim && !paraTudo ? 1.03 : 1, 0.15); Animar(v.Cresce, ScaleTransform.ScaleYProperty, sim && !paraTudo ? 1.03 : 1, 0.15);
        }
        void Soltar()
        {
            arrastando = false; var j = levada; var para = alvo; bool tudo = paraTudo; alvo = null; paraTudo = false; pego = null; Mouse.Capture(null); Achar<Grid>("p_pros").Cursor = null; j.B.Opacity = 1;
            Texto("prosTudoTitulo", "Minha config"); Texto("prosDica", "Arraste um jogador até a parte que você quer copiar dele."); var t = Achar<Border>("prosTudo"); t.BorderBrush = t.Background = Brushes.Transparent;
            foreach (var v in vagas) { v.Fora.Opacity = 1; v.Fora.BorderBrush = P("#1FFFFFFF"); v.Fora.Background = P("#1C1C1F"); Animar(v.Cresce, ScaleTransform.ScaleXProperty, 1, 0.15); Animar(v.Cresce, ScaleTransform.ScaleYProperty, 1, 0.15); }
            var cx = Achar<Canvas>("prosArrasto"); var g = fantasma; fantasma = null; if (g != null) { if (!Animado) cx.Children.Remove(g); else { var some = new DoubleAnimation(0, Dur(0.2)); some.Completed += (s, e) => cx.Children.Remove(g); g.BeginAnimation(UIElement.OpacityProperty, some); var z = (ScaleTransform)((TransformGroup)g.RenderTransform).Children[0]; Animar(z, ScaleTransform.ScaleXProperty, 0.35, 0.2); Animar(z, ScaleTransform.ScaleYProperty, 0.35, 0.2); } }
            if (tudo) Escolher(null, j.J.id); else if (para != null) Escolher(para.Parte, j.J.id); else foreach (var v in vagas) Encher(v, escolha[v.Parte]);
        }

        // só para a conferência visual: mostra o arrasto no meio do caminho
        internal void FotoDoArrasto(string id, string parte) { var f = fichas.First(x => x.J.id == id); Pegar(f, new Point(0, 0)); if (!arrastando) { arrastando = true; } var v = vagas.First(x => x.Parte == parte); var r = v.Fora.TransformToVisual(Achar<Canvas>("prosArrasto")).TransformBounds(new Rect(0, 0, v.Fora.ActualWidth, v.Fora.ActualHeight)); Levar(new Point(r.Right - 40, r.Top + 40)); }
        internal void FotoSolta() { if (arrastando) Soltar(); }
    }
}
