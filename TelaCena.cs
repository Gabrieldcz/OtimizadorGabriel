// Páginas "Ranking" e "Notícias" de CS2. Só desenham: quem busca na internet é o Cena.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace REIOtimizador
{
    public partial class Tela8
    {
        static string Milhar(int n) { return n.ToString("N0", new System.Globalization.CultureInfo("pt-BR")); }
        void Abas(string onde, string grupo, IEnumerable<KeyValuePair<string, string>> l, string atual)
        {
            var s = Achar<StackPanel>(onde); var k = l.ToList(); if (!s.Children.OfType<RadioButton>().Select(r => (string)r.Content).SequenceEqual(k.Select(x => x.Value))) { s.Children.Clear(); foreach (var x in k) s.Children.Add(new RadioButton { Style = (Style)Raiz.FindResource("Aba"), GroupName = grupo, Content = x.Value, CommandParameter = grupo + ":" + x.Key }); }
            foreach (RadioButton r in s.Children) { bool e = (string)r.CommandParameter == grupo + ":" + atual; if (r.IsChecked != e) r.IsChecked = e; }
        }
        static ColumnDefinition Coluna(double w) { return new ColumnDefinition { Width = w > 0 ? new GridLength(w) : new GridLength(1, GridUnitType.Star) }; }
        static T Em<T>(T x, int coluna) where T : UIElement { Grid.SetColumn(x, coluna); return x; }
        void Aparecer(FrameworkElement x, int n) { if (!Animado) return; x.Opacity = 0; x.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, Dur(0.35)) { BeginTime = TimeSpan.FromMilliseconds(35 * Math.Min(n, 14)) }); }

        // página sem nada para mostrar: um quadro com foto e o que está havendo
        void Vazia(StackPanel onde, string titulo, string texto, string comando)
        {
            var g = new Grid { Height = 420 }; g.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = new ImageBrush(Imagem("vazio")) { Stretch = Stretch.UniformToFill } }); g.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = P("#A60A0A0C") });
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; var a = T(titulo, 26, "#FFFFFF", true); a.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(a); var b = T(texto, 14, "#C8C8CE"); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 8, 0, 18); s.Children.Add(b);
            if (comando != null) s.Children.Add(new Button { Style = (Style)Raiz.FindResource("Escuro"), Content = "Tentar de novo", CommandParameter = comando, HorizontalAlignment = HorizontalAlignment.Center }); g.Children.Add(s); onde.Children.Add(g);
        }

        // ------------------------------------------------------------ ranking
        public string AbaRank { get; private set; }
        public void MostrarRanking(string aba, string estado)
        {
            var g = Cena.Tudo; var tops = Cena.Jogadores(); var abas = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("mundo", "Times do mundo"), new KeyValuePair<string, string>("americas", "Times das Américas") }; foreach (var t in tops) abas.Add(new KeyValuePair<string, string>(t.ano.ToString(), "Jogadores " + t.ano));
            if (aba == null || !abas.Any(a => a.Key == aba)) aba = "mundo"; bool trocou = aba != AbaRank; AbaRank = aba; Abas("rankAbas", "rank", abas, aba); var l = Achar<StackPanel>("rankLista"); l.Children.Clear(); var top = tops.FirstOrDefault(t => t.ano.ToString() == aba);
            if (top != null)
            {
                int falta = 20 - top.lista.Count; Texto("rankTitulo", "Melhores jogadores de " + top.ano); Texto("rankInfo", estado ?? (falta > 0 ? "Top 20 da HLTV. Ela revela um nome por dia, do 20º ao 1º. " + (falta == 1 ? "Falta 1." : "Faltam " + falta + ".") : "Top 20 da HLTV, a lista mais respeitada do cenário."));
                var w = new WrapPanel { Margin = new Thickness(0, 0, -12, 0) }; int proximo = top.lista.Count == 0 ? 20 : top.lista.Min(p => p.pos) - 1; double c = Math.Floor((Achar<ScrollViewer>("rolagem").ActualWidth - 48 - 14 + 12) / 5) - 12; if (c < 120) c = 170; int n = 0;
                if (proximo > 0)
                {
                    var g2 = new Grid { Width = c, Height = Math.Round(c * 1.16), Margin = new Thickness(0, 0, 12, 12) }; g2.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = P("#17171A"), BorderBrush = P("#33FF7A1A"), BorderThickness = new Thickness(1.5) }); var q = T("?", 76, "#4DFF7A1A", true); q.HorizontalAlignment = HorizontalAlignment.Center; q.VerticalAlignment = VerticalAlignment.Center; q.Margin = new Thickness(0, 0, 0, 24); g2.Children.Add(q);
                    var nu = T(proximo.ToString(), proximo <= 3 ? 40 : 28, "#7C7C82", true); nu.Margin = new Thickness(13, 6, 0, 0); nu.VerticalAlignment = VerticalAlignment.Top; nu.HorizontalAlignment = HorizontalAlignment.Left; g2.Children.Add(nu); var tx = T("Próximo a ser revelado", 12, "#8C8C92"); tx.VerticalAlignment = VerticalAlignment.Bottom; tx.Margin = new Thickness(13, 0, 8, 13); g2.Children.Add(tx); w.Children.Add(g2); if (trocou) Aparecer(g2, n++);
                }
                foreach (var p in top.lista)
                {
                    string id = Simples(p.nome); var j = Pros.Achar(id); var r = Retrato(id, p.nome, p.time, c, Math.Round(c * 1.16)); var num = T(p.pos.ToString(), p.pos <= 3 ? 40 : 28, p.pos <= 3 ? "#FF8A32" : "#FFFFFF", true); num.Margin = new Thickness(13, 6, 0, 0); num.VerticalAlignment = VerticalAlignment.Top; num.HorizontalAlignment = HorizontalAlignment.Left; r.Children.Add(num);
                    var t = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(13, 0, 8, 11) }; t.Children.Add(T(p.nome, 17, "#FFFFFF", true)); t.Children.Add(T(p.time ?? "", 12, "#B9B9BF")); r.Children.Add(t);
                    var b = new Button { Style = (Style)Raiz.FindResource("Solto"), Content = r, Margin = new Thickness(0, 0, 12, 12), IsHitTestVisible = j != null, Focusable = j != null }; System.Windows.Automation.AutomationProperties.SetName(b, p.pos + "º, " + p.nome); if (j != null) { b.CommandParameter = "verpro:" + id; b.ToolTip = "Ver a config de " + p.nome; } w.Children.Add(b); if (trocou) Aparecer(b, n++);
                }
                l.Children.Add(w); return;
            }
            var ts = aba == "mundo" ? g.times : g.timesAm; Texto("rankTitulo", aba == "mundo" ? "Melhores times do mundo" : "Melhores times das Américas"); Texto("rankInfo", estado ?? (ts.Count == 0 ? "" : "Ranking oficial da Valve de " + g.dia + ". Ela publica um novo todo mês e ele aparece aqui sozinho.")); if (ts.Count == 0) { Texto("rankInfo", "Ranking oficial da Valve"); bool busca = estado != null && estado.StartsWith("Buscando"); Vazia(l, busca ? "Buscando o ranking…" : "Sem internet agora", busca ? "Leva poucos segundos." : "O ranking aparece quando ela voltar.", busca ? null : "ranking"); return; }
            var pod = new Grid { Margin = new Thickness(0, 0, 0, 12) }; for (int i = 0; i < 3; i++) pod.ColumnDefinitions.Add(Coluna(0)); int k = 0;
            foreach (var t in ts.Take(3))
            {
                var cor = (Color)ColorConverter.ConvertFromString(CorDo(t.nome)); var q = new Grid { Height = 176, Margin = new Thickness(k == 0 ? 0 : 6, 0, k == 2 ? 0 : 6, 0) }; q.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = P("#1C1C1F") }); q.Children.Add(new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(k == 0 ? 2 : 1), BorderBrush = P(k == 0 ? "#FF7A1A" : "#1FFFFFFF"), Background = new LinearGradientBrush(Color.FromArgb(0xB0, cor.R, cor.G, cor.B), Color.FromArgb(0x10, cor.R, cor.G, cor.B), 25) });
                var e = Escudo(t.nome, 136); e.HorizontalAlignment = HorizontalAlignment.Right; e.Margin = new Thickness(0, 0, 10, 0); q.Children.Add(e); var x = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(20, 0, 0, 0), Width = 150 };
                x.Children.Add(T(t.pos + "º", 34, k == 0 ? "#FF8A32" : "#FFFFFF", true)); x.Children.Add(T(t.nome, 20, "#FFFFFF", true)); var li = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) }; li.Children.Add(T(Milhar(t.pts) + " pontos", 12.5, "#D2D2D7")); li.Children.Add(Subiu(t, new Thickness(10, 0, 0, 0))); x.Children.Add(li); var jo = T(t.jogadores, 11.5, "#B9B9BF"); jo.TextWrapping = TextWrapping.Wrap; x.Children.Add(jo); q.Children.Add(x); pod.Children.Add(Em(q, k)); if (trocou) Aparecer(q, k); k++;
            }
            l.Children.Add(pod); double maior = ts[0].pts;
            foreach (var t in ts.Skip(3))
            {
                var r = new Grid { Height = 50 }; foreach (var w in new double[] { 46, 52, 50, 168, 0, 190 }) r.ColumnDefinitions.Add(Coluna(w)); Action<FrameworkElement, int> por = (x, i) => { x.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(Em(x, i)); };
                var n = T(t.pos.ToString(), 16, "#FFFFFF", true); n.Margin = new Thickness(14, 0, 0, 0); por(n, 0); por(Subiu(t, new Thickness(0)), 1); var es = Escudo(t.nome, 38); es.HorizontalAlignment = HorizontalAlignment.Left; por(es, 2); por(T(t.nome, 14.5, "#EBEBEC", true), 3); por(T(t.jogadores, 12.5, "#A0A0A7"), 4);
                var b = new Grid { Margin = new Thickness(16, 0, 14, 0) }; b.ColumnDefinitions.Add(Coluna(0)); b.ColumnDefinitions.Add(Coluna(50)); var tr = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = P("#2A2A2D"), VerticalAlignment = VerticalAlignment.Center }; b.Children.Add(tr); b.Children.Add(new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = P("#FF7A1A"), HorizontalAlignment = HorizontalAlignment.Left, Width = 108 * t.pts / maior, VerticalAlignment = VerticalAlignment.Center }); var pt = T(Milhar(t.pts), 13, "#EBEBEC"); pt.HorizontalAlignment = HorizontalAlignment.Right; b.Children.Add(Em(pt, 1)); por(b, 5);
                var f = new Border { CornerRadius = new CornerRadius(8), Background = P(k % 2 == 1 ? "#08FFFFFF" : "#00FFFFFF"), Child = r }; l.Children.Add(f); if (trocou) Aparecer(f, k); k++;
            }
        }
        FrameworkElement Subiu(Cena.Time t, Thickness m)
        {
            var s = T(t.mudou == 99 ? "novo" : t.mudou > 0 ? "▲ " + t.mudou : t.mudou < 0 ? "▼ " + -t.mudou : "=", 12, t.mudou > 0 ? "#4AD080" : t.mudou < 0 ? "#F05C5C" : "#7C7C82", true); s.Margin = m; s.VerticalAlignment = VerticalAlignment.Center; s.ToolTip = t.mudou == 99 ? "Não estava no ranking anterior" : t.mudou == 0 ? "Mesma posição do ranking anterior" : "Em relação ao ranking anterior"; return s;
        }

        // ------------------------------------------------------------ notícias
        public string AbaNot { get; private set; }
        static readonly string[] FOTO_NOT = { "heroi2", "nivel2", "imagem1", "heroi4", "nivel4", "heroi5", "imagem3", "nivel1", "heroi3" };
        public void MostrarNoticias(string aba, string estado)
        {
            var g = Cena.Tudo; aba = aba ?? AbaNot ?? "tudo"; bool trocou = aba != AbaNot; AbaNot = aba; Abas("notAbas", "not", new[] { new KeyValuePair<string, string>("tudo", "Tudo"), new KeyValuePair<string, string>("Dust2 Brasil", "Dust2 Brasil"), new KeyValuePair<string, string>("HLTV", "HLTV"), new KeyValuePair<string, string>("Counter-Strike 2", "Atualizações do jogo") }, aba);
            var l = Achar<StackPanel>("notLista"); l.Children.Clear(); var ns = g.noticias.Where(n => aba == "tudo" || n.fonte == aba).Take(aba == "tudo" ? 23 : 17).ToList(); Texto("notInfo", estado ?? (ns.Count == 0 ? "Nada por aqui ainda." : "Direto da HLTV, da Dust2 Brasil e da Valve. Clique para ler no site.")); if (ns.Count == 0) { Texto("notInfo", "HLTV, Dust2 Brasil e Valve"); bool busca = estado != null && estado.StartsWith("Buscando"); Vazia(l, busca ? "Buscando as notícias…" : estado != null ? "Sem internet agora" : "Nada por aqui ainda", busca ? "Leva poucos segundos." : "As notícias aparecem assim que o app conseguir buscar.", busca ? null : "noticias"); return; }
            var dest = ns.Take(8).FirstOrDefault(n => JogadorDa(n) != null && Imagem("pro_" + JogadorDa(n)) != null) ?? ns.Take(5).FirstOrDefault(n => TimeDa(n) != null) ?? ns[0]; ns.Remove(dest); ns.Insert(0, dest); ordem.Clear(); double total = Achar<ScrollViewer>("rolagem").ActualWidth - 48 - 14; if (total < 400) total = 950; double c = Math.Floor((total + 14) / 3) - 14; int k = 0;
            var topo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) }; topo.Children.Add(Manchete(ns[0], c * 2 + 14, 330, true, k)); if (trocou) Aparecer((FrameworkElement)topo.Children[0], k); k++; var lado = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
            foreach (var n in ns.Skip(1).Take(2)) { var b = Manchete(n, c, 158, false, k); b.Margin = new Thickness(0, 0, 0, k == 1 ? 14 : 0); lado.Children.Add(b); if (trocou) Aparecer(b, k); k++; } topo.Children.Add(lado); l.Children.Add(topo);
            var w = new WrapPanel { Margin = new Thickness(0, 0, -14, 0) }; foreach (var n in ns.Skip(3)) { var b = Manchete(n, c, 196, false, k); b.Margin = new Thickness(0, 0, 14, 14); w.Children.Add(b); if (trocou) Aparecer(b, k); k++; } l.Children.Add(w);
        }
        Button Manchete(Cena.Noticia n, double w, double h, bool grande, int i)
        {
            var g = new Grid { Width = w, Height = h }; var fundo = new Border { CornerRadius = new CornerRadius(10), Background = new ImageBrush(Imagem(FOTO_NOT[i % FOTO_NOT.Length])) { Stretch = Stretch.UniformToFill } }; g.Children.Add(fundo); if (n.foto != null) DaRede(n.foto, b => fundo.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top });
            string jog = JogadorDa(n), time = TimeDa(n); // quem está na notícia aparece no cartão: a foto, o adesivo dele ou o escudo do time
            if (jog != null || time != null)
            {
                g.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = P(jog != null && Imagem("pro_" + jog) != null ? "#660A0A0C" : "#990A0A0C") }); var foto = jog == null ? null : Imagem("pro_" + jog);
                if (foto != null) { double lf = Math.Min(w * 0.62, h * 1.02); g.Children.Add(new Border { Width = lf, HorizontalAlignment = HorizontalAlignment.Right, CornerRadius = new CornerRadius(0, 10, 10, 0), Background = new ImageBrush(foto) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }, OpacityMask = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 0) { EndPoint = new Point(0.45, 0) } }); }
                else { double lado = grande ? h * 0.72 : h * 0.6; FrameworkElement s0 = jog != null ? (FrameworkElement)Assinatura(jog, lado * 1.33, null) : Escudo(time, lado); s0.HorizontalAlignment = HorizontalAlignment.Right; s0.VerticalAlignment = VerticalAlignment.Top; s0.Margin = new Thickness(0, grande ? 16 : 5, grande ? 28 : 6, 0); g.Children.Add(s0); }
            }
            g.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x30, 0x0A, 0x0A, 0x0C), 0), new GradientStop(Color.FromArgb(0x70, 0x0A, 0x0A, 0x0C), 0.42), new GradientStop(Color.FromArgb(0xF2, 0x0A, 0x0A, 0x0C), 1) }, 90) });
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(grande ? 22 : 15, 0, grande ? 22 : 15, grande ? 20 : 13) }; var li = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) }; bool brasil = n.fonte == "Dust2 Brasil", valve = n.fonte == "Counter-Strike 2";
            li.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = P(brasil ? "#1E8A4C" : valve ? "#FF7A1A" : "#2D5F8F"), Padding = new Thickness(7, 2, 7, 3), Child = T(valve ? "Atualização do jogo" : n.fonte, 10.5, valve ? "#1A0E05" : "#FFFFFF", true) }); var q = T(Faz(n.quando) + (n.fonte == "HLTV" ? "  ·  em inglês" : ""), 11, "#C8C8CE"); q.Margin = new Thickness(9, 0, 0, 0); q.VerticalAlignment = VerticalAlignment.Center; li.Children.Add(q); s.Children.Add(li);
            var t = T(n.titulo, grande ? 24 : 14.5, "#FFFFFF", true); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = grande ? 30 : 19; t.MaxHeight = t.LineHeight * (grande ? 3 : 3); s.Children.Add(t); if ((grande || h > 180) && !string.IsNullOrEmpty(n.texto)) { var d = T(n.texto, grande ? 13 : 12, "#B9B9BF"); d.TextWrapping = TextWrapping.Wrap; d.LineHeight = 17; d.MaxHeight = 34; d.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(d); } g.Children.Add(s);
            var b2 = new Button { Style = (Style)Raiz.FindResource("Solto"), Content = g, CommandParameter = "ler:" + n.link, HorizontalAlignment = HorizontalAlignment.Left }; System.Windows.Automation.AutomationProperties.SetName(b2, n.titulo + ", " + n.fonte); return b2;
        }
        // quem é citado no título, escrito do mesmo jeito que ele usa; o título vem antes do resumo
        static readonly Dictionary<string, string[]> ordem = new Dictionary<string, string[]>();
        static bool Cita(string t, string nome) { return System.Text.RegularExpressions.Regex.IsMatch(t, @"(?<![\w.-])" + System.Text.RegularExpressions.Regex.Escape(nome) + @"(?![\w-])"); }
        static string[] Citados(Cena.Noticia n)
        {
            string[] r; if (ordem.TryGetValue(n.link, out r)) return r; string j = null, t = null; if (n.fonte != "Counter-Strike 2") foreach (var s in new[] { n.titulo, n.texto })
            {
                if (j == null) j = Pros.Todos.Select(x => x.nome).Concat(Cena.Jogadores().SelectMany(x => x.lista).Select(x => x.nome)).Distinct().Where(x => Cita(s, x)).OrderBy(x => s.IndexOf(x, StringComparison.Ordinal)).Select(Simples).FirstOrDefault(); if (t == null) t = ImagensCs2.TIMES.Keys.Where(x => Cita(s, x)).OrderBy(x => s.IndexOf(x, StringComparison.Ordinal)).FirstOrDefault(); if (j != null || t != null) break;
            }
            return ordem[n.link] = new[] { j, t };
        }
        static string JogadorDa(Cena.Noticia n) { return Citados(n)[0]; }
        static string TimeDa(Cena.Noticia n) { return Citados(n)[1]; }
        static string Faz(DateTime utc)
        {
            var d = DateTime.UtcNow - utc; if (d.TotalMinutes < 60) return "há " + Math.Max(1, (int)d.TotalMinutes) + " min"; if (d.TotalHours < 24) return "há " + (int)d.TotalHours + " h"; var l = utc.ToLocalTime(); int dias = (DateTime.Now.Date - l.Date).Days; return dias <= 1 ? "ontem" : dias < 7 ? "há " + dias + " dias" : l.ToString("dd/MM/yyyy");
        }

        // foto da notícia, guardada só na memória
        readonly Dictionary<string, BitmapSource> daRede = new Dictionary<string, BitmapSource>(); static readonly object filaRede = new object();
        void DaRede(string url, Action<BitmapSource> por)
        {
            BitmapSource b; if (daRede.TryGetValue(url, out b)) { if (b != null) por(b); return; }
            ThreadPool.QueueUserWorkItem(o =>
            {
                BitmapSource x = null; try { byte[] d; lock (filaRede) d = Cena.Bytes(url, 4000000); var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = new MemoryStream(d); i.DecodePixelWidth = 640; i.EndInit(); i.Freeze(); x = i; } catch { }
                Raiz.Dispatcher.BeginInvoke(new Action(() => { if (x == null) return; if (daRede.Count > 60) daRede.Clear(); daRede[url] = x; por(x); }));
            });
        }
    }
}
