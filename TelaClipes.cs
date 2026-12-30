// Página dos clipes: ligar, quatro escolhas e os vídeos salvos. A cena da esquerda mostra a ideia: o jogo passa, só os últimos segundos ficam guardados,
// e a tecla transforma esse pedaço em vídeo.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace REIOtimizador
{
    public partial class Tela8
    {
        static readonly int[] DURACOES = { 30, 60, 120, 240, 480, 600, 900, 1200 }; static string Tempo(int s) { return s < 60 ? s + " s" : s / 60 + " min" + (s % 60 > 0 ? " " + s % 60 : ""); }
        static string TempoLongo(int s) { return s < 60 ? s + " segundos" : s == 60 ? "minuto" : s % 60 == 0 ? s / 60 + " minutos" : s / 60 + " min " + s % 60 + " s"; }
        bool fezClipes, esperaClipe; TextBlock clEstado, clDetalhe, clNota, clJanela, clTampa, clAviso; Ellipse clLuz; Button clLiga, clTecla, clPasta; RadioButton[] clSons;

        void QuadroClipes()
        {
            if (fezClipes) return; fezClipes = true; var s = Quadro("quadroClipes", "nivel3", "Só o que importa vira vídeo", null);
            // o filme do jogo passando
            var filme = new Grid { Height = 92, ClipToBounds = true, Margin = new Thickness(-26, 2, -26, 0) }; var pista = new Canvas(); var fila = new StackPanel { Orientation = Orientation.Horizontal }; var corre = new TranslateTransform(); fila.RenderTransform = corre; string[] fs = { "heroi1", "heroi3", "heroi2", "heroi5", "heroi4" }; const double Q = 112, V = 5 * (Q + 8);
            for (int i = 0; i < 15; i++) { var q = new Border { Width = Q, Height = 63, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 8, 0), Background = P("#1FFFFFFF") }; Pegar(fs[i % 5], (b, veio) => q.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }, 200); fila.Children.Add(q); }
            Canvas.SetTop(fila, 24); pista.Children.Add(fila); filme.Children.Add(pista);
            var por = new Grid(); por.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.36, GridUnitType.Star) }); por.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.64, GridUnitType.Star) }); filme.Children.Add(por);
            por.Children.Add(new Border { Margin = new Thickness(0, 18, 0, 0), Background = new LinearGradientBrush(Color.FromArgb(0xF7, 0x16, 0x16, 0x18), Color.FromArgb(0xA8, 0x16, 0x16, 0x18), 0) });
            por.Children.Add(Em(new Border { Width = 26, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0), Background = new LinearGradientBrush(Color.FromArgb(0x70, 0x16, 0x16, 0x18), Color.FromArgb(0xF7, 0x16, 0x16, 0x18), 0) }, 1));
            var janela = new Border { BorderBrush = P("#FF7A1A"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 19, 26, 0), Height = 73, VerticalAlignment = VerticalAlignment.Top }; por.Children.Add(Em(janela, 1)); var clarao = new Border { Background = P("#FF9A4D"), CornerRadius = new CornerRadius(10), Margin = janela.Margin, Height = 73, VerticalAlignment = VerticalAlignment.Top, Opacity = 0 }; por.Children.Add(Em(clarao, 1));
            clJanela = T("", 11.5, "#FFA14D", true); clJanela.Margin = new Thickness(2, 0, 0, 0); clJanela.VerticalAlignment = VerticalAlignment.Top; por.Children.Add(Em(clJanela, 1)); var vai = T("Descartado", 11.5, "#6E6E75"); vai.Margin = new Thickness(26, 0, 0, 0); vai.VerticalAlignment = VerticalAlignment.Top; por.Children.Add(vai); s.Children.Add(filme);
            // a tecla e o clipe pronto
            var linha = new Grid { Height = 46, Margin = new Thickness(0, 16, 0, 20) }; linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); linha.ColumnDefinitions.Add(new ColumnDefinition()); linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); clTampa = T("", 15, "#FFFFFF", true); clTampa.HorizontalAlignment = HorizontalAlignment.Center; clTampa.VerticalAlignment = VerticalAlignment.Center;
            var desce = new TranslateTransform(); var tampa = new Border { MinWidth = 46, Height = 40, Padding = new Thickness(13, 0, 13, 0), CornerRadius = new CornerRadius(9), Background = new LinearGradientBrush(Color.FromRgb(0x38, 0x38, 0x3D), Color.FromRgb(0x29, 0x29, 0x2D), 90), BorderBrush = P("#33FFFFFF"), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top, Child = clTampa, RenderTransform = desce };
            var tecla = new Grid(); tecla.Children.Add(new Border { Height = 40, Margin = new Thickness(0, 5, 0, 0), CornerRadius = new CornerRadius(9), Background = P("#FF0C0C0E"), BorderBrush = P("#1FFFFFFF"), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top }); tecla.Children.Add(tampa); linha.Children.Add(tecla);
            var trilho = new Grid { Height = 2, Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center }; trilho.Children.Add(new Border { Background = P("#1FFFFFFF"), CornerRadius = new CornerRadius(1) }); var enche = new ScaleTransform(1, 1); trilho.Children.Add(new Border { Background = P("#FF7A1A"), CornerRadius = new CornerRadius(1), RenderTransform = enche }); linha.Children.Add(Em(trilho, 1));
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(Icone("i_certo", 17, "#46C878")); sp.Children.Add(Lado(T("Clipe salvo", 13, "#EBEBEC", true), 9)); var feito = new Border { Height = 40, CornerRadius = new CornerRadius(10), Background = P("#2446C878"), BorderBrush = P("#4046C878"), BorderThickness = new Thickness(1), Padding = new Thickness(14, 0, 16, 0), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 0, 0), Child = sp }; linha.Children.Add(Em(feito, 2)); s.Children.Add(linha);
            // o estado de verdade e o botão
            s.Children.Add(new Border { Height = 1, Background = P("#1AFFFFFF"), Margin = new Thickness(0, 0, 0, 18) }); var est = new StackPanel { Orientation = Orientation.Horizontal }; clLuz = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Fill = P("#6E6E75") }; est.Children.Add(clLuz); est.Children.Add(clEstado = Lado(T("", 14.5, "#FFFFFF", true), 10)); s.Children.Add(est);
            clDetalhe = T("", 13, "#A0A0A7"); clDetalhe.TextWrapping = TextWrapping.Wrap; clDetalhe.LineHeight = 19; clDetalhe.MinHeight = 38; clDetalhe.Margin = new Thickness(0, 6, 0, 16); s.Children.Add(clDetalhe); clLiga = new Button { Height = 44, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(26, 0, 26, 0), CommandParameter = "clipesliga" }; s.Children.Add(clLiga);

            const double C = 6; lacos.Add(new Laco { Pagina = "clipes", Comecar = () =>
            {
                corre.BeginAnimation(TranslateTransform.XProperty, Reta(15, 0, 0, 15, -V)); desce.BeginAnimation(TranslateTransform.YProperty, Ciclo(C, 0, 0, 2, 0, 2.1, 4, 2.22, 4, 2.45, 0, C, 0)); clarao.BeginAnimation(UIElement.OpacityProperty, Ciclo(C, 0, 0, 2.05, 0, 2.15, 0.5, 2.9, 0, C, 0));
                enche.BeginAnimation(ScaleTransform.ScaleXProperty, Ciclo(C, 0, 0, 2.1, 0, 2.7, 1, C - 0.35, 1, C, 0)); feito.BeginAnimation(UIElement.OpacityProperty, Ciclo(C, 0, 0, 2.6, 0, 2.9, 1, C - 0.35, 1, C, 0));
            }, Parar = () => { corre.BeginAnimation(TranslateTransform.XProperty, null); desce.BeginAnimation(TranslateTransform.YProperty, null); clarao.BeginAnimation(UIElement.OpacityProperty, null); enche.BeginAnimation(ScaleTransform.ScaleXProperty, null); feito.BeginAnimation(UIElement.OpacityProperty, null); } });

            // as escolhas
            var a = Achar<StackPanel>("clAjustes"); var c = Clipes.Cfg; Escolha(a, "i_reiniciar", "Quanto tempo guardar", DURACOES.Select(Tempo).ToArray(), Array.IndexOf(DURACOES, c.Segundos), i => Clipes.Mudar(x => x.Segundos = DURACOES[i]), 2);
            Escolha(a, "i_janela", "O que gravar", new[] { "Só jogos", "Tela toda" }, c.Tela ? 1 : 0, i => { Clipes.Mudar(x => x.Tela = i == 1); SonsDaTela(); });
            Escolha(a, "i_imagem", "Qualidade", new[] { "Leve", "Normal", "Alta" }, c.Nivel, i => Clipes.Mudar(x => x.Nivel = i)); int[] sons = Clipes.SomDoJogo ? new[] { 1, 2, 0 } : new[] { 2, 0 };
            clSons = Escolha(a, "i_gravar", "Som", Clipes.SomDoJogo ? new[] { "Só do jogo", "Do PC todo", "Sem som" } : new[] { "Do PC todo", "Sem som" }, Math.Max(0, Array.IndexOf(sons, c.Som)), i => Clipes.Mudar(x => x.Som = sons[i])); SonsDaTela();
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.42, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) }); g.ColumnDefinitions.Add(new ColumnDefinition()); clTecla = new Button { Style = (Style)Raiz.FindResource("Escuro"), Height = 38, Padding = new Thickness(8, 0, 8, 0) }; clTecla.Click += (o, e) => { e.Handled = true; EsperarClipe(!esperaClipe); }; System.Windows.Automation.AutomationProperties.SetName(clTecla, "Tecla que salva o clipe");
            clPasta = new Button { Style = (Style)Raiz.FindResource("Escuro"), Height = 38, Padding = new Thickness(10, 0, 10, 0), CommandParameter = "clipesmudapasta" }; System.Windows.Automation.AutomationProperties.SetName(clPasta, "Pasta dos clipes"); g.Children.Add(Rotulado("i_teclado", "Tecla", clTecla)); g.Children.Add(Em(Rotulado("i_pasta", "Pasta", clPasta), 2)); a.Children.Add(g);
            clNota = T("", 12, "#8C8C92"); clNota.TextWrapping = TextWrapping.Wrap; clNota.LineHeight = 17; clNota.Margin = new Thickness(0, 14, 0, 0); a.Children.Add(clNota); clAviso = T("", 12, "#FFA14D"); clAviso.TextWrapping = TextWrapping.Wrap; clAviso.LineHeight = 17; clAviso.Margin = new Thickness(0, 14, 0, 0); clAviso.Visibility = Visibility.Collapsed; a.Children.Add(clAviso);
            Raiz.PreviewKeyDown += (o, e) => { if (esperaClipe && Pagina == "clipes") TeclaDoClipe(e); }; Achar<StackPanel>("p_clipes").PreviewMouseDown += (o, e) => { if (esperaClipe && !DentroDe(e.OriginalSource as DependencyObject, clTecla)) EsperarClipe(false); }; Acertar();
        }
        StackPanel Rotulado(string icone, string nome, UIElement o) { var s = new StackPanel(); var t = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) }; t.Children.Add(Icone(icone, 15, "#8C8C92")); t.Children.Add(Lado(T(nome, 12.5, "#A0A0A7"), 8)); s.Children.Add(t); s.Children.Add(o); return s; }
        void SonsDaTela() { if (clSons == null || clSons.Length < 3) return; bool t = Clipes.Cfg.Tela; clSons[0].IsEnabled = !t; if (t && clSons[0].IsChecked == true) clSons[1].IsChecked = true; } // com a tela toda não há um programa só para ouvir
        RadioButton[] Escolha(StackPanel onde, string icone, string nome, string[] ops, int atual, Action<int> mudar, int linhas = 1)
        {
            var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = linhas, Margin = new Thickness(-3, linhas > 1 ? -3 : 0, -3, linhas > 1 ? -3 : 0) }; var rs = new RadioButton[ops.Length]; for (int i = 0; i < ops.Length; i++) { int k = i; var r = new RadioButton { Style = (Style)Raiz.FindResource("Aba"), GroupName = "cl_" + nome, Content = ops[i], Height = 38, Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(3, linhas > 1 ? 3 : 0, 3, linhas > 1 ? 3 : 0), IsChecked = i == atual }; rs[i] = r; System.Windows.Automation.AutomationProperties.SetName(r, nome + ": " + ops[i]); r.Checked += (s, e) => { mudar(k); EstadoClipes(false); }; g.Children.Add(r); }
            var p = Rotulado(icone, nome, g); p.Margin = new Thickness(0, 0, 0, 20); onde.Children.Add(p); return rs;
        }

        // ------------------------------------------------------------ a tecla
        void EsperarClipe(bool sim) { esperaClipe = sim; clAviso.Visibility = Visibility.Collapsed; clNota.Visibility = Visibility.Visible; clTecla.Content = sim ? "Aperte a tecla" : Clipes.TeclaAtual; if (sim) clTecla.Focus(); }
        void TeclaDoClipe(KeyEventArgs e)
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key; e.Handled = true; if (k == Key.Escape) { EsperarClipe(false); return; } if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin) return;
            var m = Keyboard.Modifiers; int mod = ((m & ModifierKeys.Alt) != 0 ? 1 : 0) | ((m & ModifierKeys.Control) != 0 ? 2 : 0) | ((m & ModifierKeys.Shift) != 0 ? 4 : 0), vk = KeyInterop.VirtualKeyFromKey(k); string n = Clipes.NomeTecla(vk, mod), porque = null;
            if (n == null) porque = k == Key.F12 ? "A F12 é a tecla de foto da Steam. Escolha outra." : "Essa tecla não serve: use de F1 a F11, uma do teclado numérico ou uma combinação com Ctrl ou Alt."; else if (mod == 0 && n.StartsWith("F") && Pros.UsoDaTecla(n) != null) porque = "A tecla " + n + " já tem função no seu CS2. Escolha outra."; else if (mod == 0 && n == Pros.Perfis.tecla && Pros.Mexeu) porque = "A tecla " + n + " já atualiza a config dos pros no jogo. Escolha outra.";
            if (porque != null) { clAviso.Text = porque; clAviso.Visibility = Visibility.Visible; clNota.Visibility = Visibility.Collapsed; return; }
            Clipes.Mudar(x => { x.Tecla = vk; x.Mod = mod; }); EsperarClipe(false); EstadoClipes(false);
        }

        // ------------------------------------------------------------ o que está acontecendo
        string clEra;
        public void EstadoClipes(bool testando)
        {
            if (!fezClipes) return; var c = Clipes.Cfg; string e = testando ? "testando" : Clipes.Estado(), tecla = Clipes.TeclaAtual, chave = e + "|" + c.Ligado + tecla + c.Segundos + "," + c.Nivel + "," + c.Som + "," + c.Tela + "," + c.Pasta; if (chave == clEra) return; clEra = chave; int i = e.IndexOf('|'); string que = i < 0 ? e : e.Substring(0, i), v = i < 0 ? "" : e.Substring(i + 1), cor = "#6E6E75", t, d;
            string ate = c.Segundos == 60 ? "o último minuto" : "os últimos " + TempoLongo(c.Segundos);
            if (que == "testando") { t = c.Ligado ? "Desligando…" : "Testando a placa de vídeo…"; d = "Leva poucos segundos."; cor = "#FFA14D"; }
            else if (!c.Ligado) { t = "Desligado"; d = c.Tela ? "Nada é gravado. Ligado, guarda sempre " + ate + " da tela, inclusive fora dos jogos, só neste PC." : "Nada roda no PC. Ligado, o gravador da própria placa de vídeo trabalha durante o jogo e custa um pouco de FPS."; }
            else if (que == "gravando") { t = c.Tela ? "Gravando a tela" : "Valendo" + (v == "" ? "" : ": " + v); d = "Aperte " + tecla + (c.Tela ? " a qualquer hora" : " no jogo") + " para salvar " + ate + "."; cor = "#46C878"; }
            else if (que == "erro") { cor = "#F0605A"; t = v == "tecla" ? "A tecla " + tecla + " está ocupada" : v == "espaco" ? "Falta espaço no disco" : c.Tela ? "Não deu para gravar a tela" : "Não deu para gravar este jogo"; d = v == "espaco" ? "Escolha menos tempo, uma qualidade mais leve ou uma pasta em outro disco." : v == "tecla" ? "Outro programa já usa essa tecla. Escolha outra aqui ao lado." : "A placa de vídeo recusou a gravação. Feche outros gravadores e " + (c.Tela ? "ligue de novo." : "abra o jogo de novo."); }
            else if (c.Tela) { t = "Começando…"; d = "O replay da tela entra em poucos segundos."; cor = "#FF7A1A"; }
            else { t = "Pronto, esperando um jogo"; d = "No jogo, aperte " + tecla + " para salvar " + ate + ". Funciona com o app fechado e volta junto com o Windows."; cor = "#FF7A1A"; }
            clLuz.Fill = P(cor); clEstado.Text = t; clDetalhe.Text = d; clLiga.Content = c.Ligado ? "Desligar" : "Ligar o replay"; clLiga.Style = (Style)Raiz.FindResource(c.Ligado ? "Escuro" : "Acento"); clLiga.Tag = c.Ligado ? null : Raiz.FindResource("i_gravar"); clLiga.IsEnabled = !testando;
            clJanela.Text = c.Segundos == 60 ? "Último minuto" : "Últimos " + TempoLongo(c.Segundos); clTampa.Text = tecla; if (!esperaClipe) clTecla.Content = tecla; string pasta = System.IO.Path.GetFileName(c.Pasta.TrimEnd('\\')); clPasta.Content = pasta == "" ? c.Pasta : pasta; clPasta.ToolTip = c.Pasta;
double fita = Clipes.Fita(c); bool cabe = Clipes.Cabe(c); string raiz = (System.IO.Path.GetPathRoot(c.Pasta) ?? "").TrimEnd('\\');
            clNota.Text = !cabe ? "Falta espaço em " + raiz + ": essa escolha pede " + Clipes.Tamanho(fita + Clipes.Megas(c) + 525) + " livres e há " + Clipes.Tamanho(Clipes.LivreMB(c.Pasta)) + "." : new[] { "1280 x 720", "1920 x 1080", "Até 2560 x 1440" }[c.Nivel] + " a 60 quadros por segundo. O vídeo fica com uns " + Clipes.Tamanho(Clipes.Megas(c)) + "." + (fita > 0 ? " Ligado, o replay reserva " + Clipes.Tamanho(fita) + " em " + raiz + " e devolve ao desligar." : ""); clNota.Foreground = P(cabe ? "#8C8C92" : "#FFA14D");
        }

        // ------------------------------------------------------------ os vídeos salvos
        string clLista; public const int MAX_CLIPES = 24;
        public void ListarClipes()
        {
            var todos = Clipes.Lista(); double total = Achar<ScrollViewer>("rolagem").ActualWidth - 60; if (total < 400) total = 950; string chave = total + "|" + string.Join("|", todos.Select(x => x.Arquivo)); if (chave == clLista) return; bool abriu = clLista == null; clLista = chave;
            var g = Achar<Grid>("clLista"); g.Children.Clear(); Ver("btnClPasta", todos.Count > 0); Texto("clTitulo", todos.Count > 1 ? "Seus clipes: " + todos.Count : "Seus clipes");
            if (todos.Count == 0)
            {
                var v = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; var ic = Icone("i_play", 26, "#4A4A50"); ic.HorizontalAlignment = HorizontalAlignment.Center; v.Children.Add(ic); var t = T("Nenhum clipe ainda", 14, "#C8C8CE", true); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 12, 0, 4); v.Children.Add(t); var d = T("O que você salvar no jogo aparece aqui, pronto para assistir e mandar para os amigos.", 13, "#8C8C92"); d.HorizontalAlignment = HorizontalAlignment.Center; v.Children.Add(d);
                g.Children.Add(new Rectangle { RadiusX = 12, RadiusY = 12, Stroke = P("#26FFFFFF"), StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection { 4, 3.5 }, Height = 150 }); g.Children.Add(v); return;
            }
            int col = total > 1300 ? 4 : 3; double w = Math.Floor((total + 14) / col) - 14, h = Math.Floor(w * 9 / 16); var p = new WrapPanel { Margin = new Thickness(0, 0, -14, 0) }; g.Children.Add(p); int k = 0; var falta = new List<KeyValuePair<Clipes.Clipe, Action<BitmapSource>>>();
            foreach (var c in todos.Take(MAX_CLIPES)) { var b = Cartaz(c, w, h, falta); p.Children.Add(b); Aparecer(b, k++, abriu); } if (todos.Count > MAX_CLIPES) { var m = T("Os outros " + (todos.Count - MAX_CLIPES) + " estão na pasta.", 12.5, "#8C8C92"); m.Width = total; p.Children.Add(m); }
            // as miniaturas vêm do Windows, uma por vez e fora da tela
            var th = new System.Threading.Thread(() => { foreach (var x in falta) { if (clLista != chave) return; double s = Clipes.Duracao(x.Key.Arquivo); var f = Clipes.Miniatura(x.Key.Arquivo, 480); x.Key.Segundos = s; var y = x; Raiz.Dispatcher.BeginInvoke(new Action(() => y.Value(f)), DispatcherPriority.Background); } }) { IsBackground = true }; th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start();
        }
        Grid Cartaz(Clipes.Clipe c, double w, double h, List<KeyValuePair<Clipes.Clipe, Action<BitmapSource>>> falta)
        {
            var fora = new Grid { Width = w, Height = h, Margin = new Thickness(0, 0, 14, 14) }; var d = new Grid { Width = w, Height = h }; d.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = P("#1B1B1E") }); var foto = new Border { CornerRadius = new CornerRadius(9), Margin = new Thickness(1), Opacity = 0 }; d.Children.Add(foto);
            d.Children.Add(new Border { CornerRadius = new CornerRadius(10), BorderBrush = P("#1FFFFFFF"), BorderThickness = new Thickness(1), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x26, 0x0A, 0x0A, 0x0C), 0), new GradientStop(Color.FromArgb(0x30, 0x0A, 0x0A, 0x0C), 0.5), new GradientStop(Color.FromArgb(0xEB, 0x0A, 0x0A, 0x0C), 1) }, 90) });
            var bola = new Grid { Width = 44, Height = 44, Margin = new Thickness(0, 0, 0, 18) }; bola.Children.Add(new Ellipse { Fill = P("#B3141416"), Stroke = P("#40FFFFFF"), StrokeThickness = 1 }); var pl = Icone("i_play", 15, "#FFFFFF"); pl.Margin = new Thickness(3, 0, 0, 0); bola.Children.Add(pl); d.Children.Add(bola);
            var dura = T("", 11, "#FFFFFF", true); var selo = new Border { CornerRadius = new CornerRadius(5), Background = P("#CC0C0C0E"), Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Child = dura, Visibility = Visibility.Collapsed }; d.Children.Add(selo);
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 82, 12) }; s.Children.Add(T(c.Jogo, 13.5, "#FFFFFF", true)); var q = T(Quando(c.Quando) + "  ·  " + Math.Max(1, (int)Math.Round(c.Bytes / 1048576.0)) + " MB", 11.5, "#B9B9BF"); q.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(q); d.Children.Add(s);
            var b = new Button { Style = (Style)Raiz.FindResource("Solto"), Content = d, CommandParameter = "clipever:" + c.Arquivo }; System.Windows.Automation.AutomationProperties.SetName(b, "Assistir ao clipe de " + c.Jogo + ", " + Quando(c.Quando)); fora.Children.Add(b);
            var bs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 9, 10) }; foreach (var x in new[] { new[] { "i_pasta", "clipeonde", "Mostrar na pasta" }, new[] { "i_lixo", "clipeapaga", "Mandar para a Lixeira" } }) { var n = new Button { Style = (Style)Raiz.FindResource("SoIcone"), Tag = Raiz.FindResource(x[0]), FontSize = 15, Width = 32, Height = 32, Foreground = P("#C8C8CE"), ToolTip = x[2], CommandParameter = x[1] + ":" + c.Arquivo }; System.Windows.Automation.AutomationProperties.SetName(n, x[2]); bs.Children.Add(n); } fora.Children.Add(bs);
            falta.Add(new KeyValuePair<Clipes.Clipe, Action<BitmapSource>>(c, f => { if (c.Segundos >= 1) { dura.Text = (int)c.Segundos / 60 + ":" + ((int)c.Segundos % 60).ToString("00"); selo.Visibility = Visibility.Visible; } if (f == null) return; foto.Background = new ImageBrush(f) { Stretch = Stretch.UniformToFill }; Animar(foto, UIElement.OpacityProperty, 1, 0.3); })); return fora;
        }
        static string Quando(DateTime d) { var h = DateTime.Now.Date; return (d.Date == h ? "Hoje" : d.Date == h.AddDays(-1) ? "Ontem" : d.ToString(d.Year == h.Year ? "dd/MM" : "dd/MM/yyyy")) + " às " + d.ToString("HH:mm"); }
    }
}
