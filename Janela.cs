// Janela principal: menu lateral, uma página por categoria e um botão por otimização que aplica na hora.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace REIOtimizador
{
    public partial class Janela : Form
    {
        public const string Versao = "6.0";

        Analise an; Estado est; List<Item> itens = new List<Item>();
        bool continuar, ocupado, pontoFeito;
        readonly string captura; // modo de conferência visual: salva cada página em PNG e fecha (só com --simular)
        readonly bool autoteste; // com --captura: liga e desfaz cada otimização pelo mesmo caminho dos botões

        // estrutura
        Panel lateral, principal, cabecalho, faixa, faixaNovos, rodape, corpo;
        Label lblNovos; Botao btnNovos, btnDepoisNovos; string novidades;
        Label lblTitulo, lblSub, lblStatus, lblFaixa, lblVersao;
        BarraProgresso barra;
        Notificacao aviso;
        Botao btnAcaoA, btnAcaoB, btnReiniciar;
        readonly Dictionary<string, ItemMenu> menu = new Dictionary<string, ItemMenu>();
        readonly Dictionary<string, Panel> paginas = new Dictionary<string, Panel>();
        readonly List<CartaoOtim> cartoes = new List<CartaoOtim>();
        string atual;

        // início
        FichaPc fichaPc; string[][] linhasPc = new string[0][]; Cartao cPc, cSit, cBios; Label lblBios, lblUmClique, lblAoVivo;
        PainelNivel nivel; Grafico gCpu, gRam, gGpu;
        Bloco bRecomendado, bJogos, bMaximo, bCompleta;
        // teste
        Cartao cComo, cRes; TextBox txtJogo; Botao btnEscolher, btnLimparJogo, btnAntes, btnDepois, btnCancelar, btnCs2; string cs2Exe; Label lblComo, lblJogo, lblAviso; ListView lvRes;
        // backup e registro
        Cartao cBackup; Label lblBackup; Botao btnDesfazerTudo, btnPasta, btnPonto, btnRelatorio; TextBox txtLog;

        static readonly string[][] Paginas = {
            new[] { "inicio", "Início", "", "Visão geral do PC e otimização com 1 clique." },
            new[] { Catalogo.ENE, Catalogo.ENE, "", "Plano de energia, timer e prioridade de CPU." },
            new[] { Catalogo.GPU, Catalogo.GPU, "", "Placa de vídeo, tela cheia e jogos." },
            new[] { Catalogo.RED, Catalogo.RED, "", "Menos atraso no jogo online." },
            new[] { Catalogo.PER, Catalogo.PER, "", "Mouse, teclado, áudio e USB." },
            new[] { Catalogo.INT, Catalogo.INT, "", "Animações e efeitos do Windows." },
            new[] { Catalogo.SIS, Catalogo.SIS, "", "Serviços e recursos do Windows que pesam." },
            new[] { Catalogo.PRIV, Catalogo.PRIV, "\uE72E", "Telemetria, anúncios, Copilot e o que o Windows roda sem você pedir." },
            new[] { Catalogo.LIMP, Catalogo.LIMP, "", "Apaga arquivos inúteis. Não tem desfazer." },
            new[] { "inicializacao", "Inicialização", "", "Programas que abrem sozinhos com o Windows." },
            new[] { "apps", "Remover bloatware", "", "Apps e programas que vêm de fábrica ou entram sozinhos e quase ninguém usa." },
            new[] { "teste", "Teste de desempenho", "", "Mede antes e depois para mostrar o ganho real." },
            new[] { "busca", "Busca", "", "Otimizações de todas as categorias que combinam com o que você digitou." },
            new[] { "registro", "Backup e registro", "", "Desfazer tudo, ponto de restauração e o que o app fez." } };

        public Janela(string[] args)
        {
            continuar = args.Contains("--continuar");
            var cap = args.FirstOrDefault(a => a.StartsWith("--captura="));
            if (cap != null && Core.Simular) captura = cap.Substring(10).Trim('"');
            autoteste = captura != null && args.Contains("--autoteste");
            // conferência visual em outra escala de tela: --escala=1.5 (só com --captura)
            var esc = captura == null ? null : args.FirstOrDefault(a => a.StartsWith("--escala="));
            float fe;
            if (esc != null && float.TryParse(esc.Substring(9), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fe) && fe >= 1 && fe <= 3) Tema.Iniciar(96f * fe, fe);
            else using (var g = CreateGraphics()) Tema.Iniciar(g.DpiX);

            Text = "Otimizador Gabriel " + Versao + (Core.Simular ? "  —  MODO SIMULAÇÃO (nada é alterado)" : "");
            BackColor = Tema.Fundo; ForeColor = Tema.Texto; Font = Tema.Corpo; DoubleBuffered = true;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(Tema.P(1200), area.Width), Math.Min(Tema.P(780), area.Height));
            MinimumSize = new Size(Math.Min(Tema.P(980), area.Width), Math.Min(Tema.P(620), area.Height));
            // o CreateGraphics acima já criou a janela, e aí o CenterScreen não vale mais: em tela pequena o rodapé nascia fora
            StartPosition = FormStartPosition.Manual; Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            // conferência visual: a janela abre fora da tela para não atrapalhar quem está usando o PC
            if (captura != null) { StartPosition = FormStartPosition.Manual; Location = new Point(-Width - 4000, 0); ShowInTaskbar = false; }
            // conferência visual em tela menor: --tamanho=1024x600
            var tam = captura == null ? null : args.FirstOrDefault(a => a.StartsWith("--tamanho="));
            if (tam != null)
            {
                var pt = tam.Substring(10).Split('x'); int tw, th;
                if (pt.Length == 2 && int.TryParse(pt[0], out tw) && int.TryParse(pt[1], out th)) { MinimumSize = new Size(Math.Min(MinimumSize.Width, tw), Math.Min(MinimumSize.Height, th)); Size = new Size(tw, th); Location = new Point(-tw - 4000, 0); }
            }

            MontarEstrutura();
            MontarMoldura();
            MontarInicio();
            MontarTeste();
            MontarRegistro();
            MontarInicializacao();
            MontarDebloat();
            MontarBusca(Tema.P(80));
            Ir("inicio");

            Core.Progresso = (t, pct) =>
            {
                if (t != null) Status(t, pct);
                UI(() => { bool b = t != null; if (btnCancelar.Visible != b) { btnCancelar.Visible = b; btnCancelar.Enabled = true; } });
            };
            Tela.Confirmar = ConfirmarTela;
            Core.OnLog = s => { try { BeginInvoke(new Action(() => { if (txtLog.TextLength > 400000) txtLog.Clear(); txtLog.AppendText(s + "\r\n"); })); } catch { } };
            Shown += (s, e) =>
            {
                ActiveControl = null;
                new Thread(Preparar) { IsBackground = true }.Start();
                new Thread(LoopSensores) { IsBackground = true }.Start();
                new Thread(VerificarAtualizacao) { IsBackground = true }.Start();
            };
        }

        // procura versão nova na página de downloads do GitHub (em segundo plano; sem internet não faz nada)
        void VerificarAtualizacao()
        {
            if (captura != null) return;
            try
            {
                Thread.Sleep(4000); // deixa a análise do PC começar primeiro
                System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; // TLS 1.2
                // o link "latest" redireciona para a tag da versão mais nova (sem o limite de consultas da API)
                var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://github.com/Gabrieldcz/OtimizadorGabriel/releases/latest");
                req.Method = "HEAD"; req.AllowAutoRedirect = false; req.UserAgent = "OtimizadorGabriel/" + Versao; req.Timeout = 8000;
                string url;
                using (var r = (System.Net.HttpWebResponse)req.GetResponse()) url = r.Headers["Location"] ?? "";
                int i = url.LastIndexOf("/tag/");
                if (i < 0) return;
                string tag = Uri.UnescapeDataString(url.Substring(i + 5)).TrimStart('v', 'V');
                Version nova, esta;
                if (!Version.TryParse(tag, out nova) || !Version.TryParse(Versao, out esta) || nova <= esta) return;
                if (!url.StartsWith("https://github.com/")) return;
                Core.Log("Versão nova disponível: " + tag + " (" + url + ")");
                UI(() =>
                {
                    lblVersao.Text = "versão " + tag + " disponível  ›"; lblVersao.ForeColor = Tema.Destaque; lblVersao.Cursor = Cursors.Hand;
                    lblVersao.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + url + "\""); } catch { } }; // pelo Explorer: o navegador abre sem administrador
                    PosicionarAviso();
                    aviso.Mostrar("Versão " + tag + " disponível", "Clique em \"versão " + tag + " disponível\" no topo do menu para baixar.", Tema.Destaque, "");
                });
            }
            catch { }
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1; // barra de título escura (Win10 1809+ e Win11)
            try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
            try { DwmSetWindowAttribute(Handle, 19, ref on, 4); } catch { }
            AplicarMoldura();
        }

        void UI(Action a) { try { if (IsHandleCreated) BeginInvoke(a); } catch { } }

        Label Rotulo(string t, Font f, Color c, bool auto = true)
        {
            return new Label { Text = t, Font = f, ForeColor = c, BackColor = Color.Transparent, AutoSize = auto, UseMnemonic = false };
        }

        // ============================================================ estrutura (menu, cabeçalho, rodapé)
        void MontarEstrutura()
        {
            principal = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Fundo };
            lateral = new Panel { Dock = DockStyle.Left, Width = Tema.P(236), BackColor = Tema.Lateral };
            Controls.Add(principal); Controls.Add(lateral);

            // marca no topo do menu
            var logo = new PictureBox { Size = new Size(Tema.P(40), Tema.P(40)), Location = new Point(Tema.P(20), Tema.P(20)), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) logo.Image = new Bitmap(Image.FromStream(s)); }
            catch { try { logo.Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap(); } catch { } }
            var nome = Rotulo("Otimizador Gabriel", Tema.CorpoB, Tema.Texto); nome.Location = new Point(Tema.P(68), Tema.P(20));
            lblVersao = Rotulo("versão " + Versao, Tema.Pequena, Tema.Suave); lblVersao.Location = new Point(Tema.P(69), Tema.P(42));
            lateral.Controls.AddRange(new Control[] { logo, nome, lblVersao });
            lateral.Paint += (s, e) => { using (var p = new Pen(Tema.Linha)) e.Graphics.DrawLine(p, lateral.Width - 1, 0, lateral.Width - 1, lateral.Height); };

            int y = Tema.P(128); // em cima fica a busca
            foreach (var pg in Paginas)
            {
                if (pg[0] == "busca") continue; // a busca não tem item no menu: abre ao digitar
                if (pg[0] == "inicializacao") { y += Tema.P(10); var sep = new Panel { BackColor = Tema.Linha, Location = new Point(Tema.P(22), y), Size = new Size(lateral.Width - Tema.P(44), 1) }; lateral.Controls.Add(sep); itensMenu.Add(sep); y += Tema.P(11); }
                var mi = new ItemMenu(pg[1], pg[2]) { Location = new Point(0, y), Width = lateral.Width - 1 };
                string id = pg[0]; mi.Click += (s, e) => Ir(id);
                menu[id] = mi; lateral.Controls.Add(mi); itensMenu.Add(mi); y += mi.Height;
            }
            lateral.Layout += (s, e) => LayoutMenu();
            if (Core.Simular)
            {
                var sim = Rotulo("MODO SIMULAÇÃO\nnada é alterado no PC", Tema.PequenaB, Color.Black, false);
                sim.BackColor = Tema.Amarelo; sim.TextAlign = ContentAlignment.MiddleCenter; sim.Size = new Size(lateral.Width - Tema.P(40), Tema.P(40));
                lateral.Controls.Add(sim);
                lateral.Layout += (s, e) => sim.Location = new Point(Tema.P(20), lateral.ClientSize.Height - Tema.P(60));
            }

            // área da direita: corpo (preenche), rodapé, faixa de reinício e cabeçalho
            corpo = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Fundo };
            rodape = new Panel { Dock = DockStyle.Bottom, Height = Tema.P(34), BackColor = Tema.Lateral };
            faixa = new Panel { Dock = DockStyle.Top, Height = Tema.P(48), BackColor = Tema.Fundo, Visible = false };
            cabecalho = new Panel { Dock = DockStyle.Top, Height = Tema.P(70), BackColor = Tema.Fundo };
            principal.Controls.Add(corpo); principal.Controls.Add(rodape); principal.Controls.Add(faixa);
            faixaNovos = new Panel { Dock = DockStyle.Top, Height = Tema.P(48), BackColor = Tema.Fundo, Visible = false };
            principal.Controls.Add(faixaNovos); principal.Controls.Add(cabecalho);
            aviso = new Notificacao(); principal.Controls.Add(aviso);
            principal.Resize += (s, e) => PosicionarAviso();

            lblTitulo = Rotulo("", Tema.Titulo, Tema.Texto); lblTitulo.Location = new Point(Tema.P(28), Tema.P(4));
            lblSub = Rotulo("", Tema.Subtitulo, Tema.Suave); lblSub.Location = new Point(Tema.P(30), Tema.P(38));
            btnAcaoA = new Botao("Ativar todas", EstiloBotao.Primario) { Size = new Size(Tema.P(150), Tema.P(36)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            btnAcaoB = new Botao("Desfazer todas", EstiloBotao.Secundario) { Size = new Size(Tema.P(150), Tema.P(36)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            btnAcaoA.Click += (s, e) => AcaoPagina(true); btnAcaoB.Click += (s, e) => AcaoPagina(false);
            cabecalho.Controls.AddRange(new Control[] { lblTitulo, lblSub, btnAcaoA, btnAcaoB });
            cabecalho.Resize += (s, e) => PosicionarCabecalho();

            // faixa: "só vale depois de reiniciar"
            PaintEventHandler fundo = (s, e) =>
            {
                var onde = (Panel)s; var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var r = new RectangleF(Tema.P(28), 2, onde.Width - Tema.P(56), onde.Height - Tema.P(8));
                using (var p = Tema.Arredondado(r, Tema.P(6))) { using (var b = new SolidBrush(Color.FromArgb(52, 36, 20))) g.FillPath(b, p); using (var pen = new Pen(Tema.Accent2)) g.DrawPath(pen, p); }
            };
            faixa.Paint += fundo; faixaNovos.Paint += fundo;
            // faixa: jogo instalado depois, ou que o app passou a conhecer agora
            lblNovos = Rotulo("", Tema.Corpo, Tema.Texto, false); lblNovos.AutoEllipsis = true; lblNovos.BackColor = Color.FromArgb(52, 36, 20);
            btnNovos = new Botao("Aplicar agora", EstiloBotao.Primario) { Size = new Size(Tema.P(140), Tema.P(28)) };
            btnNovos.Click += (s, e) => Rodar("Aplicando nos jogos novos…", () => { Core.Log("> Jogos novos"); Otim.AplicarNovidades(an, itens); return Otim.Novidades() == null ? "Pronto: os jogos novos já estão com os ajustes." : "Parte não deu para aplicar. O motivo está em Backup e registro; jogo aberto é só fechar e tentar de novo."; }, true);
            btnDepoisNovos = new Botao("Agora não", EstiloBotao.Secundario) { Size = new Size(Tema.P(100), Tema.P(28)) };
            btnDepoisNovos.Click += (s, e) => Rodar("Guardando…", () => { Otim.Dispensar(); return "Certo. Se mudar de ideia, desligue e ligue a otimização em GPU & Jogos."; }, false);
            faixaNovos.Controls.AddRange(new Control[] { lblNovos, btnNovos, btnDepoisNovos });
            Action lugar = () =>
            {
                btnNovos.Location = new Point(faixaNovos.Width - Tema.P(36) - btnNovos.Width, (faixaNovos.Height - Tema.P(6) - btnNovos.Height) / 2 + 2);
                btnDepoisNovos.Location = new Point(btnNovos.Left - Tema.P(8) - btnDepoisNovos.Width, btnNovos.Top);
                int h = lblNovos.Font.Height + 2;
                lblNovos.SetBounds(Tema.P(44), (faixaNovos.Height - Tema.P(6) - h) / 2 + 1, Math.Max(10, btnDepoisNovos.Left - Tema.P(52)), h);
            };
            faixaNovos.Resize += (s, e) => lugar();
            lblFaixa = Rotulo("Algumas mudanças só passam a valer depois de reiniciar o PC.", Tema.Corpo, Tema.Texto);
            lblFaixa.BackColor = Color.FromArgb(52, 36, 20);
            btnReiniciar = new Botao("Reiniciar agora", EstiloBotao.Primario) { Size = new Size(Tema.P(140), Tema.P(28)), Icone = "" };
            btnReiniciar.Click += (s, e) => Reiniciar();
            faixa.Controls.AddRange(new Control[] { lblFaixa, btnReiniciar });
            faixa.Resize += (s, e) =>
            {
                lblFaixa.Location = new Point(Tema.P(44), (faixa.Height - Tema.P(6) - lblFaixa.Height) / 2 + 1);
                btnReiniciar.Location = new Point(faixa.Width - Tema.P(36) - btnReiniciar.Width, (faixa.Height - Tema.P(6) - btnReiniciar.Height) / 2 + 2);
            };

            // rodapé: barra fina + o que está acontecendo
            barra = new BarraProgresso { Dock = DockStyle.Top };
            lblStatus = Rotulo("Preparando…", Tema.Pequena, Tema.Suave, false);
            lblStatus.Dock = DockStyle.Fill; lblStatus.TextAlign = ContentAlignment.MiddleLeft; lblStatus.Padding = new Padding(Tema.P(26), 0, Tema.P(20), 0); lblStatus.AutoEllipsis = true;
            // Cancelar: aparece só enquanto um teste roda (o teste do jogo pode ficar esperando o F10)
            btnCancelar = new Botao("Cancelar", EstiloBotao.Secundario) { Size = new Size(Tema.P(110), Tema.P(26)), Visible = false, Dock = DockStyle.Right };
            btnCancelar.Click += (s, e) => { btnCancelar.Enabled = false; if (Core.Baixando) { Core.PararDownload = true; Status("Cancelando o download…", -1); return; } Status("Cancelando… (termina a etapa atual)", -1); new Thread(Testes.Cancelar) { IsBackground = true }.Start(); };
            var margemCancelar = new Panel { Dock = DockStyle.Right, Width = Tema.P(20), BackColor = Color.Transparent };
            rodape.Controls.Add(lblStatus); rodape.Controls.Add(btnCancelar); rodape.Controls.Add(margemCancelar); rodape.Controls.Add(barra);

            // uma página por categoria (os cartões entram depois da análise)
            foreach (var pg in Paginas)
            {
                var p = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Fundo, Visible = false, Padding = new Padding(Tema.P(28), Tema.P(4), Tema.P(28), Tema.P(20)) };
                paginas[pg[0]] = p; corpo.Controls.Add(p);
                Tema.Escurecer(p); // barra de rolagem escura quando a página precisa rolar
                if (Catalogo.Ordem.Contains(pg[0])) { var cat = pg[0]; p.Resize += (s, e) => LayoutCartoes(cat); }
            }
        }

        void PosicionarAviso()
        {
            aviso.PosFinalX = principal.ClientSize.Width - aviso.Width - Tema.P(24);
            aviso.Top = principal.ClientSize.Height - rodape.Height - aviso.Height - Tema.P(16);
            if (aviso.Visible) aviso.BringToFront();
        }

        // aviso no canto com o resultado de cada ação (cor e ícone conforme deu certo ou não)
        void Notificar(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            bool erro = msg.StartsWith("Erro") || msg.StartsWith("Não deu") || msg.StartsWith("Parte") || msg.StartsWith("O jogo escolhido não") || msg.Contains("não voltaram");
            bool neutro = msg.StartsWith("Teste cancelado") || msg.StartsWith("Nada ativo") || msg.StartsWith("Ainda não") || msg.Contains("já está ativo");
            string titulo = erro ? "Atenção" : neutro ? "Aviso" : "Concluído";
            PosicionarAviso();
            aviso.Mostrar(titulo, msg, erro ? Tema.Vermelho : neutro ? Tema.Suave : Tema.Verde, erro ? "" : neutro ? "" : "");
        }

        void Avisar(string msg) { Status(msg, -2); Notificar(msg); }
        // o motivo real, e não "veja no registro"
        static string Porque() { string m = Otim.UltimoMotivo; return string.IsNullOrEmpty(m) ? "Veja o motivo em Backup e registro." : char.ToUpper(m[0]) + m.Substring(1) + (m.EndsWith(".") ? "" : "."); }

        void PosicionarCabecalho()
        {
            int y = Tema.P(12);
            btnAcaoA.Location = new Point(cabecalho.Width - Tema.P(28) - btnAcaoA.Width, y);
            btnAcaoB.Location = new Point(btnAcaoA.Left - Tema.P(10) - btnAcaoB.Width, y);
        }

        void Ir(string id)
        {
            atual = id;
            foreach (var kv in menu) kv.Value.Selecionado = kv.Key == id;
            foreach (var kv in paginas) kv.Value.Visible = kv.Key == id;
            var pg = Paginas.First(p => p[0] == id);
            lblTitulo.Text = pg[1]; lblSub.Text = pg[3];
            bool cat = Catalogo.Ordem.Contains(id);
            btnAcaoA.Visible = cat || id == "inicializacao" || id == "apps"; btnAcaoB.Visible = cat && id != Catalogo.LIMP;
            btnAcaoA.Text = id == Catalogo.LIMP ? "Limpar tudo" : id == "inicializacao" ? "Atualizar lista" : id == "apps" ? "Remover sugeridos" : "Ativar todas";
            btnAcaoA.Estilo = id == "inicializacao" ? EstiloBotao.Secundario : EstiloBotao.Primario;
            btnAcaoA.Icone = id == Catalogo.LIMP ? "" : "";
            btnAcaoB.Icone = "";
            if (id == "inicializacao") { btnAcaoA.Icone = ""; LayoutInicializacao(); }
            if (id == "apps") { btnAcaoA.Icone = ""; LayoutDebloat(); AtualizarDebloat(); } else btnAcaoA.Enabled = !ocupado;
            PosicionarCabecalho();
            if (cat) LayoutCartoes(id);
            if (id == "registro") { AtualizarBackupInfo(); txtLog.SelectionStart = txtLog.TextLength; txtLog.ScrollToCaret(); } // o que interessa é o fim
        }

        // ============================================================ início
        void MontarInicio()
        {
            var p = paginas["inicio"];
            p.AutoScroll = true;
            cPc = new Cartao("Seu PC");
            fichaPc = new FichaPc { Location = new Point(Tema.P(16), Tema.P(40)) };
            fichaPc.Pecas.Add(new FichaPc.Peca { Icone = "\uE9F5", Nome = "Analisando", Valor = "Lendo as peças e configurações do PC…" });
            cPc.Controls.Add(fichaPc);

            cSit = new Cartao("Nível de otimização");
            nivel = new PainelNivel { Location = new Point(Tema.P(16), Tema.P(40)) };
            cSit.Controls.Add(nivel);

            // monitor ao vivo (atualiza a cada segundo)
            lblAoVivo = Rotulo("DESEMPENHO AO VIVO", Tema.PequenaB, Tema.Suave);
            gCpu = new Grafico("Processador", "") { Detalhe = Environment.ProcessorCount + " threads" };
            gRam = new Grafico("Memória RAM", "");
            gGpu = new Grafico("Placa de vídeo", "");

            lblUmClique = Rotulo("OTIMIZAR COM 1 CLIQUE", Tema.PequenaB, Tema.Suave);
            bRecomendado = new Bloco("Recomendado", "Liga tudo que é seguro e faz sentido para este PC, com o driver de vídeo mais novo e o overclock da placa.", "", true);
            bJogos = new Bloco("Só jogos", "Energia, GPU, rede e periféricos, mais o guardião que mantém tudo aplicado. Não mexe no resto do Windows.", "", false);
            bMaximo = new Bloco("Máximo", "O Recomendado e mais o visual simples do Windows e os navegadores leves, que mudam a aparência. Em PC fraco, os dois são iguais.", "", false);
            bCompleta = new Bloco("Completa com teste", "Mede antes, aplica o recomendado e mede de novo.", "", false);
            bRecomendado.Click += (s, e) => AtivarVarios(Catalogo.Recomendados(itens), "recomendado");
            bJogos.Click += (s, e) =>
            {
                var cats = new HashSet<string> { Catalogo.ENE, Catalogo.GPU, Catalogo.RED, Catalogo.PER };
                AtivarVarios(itens.Where(i => (cats.Contains(i.Categoria) || i.Id == "residentes") && Catalogo.UmClique(i)).ToList(), "só jogos");
            };
            bMaximo.Click += (s, e) => AtivarVarios(itens.Where(Catalogo.UmClique).ToList(), "máximo");
            bCompleta.Click += (s, e) => Completa();
            foreach (var b in new[] { bRecomendado, bJogos, bMaximo, bCompleta }) b.Enabled = false;

            cBios = new Cartao("Dicas para este PC (o app não muda isso sozinho)") { Visible = false };
            lblBios = Rotulo("", Tema.Corpo, Tema.Destaque, false); lblBios.Location = new Point(Tema.P(16), Tema.P(36));
            cBios.Controls.Add(lblBios);

            p.Controls.AddRange(new Control[] { cSit, cPc, lblAoVivo, gCpu, gRam, gGpu, lblUmClique, bRecomendado, bJogos, bMaximo, bCompleta, cBios });
            p.Resize += (s, e) => LayoutInicio();
        }

        // menu: itens de 40 px; em tela pequena (ou escala grande) encolhem até 22 px para tudo caber sem sobrepor
        readonly List<Control> itensMenu = new List<Control>();
        void LayoutMenu()
        {
            if (itensMenu.Count == 0) return;
            int topo = Tema.P(128), livre = lateral.ClientSize.Height - topo - (Core.Simular ? Tema.P(72) : Tema.P(12));
            int n = itensMenu.Count(c => c is ItemMenu), seps = itensMenu.Count - n;
            int h = Tema.P(40), sepH = Tema.P(21);
            if (n * h + seps * sepH > livre) { sepH = Tema.P(9); h = Math.Max(Tema.P(22), (livre - seps * sepH) / Math.Max(1, n)); }
            int y = topo;
            foreach (var c in itensMenu)
            {
                if (c is ItemMenu) { c.SetBounds(0, y, lateral.Width - 1, h); y += h; }
                else { c.SetBounds(Tema.P(22), y + (sepH - 1) / 2, lateral.Width - Tema.P(44), 1); y += sepH; }
            }
        }

        void LayoutInicio()
        {
            var p = paginas["inicio"];
            int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, gap = Tema.P(16);
            if (w < 100) return;
            int oy = p.AutoScrollPosition.Y, y = p.Padding.Top + oy;
            int wSit = Math.Max(Tema.P(250), w * 30 / 100), wPc = w - wSit - gap;
            // os dois cartões do topo têm a altura do que tiver mais conteúdo (nada é cortado)
            int hTopo = Math.Max(Tema.P(250), Tema.P(40) + Tema.P(16) + Math.Max(nivel.AlturaPara(wSit - Tema.P(32)), fichaPc.AlturaPara(wPc - Tema.P(32))));
            cSit.SetBounds(x0, y, wSit, hTopo);
            nivel.Size = new Size(wSit - Tema.P(32), hTopo - Tema.P(40) - Tema.P(12));
            cPc.SetBounds(x0 + wSit + gap, y, wPc, hTopo);
            fichaPc.Size = new Size(wPc - Tema.P(32), hTopo - Tema.P(40) - Tema.P(12));
            y += hTopo + Tema.P(22);

            lblUmClique.Location = new Point(x0, y); y += Tema.P(24);
            var bs = new[] { bRecomendado, bJogos, bMaximo, bCompleta };
            // 4 lado a lado; se ficarem estreitos demais (tela pequena ou escala grande), 2 x 2
            int colsB = (w - gap * 3) / 4 >= Tema.P(200) ? 4 : 2;
            int bw = (w - gap * (colsB - 1)) / colsB, bh = Math.Max(Tema.P(96), bs.Max(b => b.AlturaPara(bw)));
            for (int i = 0; i < 4; i++) bs[i].SetBounds(x0 + (i % colsB) * (bw + gap), y + (i / colsB) * (bh + gap), bw, bh);
            y += (4 / colsB) * (bh + gap) - gap + Tema.P(22);

            lblAoVivo.Location = new Point(x0, y); y += Tema.P(24);
            var gs = new[] { gCpu, gRam, gGpu };
            int gw = (w - gap * 2) / 3, gh = Tema.P(116);
            for (int i = 0; i < 3; i++) gs[i].SetBounds(x0 + i * (gw + gap), y, gw, gh);
            y += gh + Tema.P(20);
            if (cBios.Visible)
            {
                lblBios.MaximumSize = new Size(w - Tema.P(32), 0); lblBios.AutoSize = true;
                cBios.SetBounds(x0, y, w, lblBios.Height + Tema.P(52));
                y += cBios.Height + Tema.P(20);
            }
            // a barra de rolagem só aparece quando a janela é pequena demais para tudo
            p.AutoScrollMinSize = new Size(0, y - oy + p.Padding.Bottom - Tema.P(20));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        // lê CPU, RAM e GPU uma vez por segundo, e só quando alguém está olhando: com a janela atrás de um jogo, a cada 5 s; minimizada, em outra página ou no meio de uma tarefa, não lê
        void LoopSensores()
        {
            var s = new Sensores(); IntPtr eu = IntPtr.Zero; UI(() => eu = Handle);
            while (!IsDisposed)
            {
                if (captura == null && (atual != "inicio" || WindowState == FormWindowState.Minimized || ocupado)) { Thread.Sleep(500); continue; }
                if (captura == null && GetForegroundWindow() != eu) Thread.Sleep(4000);
                try { s.Ler(); } catch { }
                UI(() =>
                {
                    gCpu.Adicionar(s.Cpu); gCpu.Valor = Math.Round(s.Cpu) + "%";
                    gRam.Adicionar(s.Ram); gRam.Valor = Math.Round(s.Ram) + "%";
                    gRam.Detalhe = s.RamUsadaGB.ToString("F1") + " de " + s.RamTotalGB.ToString("F1") + " GB em uso";
                    if (s.Gpu < 0) gGpu.SemDados = true; else { gGpu.Adicionar(s.Gpu); gGpu.Valor = Math.Round(s.Gpu) + "%"; }
                    gGpu.Invalidate();
                });
                Thread.Sleep(1000);
            }
        }

        // ============================================================ páginas de categoria (cartões)
        void MontarCartoes()
        {
            foreach (var c in cartoes) c.Dispose();
            cartoes.Clear();
            foreach (var cat in Catalogo.Ordem)
            {
                var p = paginas[cat];
                foreach (var it in itens.Where(i => i.Categoria == cat))
                {
                    var c = new CartaoOtim(it) { Icone = Paginas.First(pg => pg[0] == cat)[2] };
                    c.Ativo = est != null && est.Ativos.Contains(it.Id); c.Fixar();
                    c.Acionar += CartaoClicado;
                    cartoes.Add(c); p.Controls.Add(c);
                }
                LayoutCartoes(cat);
            }
        }

        void LayoutCartoes(string cat) { LayoutGrade(paginas[cat], cartoes.Where(c => c.It.Categoria == cat).ToList(), 0); }

        // cartões em até 3 colunas; topo = espaço reservado em cima (ex.: o texto da busca)
        void LayoutGrade(Panel p, List<CartaoOtim> cs, int topo)
        {
            if (cs.Count == 0) { p.AutoScroll = false; return; }
            int w = p.ClientSize.Width - p.Padding.Horizontal, gap = Tema.P(14);
            int cols = Math.Max(1, Math.Min(3, (w + gap) / (Tema.P(270) + gap)));
            int cw = (w - gap * (cols - 1)) / cols, linhas = (cs.Count + cols - 1) / cols;
            // cada linha com a própria altura: um texto comprido não estica a página inteira
            var alt = Enumerable.Range(0, linhas).Select(l => Math.Max(Tema.P(134), cs.Skip(l * cols).Take(cols).Max(c => c.AlturaPara(cw)))).ToArray();
            // sem barra de rolagem quando cabe; ela só aparece em tela muito pequena
            p.AutoScroll = topo + alt.Sum() + gap * (linhas - 1) + p.Padding.Vertical > p.ClientSize.Height;
            for (int i = 0; i < cs.Count; i++)
                cs[i].SetBounds(p.Padding.Left + (i % cols) * (cw + gap) + p.AutoScrollPosition.X, p.Padding.Top + topo + alt.Take(i / cols).Sum() + (i / cols) * gap + p.AutoScrollPosition.Y, cw, alt[i / cols]);
        }

        void CartaoClicado(CartaoOtim c)
        {
            if (ocupado || an == null) return;
            var it = c.It;
            bool desfazer = c.Ativo && !it.Acao;
            if (it.Id == "jogo" && !desfazer)
            {
                string exe = EscolherExe("Escolha o .exe do jogo para otimizar");
                if (exe == null) return;
                est.JogoExe = est.JogoTeste = exe; txtJogo.Text = exe;
            }
            if (!desfazer && ESPERA_DRIVER.Contains(it.Id) && DriverSemReiniciar() && !Core.Simular)
            {
                Pendurar(new List<string> { it.Id }, false); Avisar("O driver de vídeo acabou de ser trocado. Reinicie o PC: o app abre sozinho e liga \"" + it.Titulo + "\" com o driver novo."); return;
            }
            c.Trabalhando = true; c.Invalidate();
            Rodar((desfazer ? "Desfazendo: " : it.Acao ? "Limpando: " : "Aplicando: ") + it.Titulo, () =>
            {
                Core.Log("> " + (desfazer ? "Desfazer: " : "") + it.Titulo);
                if (desfazer && it.Reboot && !Core.Simular) MarcarReinicio();
                if (desfazer) return Otim.Desativar(it) ? "Desfeito: " + it.Titulo + (it.Reboot ? ". Vale depois de reiniciar." : ".") : "Parte de \"" + it.Titulo + "\" não voltou. O original continua guardado. " + Porque();
                if (!Otim.Ativar(it)) return "Não deu para aplicar \"" + it.Titulo + "\". " + Porque();
                if (Otim.SemMudanca) return it.Titulo + ": já está em dia, nada foi instalado.";
                if (Catalogo.DriverDeVideo(it.Id)) est.DriverBoot = BootAtual();
                if (it.Reboot && !Core.Simular) MarcarReinicio();
                if (Catalogo.EhDriver(it.Id)) Reanalisar();
                if (it.Id == "amddriver" && est.Pendentes.Contains(it.Id)) { Pendurar(new List<string>(), false); return "Driver da AMD instalado, mas o painel (Adrenalin) não entrou. Reinicie o PC: o app abre sozinho e tenta de novo."; }
                if (it.Id == "amddriver" && PrecisaRefazer("radeonperfil")) { Pendurar(new List<string>(), false); return "Ativado: " + it.Titulo + ". Reinicie o PC: o app abre sozinho e confere o perfil da Radeon."; }
                return (it.Acao ? "Feito: " : "Ativado: ") + it.Titulo + (it.Reboot ? ". Vale depois de reiniciar." : ".");
            }, !desfazer && !it.Acao);
        }

        void AcaoPagina(bool ativar)
        {
            if (atual == "inicializacao") { lblIniInfo.Text = "Lendo a lista de programas…"; CarregarApps(); return; }
            if (atual == "apps") { RemoverSugeridos(); return; }
            if (!Catalogo.Ordem.Contains(atual)) return;
            var daPagina = itens.Where(i => i.Categoria == atual && i.Motivo == null && i.Id != "jogo").ToList();
            if (ativar && atual == Catalogo.LIMP && MessageBox.Show(this, "Fazer estas limpezas agora?\n\n•  " + string.Join("\n•  ", daPagina.Where(i => i.Marcado != false && !Catalogo.Arriscado(i.Id)).Select(i => i.Titulo)) + "\n\nO que for apagado não volta pelo Desfazer.", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            // limpeza demorada (componentes do Windows, desfragmentar) e o que muda a imagem ou tem risco só pelo próprio cartão
            if (ativar) { AtivarVarios(daPagina.Where(i => i.Acao ? i.Marcado != false && !Catalogo.Arriscado(i.Id) : Catalogo.UmClique(i)).ToList(), atual); return; }
            var ativos = daPagina.Where(i => est.Ativos.Contains(i.Id)).ToList();
            var jogo = itens.FirstOrDefault(i => i.Id == "jogo" && i.Categoria == atual && est.Ativos.Contains(i.Id));
            if (jogo != null) ativos.Add(jogo);
            if (ativos.Count == 0) { Avisar("Nada ativo nesta página."); return; }
            Rodar("Desfazendo " + ativos.Count + " otimização(ões)…", () =>
            {
                int falhas = 0;
                if (!Core.Simular && ativos.Any(x => x.Reboot)) MarcarReinicio();
                for (int i = 0; i < ativos.Count && !fechando; i++) { Status("Desfazendo (" + (i + 1) + "/" + ativos.Count + "): " + ativos[i].Titulo, 100 * i / ativos.Count); Core.Log("> Desfazer: " + ativos[i].Titulo); if (!Otim.Desativar(ativos[i])) falhas++; }
                if (falhas > 0) return "Parte de " + falhas + " otimização(ões) de " + atual + " não voltou. O original continua guardado: veja em Backup e registro.";
                return "Desfeito: " + ativos.Count + " otimização(ões) de " + atual + ".";
            }, false);
        }

        // entra na conta do nível o que os botões de 1 clique ligam, mais o que a pessoa ligou à mão:
        // o arriscado (G-SYNC com teto de FPS, DLSS novo...) e o que piora neste PC não aparecem como "falta"
        bool Conta(Item i) { return Catalogo.UmClique(i) || est.Ativos.Contains(i.Id); }

        // ficou pela metade, ou alguém mudou parte dela fora do app: pedir o 1 clique põe tudo de volta
        bool Incompleta(string id) { return est.Falhas.ContainsKey(id) || Core.Backup.ToList().Any(m => m.DaPessoa && m.Item == id); }
        bool PrecisaRefazer(string id) { return est.Ativos.Contains(id) && Core.Backup.ToList().Any(m => m.Refazer && !m.DaPessoa && (m.Item == id || (m.Tambem != null && m.Tambem.Contains(id)))); }
        bool DriverSemReiniciar() { return est.DriverBoot != null && MesmoBoot(est.DriverBoot); }

        void AtivarVarios(List<Item> lista, string nome)
        {
            if (ocupado || an == null) return;
            var pend = lista.Where(i => i.Motivo == null && (i.Acao || !est.Ativos.Contains(i.Id) || Catalogo.PorJogo(i.Id) || Incompleta(i.Id))).ToList();
            if (pend.Count == 0) { Avisar("Tudo de \"" + nome + "\" já está ativo."); return; }
            Rodar("Aplicando " + pend.Count + " otimização(ões)…", () =>
            {
                bool reboot = false, releia = false, driver = DriverSemReiniciar(), radeon = SemPerfilRadeon(); var ruins = new List<string>(); var adiados = new List<string>(); int total = pend.Count;
                for (int i = 0; i < pend.Count && !fechando; i++)
                {
                    // driver de vídeo recém-trocado e ainda sem reiniciar: overclock em cima dele seria testado no driver antigo
                    if (driver && ESPERA_DRIVER.Contains(pend[i].Id)) { adiados.Add(pend[i].Id); total--; Core.Log("> " + pend[i].Titulo + ": fica para depois de reiniciar, por causa do driver novo"); continue; }
                    Status("Aplicando (" + (i + 1) + "/" + pend.Count + "): " + pend[i].Titulo, 100 * i / pend.Count);
                    Core.Log("> " + pend[i].Titulo);
                    if (!Otim.Ativar(pend[i])) ruins.Add(pend[i].Titulo);
                    else if (!Otim.SemMudanca)
                    {
                        if (pend[i].Reboot && !reboot) { reboot = true; if (!Core.Simular) MarcarReinicio(); } // na hora: se o app fechar no meio, o aviso de reinício não se perde
                        if (Catalogo.EhDriver(pend[i].Id)) releia = true;
                        if (Catalogo.DriverDeVideo(pend[i].Id)) { driver = true; est.DriverBoot = BootAtual(); Core.SalvarEstado(est); }
                    }
                    UI(AtualizarTela);
                }
                if (releia) Reanalisar();
                string faltou = driver ? Pendurar(adiados, radeon) : null;
                string fim = (reboot ? " Algumas valem depois de reiniciar." : "") + (faltou != null ? " Reinicie o PC: o app abre sozinho e termina " + faltou + "." : "");
                if (ruins.Count > 0) return "Parte não aplicou (" + ruins.Count + " de " + total + "): " + string.Join(", ", ruins.Take(3)) + (ruins.Count > 3 ? " e mais " + (ruins.Count - 3) : "") + ". O motivo está no cartão de cada uma." + fim;
                if (nome == Catalogo.LIMP) return "Limpeza feita: " + total + " de " + total + ". Cada cartão mostra quanto liberou.";
                return total + " de " + total + " aplicada(s)." + fim;
            }, true);
        }

        // o perfil de FPS da Radeon só existe com um driver recente: era por falta dele que o cartão estava fechado?
        bool SemPerfilRadeon() { return itens.Any(i => i.Id == "radeonperfil" && i.Motivo != null) && an != null && an.Amd; }

        // o que precisa do driver novo já rodando fica anotado, e o app abre sozinho depois do reinício para terminar. Devolve o que ficou, em palavras.
        static readonly string[] ESPERA_DRIVER = { "afterburneroc", "radeonperfil" };
        string Pendurar(List<string> l, bool radeon)
        {
            if (Core.Simular) return null;
            if (radeon && !l.Contains("radeonperfil") && an.Amd && !an.Notebook) l.Add("radeonperfil");
            if (PrecisaRefazer("radeonperfil") && !l.Contains("radeonperfil")) l.Add("radeonperfil"); // o instalador do driver pode ter zerado o perfil
            l = l.Union(est.Pendentes).ToList();
            if (l.Count == 0) return null;
            est.Pendentes = l; Core.SalvarEstado(est);
            AbrirDepoisDoReinicio();
            return string.Join(" e ", l.Select(x => x == "afterburneroc" ? "o overclock" : x == "amddriver" ? "o painel da AMD" : "o perfil da Radeon"));
        }

        void AbrirDepoisDoReinicio()
        {
            try { Core.Tarefa("continuar", "OtimizadorGabriel_Continuar", Path.Combine(Core.Base, "OtimizadorGabriel.exe"), "--continuar", 20, "Termina de otimizar depois de reiniciar", false); }
            catch (Exception e) { Core.Log("aviso: " + e.Message); } // sem a tarefa, termina quando a pessoa abrir o app
        }

        bool trocouDriver; // Terminar() instalou o driver de novo: medir ou fazer overclock só depois de mais um reinício
        // depois do reinício. A lista sai do disco antes de começar: se o PC travar no meio, não vira um laço a cada boot
        string Terminar()
        {
            var ids = est.Pendentes.ToList(); est.Pendentes.Clear(); Core.SalvarEstado(est);
            var lista = ids.Select(x => itens.FirstOrDefault(i => i.Id == x)).Where(i => i != null && i.Motivo == null && (!est.Ativos.Contains(i.Id) || Incompleta(i.Id) || i.Id == "amddriver" || PrecisaRefazer(i.Id))).ToList(); var ruins = new List<string>();
            // o driver já está valendo: overclock e perfil da Radeon entram agora. O painel, que baixa centenas de MB e pede outro reinício, vem por último
            var amd = lista.FirstOrDefault(i => i.Id == "amddriver"); if (amd != null) lista.Remove(amd);
            trocouDriver = false; bool semSite = false;
            foreach (var it in lista)
            {
                if (fechando) { est.Pendentes.Add(it.Id); Core.SalvarEstado(est); continue; } // fica para a próxima vez que abrir
                Status("Terminando o que faltava: " + it.Titulo, -1); Core.Log("> " + it.Titulo + " (ficou para depois do reinício)");
                // perfil já ligado que o instalador do driver pode ter zerado: só repõe o que voltou; o que a pessoa mudou no Radeon Software fica
                if (it.Id == "radeonperfil" && PrecisaRefazer(it.Id) && !est.Falhas.ContainsKey(it.Id)) { try { Core.Log("   " + Radeon.Vigiar() + " ajuste(s) do perfil repostos"); } catch (Exception e) { Core.Log("   aviso: " + e.Message); } }
                else if (!Otim.Ativar(it)) ruins.Add(it.Titulo);
                UI(AtualizarTela);
            }
            string feitos = lista.Count - ruins.Count > 0 ? "Terminado: " + string.Join(" e ", lista.Select(i => i.Titulo).Where(x => !ruins.Contains(x))) + ". " : "";
            if (amd != null && fechando) { est.Pendentes.Add(amd.Id); Core.SalvarEstado(est); amd = null; }
            if (amd != null)
            {
                Status("Terminando o que faltava: " + amd.Titulo, -1); Core.Log("> " + amd.Titulo + " (faltava o painel)");
                bool foi = Otim.Ativar(amd);
                for (int t = 0; t < 3 && continuar && Otim.FaltouSite && !fechando; t++) { Thread.Sleep(20000); foi = Otim.Ativar(amd); } // acabou de ligar: a internet pode demorar um pouco
                UI(AtualizarTela);
                semSite = Otim.FaltouSite;
                if (!foi && !fechando && !Otim.FaltouSite && Core.PararDownload) // a pessoa cancelou: não baixa centenas de MB de novo a cada abertura
                {
                    est.Falhas.Remove(amd.Id); est.Resumo[amd.Id] = "Driver instalado, sem o painel da AMD. Para tentar o painel, desligue e ligue este cartão"; Core.SalvarEstado(est);
                    return feitos + "Download cancelado. O driver está instalado e os jogos não precisam do painel da AMD.";
                }
                if (Otim.FaltouSite || (!foi && fechando)) // sem internet, ou o app fechando: fica para a próxima vez que abrir
                {
                    if (!est.Pendentes.Contains(amd.Id)) est.Pendentes.Add(amd.Id); est.Resumo[amd.Id] = "Driver instalado. Falta o painel da AMD: o app tenta de novo quando você abrir"; Core.SalvarEstado(est);
                    if (!Otim.FaltouSite) return feitos + "O painel da AMD fica para a próxima vez que você abrir o app. Os jogos não precisam dele.";
                }
                else if (foi && !Otim.SemMudanca)
                {
                    trocouDriver = true; est.DriverBoot = BootAtual(); MarcarReinicio();
                    string resto = Pendurar(new List<string>(), false);
                    return feitos + (AmdExtra.TemPainel() ? "O painel da AMD foi instalado." : "O driver foi instalado de novo, mas o painel da AMD não entrou (os jogos não precisam dele).") + " Reinicie o PC" + (resto != null ? ": o app abre sozinho e termina " + resto : " para valer") + ".";
                }
                else if (!foi) ruins.Add(amd.Titulo);
            }
            if (semSite && ruins.Count == 0) return feitos + "O site da AMD não respondeu: o painel fica para a próxima vez que você abrir o app. Os jogos não precisam dele.";
            return lista.Count == 0 && ruins.Count == 0 ? "Pronto." : ruins.Count > 0 ? "Não deu para terminar: " + string.Join(", ", ruins) + ". O motivo está no cartão." : "Tudo terminado: " + string.Join(" e ", lista.Select(i => i.Titulo)) + ".";
        }

        // driver novo muda o que serve para o PC (ex.: o perfil de FPS da Radeon só existe com o driver novo)
        void Reanalisar()
        {
            if (Core.Simular) return;
            try
            {
                Status("Lendo o PC de novo depois do driver…", -1);
                var novo = Analisador.Rodar(); Otim.An = an = novo;
                var lista = Catalogo.Montar(novo);
                UI(() => { itens = lista; MostrarPc(); MontarCartoes(); if (txtBusca.Text.Trim().Length >= 2) Buscar(txtBusca.Text); });
            }
            catch (Exception e) { Core.Log("aviso: não releu o PC depois do driver (" + e.Message + ")"); }
        }

        // ============================================================ busca (Ctrl+F)
        readonly List<CartaoOtim> cartoesBusca = new List<CartaoOtim>();
        TextBox txtBusca; Label lblBusca; string antesDaBusca = "inicio";

        void MontarBusca(int y)
        {
            // caixa arredondada com lupa; o TextBox fica sem borda dentro dela
            var caixa = new Panel { Location = new Point(Tema.P(18), y), Size = new Size(lateral.Width - Tema.P(36), Tema.P(34)), BackColor = Tema.Lateral };
            txtBusca = new TextBox { BorderStyle = BorderStyle.None, BackColor = Tema.Painel, ForeColor = Tema.Texto, Font = Tema.Corpo };
            // dica cinza do próprio Windows dentro da caixa (some ao digitar)
            txtBusca.HandleCreated += (s, e) => SendMessageTexto(txtBusca.Handle, 0x1501, (IntPtr)1, "Buscar otimização (Ctrl+F)");
            caixa.Click += (s, e) => txtBusca.Focus();
            caixa.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5f, 0.5f, caixa.Width - 1.5f, caixa.Height - 1.5f);
                using (var p = Tema.Arredondado(r, Tema.P(8)))
                {
                    using (var b = new SolidBrush(Tema.Painel)) g.FillPath(b, p);
                    using (var pen = new Pen(txtBusca.Focused ? Tema.Destaque : Tema.Linha)) g.DrawPath(pen, p);
                }
                if (Tema.TemIcones) TextRenderer.DrawText(g, "", Tema.Icone, new Rectangle(Tema.P(10), 0, Tema.P(20), caixa.Height), Tema.Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            };
            Action posicionar = () =>
            {
                int x = Tema.P(36);
                txtBusca.SetBounds(x, (caixa.Height - txtBusca.PreferredHeight) / 2 + 1, caixa.Width - x - Tema.P(10), txtBusca.PreferredHeight);
            };
            caixa.Resize += (s, e) => posicionar();
            txtBusca.GotFocus += (s, e) => caixa.Invalidate();
            txtBusca.LostFocus += (s, e) => caixa.Invalidate();
            txtBusca.TextChanged += (s, e) => Buscar(txtBusca.Text);
            txtBusca.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { txtBusca.Clear(); e.SuppressKeyPress = true; } };
            caixa.Controls.Add(txtBusca); posicionar();
            lateral.Controls.Add(caixa);

            var p2 = paginas["busca"];
            lblBusca = Rotulo("", Tema.Corpo, Tema.Suave);
            p2.Controls.Add(lblBusca);
            p2.Resize += (s, e) => LayoutBusca();
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.F) { txtBusca.Focus(); txtBusca.SelectAll(); e.SuppressKeyPress = true; } };
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "SendMessageW")]
        static extern IntPtr SendMessageTexto(IntPtr h, int msg, IntPtr w, string l);

        static string SemAcento(string t)
        {
            var sb = new StringBuilder();
            foreach (char c in (t ?? "").Normalize(NormalizationForm.FormD))
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString().ToLowerInvariant();
        }

        void Buscar(string termo)
        {
            termo = (termo ?? "").Trim();
            if (termo.Length < 2)
            {
                if (atual == "busca") Ir(antesDaBusca);
                return;
            }
            if (atual != "busca") antesDaBusca = atual;
            var p = paginas["busca"];
            p.SuspendLayout();
            foreach (var c in cartoesBusca) { p.Controls.Remove(c); c.Dispose(); }
            cartoesBusca.Clear();
            var palavras = SemAcento(termo).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var it in itens)
            {
                string onde = SemAcento(it.Titulo + " " + it.Descricao + " " + it.Categoria + (Catalogo.NaBusca.ContainsKey(it.Id) ? " " + Catalogo.NaBusca[it.Id] : "") + (it.Id == "jogosconhecidos" ? " " + Otim.NomesDosJogos : ""));
                if (!palavras.All(onde.Contains)) continue;
                var c = new CartaoOtim(it) { Icone = Paginas.First(pg => pg[0] == it.Categoria)[2] };
                c.Ativo = est != null && est.Ativos.Contains(it.Id); c.Fixar();
                c.Acionar += CartaoClicado;
                cartoesBusca.Add(c); p.Controls.Add(c);
            }
            lblBusca.Text = cartoesBusca.Count == 0 ? "Nada encontrado para \"" + termo + "\". Tente outra palavra (ex.: mouse, rede, energia, telemetria)."
                : cartoesBusca.Count + " resultado(s) para \"" + termo + "\"";
            p.ResumeLayout();
            if (atual != "busca") Ir("busca");
            AtualizarTela();
            LayoutBusca();
        }

        void LayoutBusca()
        {
            var p = paginas["busca"];
            lblBusca.Location = new Point(p.Padding.Left, p.Padding.Top + p.AutoScrollPosition.Y);
            LayoutGrade(p, cartoesBusca, Tema.P(30));
        }

        // ============================================================ apps do Windows (debloat)
        readonly List<LinhaApp> linhasDeb = new List<LinhaApp>();
        Label lblDebInfo;

        void MontarDebloat()
        {
            var p = paginas["apps"];
            p.AutoScroll = true;
            lblDebInfo = Rotulo("Procurando os apps instalados…", Tema.Corpo, Tema.Suave, false);
            p.Controls.Add(lblDebInfo);
            p.Resize += (s, e) => LayoutDebloat();
        }

        void CarregarDebloat()
        {
            new Thread(() =>
            {
                List<AppInicio> l;
                try { l = Debloat.Listar(); } catch (Exception e) { Core.Log("Debloat: " + e.Message); l = new List<AppInicio>(); }
                UI(() => MostrarDebloat(l));
            }) { IsBackground = true }.Start();
        }

        void MostrarDebloat(List<AppInicio> l)
        {
            var p = paginas["apps"];
            p.SuspendLayout();
            foreach (var x in linhasDeb) { p.Controls.Remove(x); x.Dispose(); if (x.App.Icone != null) x.App.Icone.Dispose(); }
            linhasDeb.Clear();
            foreach (var a in l)
            {
                var li = new LinhaApp(a);
                li.Alternar += AppRemover;
                linhasDeb.Add(li); p.Controls.Add(li);
            }
            p.ResumeLayout();
            AtualizarDebloat();
            LayoutDebloat();
        }

        void AtualizarDebloat()
        {
            int resta = linhasDeb.Count(x => !x.App.Feito), sug = linhasDeb.Count(x => !x.App.Feito && x.App.Sugerido);
            lblDebInfo.Text = (resta == 0 ? "Nada desnecessário instalado. Está limpo."
                : resta + " item(ns) que vêm de fábrica ou entram sozinhos (" + sug + " sugerido(s) para remover). Eles ocupam espaço e alguns rodam em segundo plano.") + "\n" +
                  (Debloat.TemLoja ? "Apps voltam pela Microsoft Store e componentes pelo Windows Update, no botão Reinstalar (alguns descontinuados não existem mais lá)." : "Este Windows não tem a Microsoft Store: app removido não volta; componentes voltam pelo Windows Update, no botão Reinstalar.") + " Programas comuns abrem o próprio desinstalador.";
            menu["apps"].Contador = resta == 0 ? null : resta.ToString();
            menu["apps"].Invalidate();
            if (atual == "apps") btnAcaoA.Enabled = sug > 0 && !ocupado;
        }

        void LayoutDebloat()
        {
            var p = paginas["apps"];
            int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, oy = p.AutoScrollPosition.Y, y = p.Padding.Top + oy;
            if (w < 100) return;
            lblDebInfo.MaximumSize = new Size(w, 0); lblDebInfo.AutoSize = true;
            lblDebInfo.Location = new Point(x0, y); y += lblDebInfo.Height + Tema.P(14);
            foreach (var li in linhasDeb) { li.SetBounds(x0, y, w, Tema.P(60)); y += li.Height + Tema.P(8); }
            p.AutoScrollMinSize = new Size(0, y - oy + p.Padding.Bottom);
        }

        void AppRemover(LinhaApp l)
        {
            if (ocupado || l.Ocupada) return;
            if (l.App.Feito) { ReinstalarApp(l); return; }
            bool prog = Debloat.EhPrograma(l.App);
            if (MessageBox.Show(this, l.App.Nome == "Microsoft OneDrive" ? "Desinstalar o OneDrive?\n\nEle sai na hora, sem perguntar mais nada, de todas as contas deste PC. Os arquivos que estão só na nuvem continuam no site do OneDrive."
                : prog ? "Abrir o desinstalador de " + l.App.Nome + "?\n\n" + l.App.Origem + ".\n\nQuem remove é o próprio programa. Para voltar, só instalando de novo."
                : "Remover " + l.App.Nome + "?\n\n" + l.App.Origem + "." + (l.App.Comando.StartsWith("copias:") ? "\n\n" + Debloat.NomesCopias() + ".\n\nContas novas deste PC vão nascer sem eles. Para ter algum, só pela Microsoft Store." : l.App.Comando.StartsWith("appx:") && !Debloat.TemLoja ? "\n\nSem a Microsoft Store neste Windows, não tem como reinstalar." : "\n\nPara ter de volta, use o botão Reinstalar."),
                "Remover bloatware", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (prog) Desinstalar(l); else RemoverApps(new List<LinhaApp> { l });
        }

        // abre o desinstalador do programa e acompanha até ele sumir da lista do Windows (a pessoa pode cancelar lá)
        void Desinstalar(LinhaApp l)
        {
            l.Ocupada = true; // um desinstalador por vez
            new Thread(() =>
            {
                bool abriu = Debloat.AbrirDesinstalador(l.App);
                UI(() => { if (abriu) l.App.Situacao = "Termine na janela dele"; else Notificar("Não deu para abrir o desinstalador de " + l.App.Nome + ". Veja o motivo em Backup e registro."); if (!abriu) l.Ocupada = false; l.Atualizar(); });
                for (int i = 0; abriu && i < 450 && !l.IsDisposed; i++)
                {
                    Thread.Sleep(2000);
                    if (i == 15) UI(() => l.Ocupada = false); // fechou o desinstalador sem remover: dá para tentar de novo
                    if (!Debloat.ProgramaSaiu(l.App)) continue;
                    Core.Log("Debloat: " + l.App.Nome + " desinstalado");
                    UI(() => { l.Ocupada = false; Debloat.Removido(l.App); l.Atualizar(); AtualizarDebloat(); Notificar("Removido: " + l.App.Nome + "."); });
                    return;
                }
                UI(() => { if (abriu && !l.IsDisposed) { l.Ocupada = false; l.App.Situacao = "Remova só se não usa"; l.Atualizar(); } });
            }) { IsBackground = true }.Start();
        }

        void ReinstalarApp(LinhaApp l)
        {
            bool comp = l.App.Comando.StartsWith("comp:");
            l.Ocupada = comp;
            Rodar(comp ? "Reinstalando " + l.App.Nome + " pelo Windows Update… (pode levar minutos)" : "Abrindo a Microsoft Store…", () =>
            {
                bool r = Debloat.Reinstalar(l.App);
                UI(() =>
                {
                    l.Ocupada = false;
                    if (comp && r) { l.App.Feito = false; l.App.Botao = "Remover"; l.App.Situacao = "Reinstalado"; }
                    l.Atualizar(); AtualizarDebloat();
                });
                return !r ? "Não deu para reinstalar " + l.App.Nome + ". Veja o motivo em Backup e registro." : comp ? "Reinstalado: " + l.App.Nome + "." : "A Microsoft Store abriu na página do app: clique em Instalar.";
            }, false);
        }

        void RemoverSugeridos()
        {
            var ls = linhasDeb.Where(x => x.App.Sugerido && !x.App.Feito && !x.Ocupada).ToList();
            if (ls.Count == 0 || ocupado) return;
            if (MessageBox.Show(this, "Remover estes " + ls.Count + " itens?\n\n" + string.Join(", ", ls.Select(x => x.App.Nome)) + (ls.Any(x => x.App.Comando.StartsWith("copias:")) ? "\n\nAs cópias são de: " + Debloat.NomesCopias() + ". Elas não têm botão Reinstalar, só pela Microsoft Store." : "") + (Debloat.TemLoja ? "\n\nPara ter algum dos outros de volta, use o botão Reinstalar dele." : "\n\nSem a Microsoft Store neste Windows, os apps removidos não têm como voltar."), "Remover bloatware", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            RemoverApps(ls);
        }

        void RemoverApps(List<LinhaApp> ls)
        {
            if (ocupado) return;
            foreach (var l in ls) l.Ocupada = true;
            btnAcaoA.Enabled = false;
            Rodar("Removendo " + (ls.Count == 1 ? ls[0].App.Nome : ls.Count + " itens") + "… (componente do Windows pode levar minutos)", () =>
            {
                int ok = 0;
                foreach (var l in ls)
                {
                    if (fechando) break;
                    bool r = Debloat.Remover(l.App);
                    if (r) ok++;
                    var li = l;
                    UI(() =>
                    {
                        li.Ocupada = false;
                        if (r) Debloat.Removido(li.App);
                        li.Atualizar(); AtualizarDebloat();
                    });
                }
                return ok == ls.Count ? (ls.Count == 1 ? "Removido: " + ls[0].App.Nome + "." : "Removidos " + ok + " itens.")
                    : "Não deu para remover " + (ls.Count - ok) + " de " + ls.Count + " item(ns). Veja o motivo em Backup e registro.";
            }, false);
        }

        // ============================================================ inicialização (programas que abrem com o Windows)
        readonly List<LinhaApp> linhasApp = new List<LinhaApp>();
        Label lblIniInfo;

        void MontarInicializacao()
        {
            var p = paginas["inicializacao"];
            p.AutoScroll = true;
            lblIniInfo = Rotulo("Lendo a lista de programas…", Tema.Corpo, Tema.Suave, false);
            p.Controls.Add(lblIniInfo);
            p.Resize += (s, e) => LayoutInicializacao();
        }

        void CarregarApps()
        {
            new Thread(() =>
            {
                List<AppInicio> l;
                try { l = Inicializacao.Listar(); } catch (Exception e) { Core.Log("Inicialização: " + e.Message); l = new List<AppInicio>(); }
                UI(() => MostrarApps(l));
            }) { IsBackground = true }.Start();
        }

        void MostrarApps(List<AppInicio> l)
        {
            var p = paginas["inicializacao"];
            p.SuspendLayout();
            foreach (var x in linhasApp) { p.Controls.Remove(x); x.Dispose(); if (x.App.Icone != null) x.App.Icone.Dispose(); }
            linhasApp.Clear();
            foreach (var a in l)
            {
                var li = new LinhaApp(a);
                li.Alternar += AppAlternar;
                linhasApp.Add(li); p.Controls.Add(li);
            }
            p.ResumeLayout();
            AtualizarApps();
            LayoutInicializacao();
        }

        void AtualizarApps()
        {
            int lig = linhasApp.Count(x => x.App.Ligado);
            lblIniInfo.Text = linhasApp.Count == 0 ? "Nenhum programa abre sozinho com o Windows."
                : lig + " de " + linhasApp.Count + " programa(s) abrem sozinhos com o Windows. Cada um deixa a entrada no Windows mais lenta e fica rodando em segundo plano durante o jogo.\n" +
                  "Desligar aqui é o mesmo que no Gerenciador de Tarefas (aba Inicializar): nada é apagado e dá para religar quando quiser.";
            menu["inicializacao"].Contador = linhasApp.Count == 0 ? null : lig + "/" + linhasApp.Count;
            menu["inicializacao"].Invalidate();
        }

        void LayoutInicializacao()
        {
            var p = paginas["inicializacao"];
            int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, oy = p.AutoScrollPosition.Y, y = p.Padding.Top + oy;
            if (w < 100) return;
            lblIniInfo.MaximumSize = new Size(w, 0); lblIniInfo.AutoSize = true;
            lblIniInfo.Location = new Point(x0, y); y += lblIniInfo.Height + Tema.P(14);
            foreach (var li in linhasApp) { li.SetBounds(x0, y, w, Tema.P(60)); y += li.Height + Tema.P(8); }
            p.AutoScrollMinSize = new Size(0, y - oy + p.Padding.Bottom);
        }

        void AppAlternar(LinhaApp l)
        {
            if (ocupado) return;
            bool ligar = !l.App.Ligado;
            l.Ocupada = true; ocupado = true; // mexe no mesmo backup das otimizações: uma coisa por vez
            new Thread(() =>
            {
                bool ok = Inicializacao.Definir(l.App, ligar);
                UI(() =>
                {
                    ocupado = false; if (fechando) { Close(); return; }
                    l.Ocupada = false; l.Atualizar(); AtualizarApps();
                    Notificar(ok ? (ligar ? "Vai abrir com o Windows: " : "Não abre mais com o Windows: ") + l.App.Nome + "." : "Não deu para mudar " + l.App.Nome + ". Veja o motivo em Backup e registro.");
                });
            }) { IsBackground = true }.Start();
        }

        // ============================================================ teste de desempenho
        void MontarTeste()
        {
            var p = paginas["teste"];
            cComo = new Cartao("Como medir");
            lblComo = Rotulo("1. Clique em Medir ANTES (leva uns 2 minutos; não use o PC enquanto mede).\n2. Ative as otimizações e reinicie se o app pedir.\n3. Clique em Medir DEPOIS. Ganho dentro da variação normal aparece como \"≈ (ruído)\".", Tema.Corpo, Tema.Texto, false);
            lblComo.Location = new Point(Tema.P(16), Tema.P(38));
            lblJogo = Rotulo("Opcional: jogo para medir FPS (você aperta F10 na mesma cena, 2 rodadas de 60 s; com o CS2 o app mede sozinho)", Tema.Pequena, Tema.Suave);
            txtJogo = new TextBox { BackColor = Tema.Fundo, ForeColor = Tema.Texto, BorderStyle = BorderStyle.FixedSingle, Font = Tema.Corpo };
            btnEscolher = new Botao("Escolher…", EstiloBotao.Secundario) { Icone = "" };
            btnLimparJogo = new Botao("Limpar", EstiloBotao.Fantasma) { Width = Tema.P(80) };
            btnAntes = new Botao("Medir ANTES", EstiloBotao.Secundario) { Size = new Size(Tema.P(160), Tema.P(38)) };
            btnDepois = new Botao("Medir DEPOIS", EstiloBotao.Primario) { Size = new Size(Tema.P(160), Tema.P(38)) };
            btnEscolher.Click += (s, e) => { var x = EscolherExe("Escolha o .exe do jogo para o teste"); if (x != null) txtJogo.Text = x; };
            btnLimparJogo.Click += (s, e) => txtJogo.Text = "";
            btnCs2 = new Botao("Usar o CS2 (mede sozinho)", EstiloBotao.Secundario) { Size = new Size(Tema.P(230), Tema.P(38)), Visible = false };
            btnCs2.Click += (s, e) => { if (!string.IsNullOrEmpty(cs2Exe)) txtJogo.Text = cs2Exe; };
            btnAntes.Click += (s, e) => Medir(true);
            btnDepois.Click += (s, e) => Medir(false);
            cComo.Controls.AddRange(new Control[] { lblComo, lblJogo, txtJogo, btnEscolher, btnLimparJogo, btnAntes, btnDepois, btnCs2 });

            lblAviso = Rotulo("", new Font("Segoe UI Semibold", 11f), Color.Black, false);
            lblAviso.BackColor = Tema.Amarelo; lblAviso.Padding = new Padding(Tema.P(12)); lblAviso.Visible = false;

            cRes = new Cartao("Resultado (antes → depois)");
            lvRes = new ListView { View = View.Details, FullRowSelect = true, BackColor = Tema.Painel, ForeColor = Tema.Texto, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable, OwnerDraw = true, Font = Tema.Corpo };
            lvRes.Columns.Add("Métrica"); lvRes.Columns.Add("Antes"); lvRes.Columns.Add("Depois"); lvRes.Columns.Add("Ganho");
            lvRes.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Tema.Trilho)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, Tema.PequenaB, e.Bounds, Tema.Suave, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding);
            };
            lvRes.SmallImageList = new ImageList { ImageSize = new Size(1, Tema.P(30)) }; // só para as linhas ficarem mais altas
            lvRes.DrawSubItem += (s, e) =>
            {
                bool grupo = e.Item.UseItemStyleForSubItems;
                Color fundo = grupo ? Tema.Painel : e.ItemIndex % 2 == 0 ? Tema.Painel : Tema.Misturar(Tema.Painel, Tema.PainelHover, 0.55f);
                using (var b = new SolidBrush(fundo)) e.Graphics.FillRectangle(b, e.Bounds);
                var col = grupo ? e.Item.ForeColor : e.SubItem.ForeColor;
                string t = e.SubItem.Text;
                if (e.ColumnIndex == 3 && !grupo && t.Length > 0)
                {
                    // ganho como selo colorido
                    var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    var tam = TextRenderer.MeasureText(t, Tema.PequenaB);
                    var r = new RectangleF(e.Bounds.X + Tema.P(6), e.Bounds.Y + (e.Bounds.Height - Tema.P(22)) / 2f, tam.Width + Tema.P(16), Tema.P(22));
                    using (var p2 = Tema.Arredondado(r, Tema.P(11))) using (var b = new SolidBrush(Tema.Misturar(fundo, col, 0.18f))) g.FillPath(b, p2);
                    TextRenderer.DrawText(g, t, Tema.PequenaB, Rectangle.Round(r), col, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    return;
                }
                TextRenderer.DrawText(e.Graphics, t, grupo && e.ColumnIndex == 0 ? Tema.PequenaB : Tema.Corpo, e.Bounds, col, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            lvRes.DrawItem += (s, e) => { };
            Tema.Escurecer(lvRes);
            cRes.Controls.Add(lvRes);
            p.Controls.AddRange(new Control[] { cComo, lblAviso, cRes });
            p.Resize += (s, e) => LayoutTeste();
        }

        void LayoutTeste()
        {
            var p = paginas["teste"];
            int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, y = p.Padding.Top;
            if (w < 100) return;
            cComo.SetBounds(x0, y, w, Tema.P(214));
            lblComo.Size = new Size(w - Tema.P(32), Tema.P(64));
            lblJogo.Location = new Point(Tema.P(16), Tema.P(108));
            int yj = Tema.P(130);
            btnLimparJogo.SetBounds(cComo.Width - Tema.P(16) - btnLimparJogo.Width, yj, btnLimparJogo.Width, Tema.P(30));
            btnEscolher.SetBounds(btnLimparJogo.Left - Tema.P(8) - Tema.P(120), yj, Tema.P(120), Tema.P(30));
            txtJogo.SetBounds(Tema.P(16), yj + Tema.P(3), btnEscolher.Left - Tema.P(26), Tema.P(26));
            btnDepois.Location = new Point(cComo.Width - Tema.P(16) - btnDepois.Width, Tema.P(166));
            btnAntes.Location = new Point(btnDepois.Left - Tema.P(10) - btnAntes.Width, Tema.P(166));
            btnCs2.Location = new Point(Tema.P(16), Tema.P(166));
            if (cs2Exe == null && Otim.An != null) { try { cs2Exe = Cs2Bench.Exe() ?? ""; } catch { cs2Exe = ""; } } // procura uma vez só
            btnCs2.Visible = !string.IsNullOrEmpty(cs2Exe) && btnAntes.Left - Tema.P(26) > btnCs2.Width;
            y += cComo.Height + Tema.P(14);
            if (lblAviso.Visible) { lblAviso.SetBounds(x0, y, w, Tema.P(70)); y += lblAviso.Height + Tema.P(14); }
            cRes.SetBounds(x0, y, w, Math.Max(Tema.P(120), p.ClientSize.Height - p.Padding.Bottom - y));
            lvRes.SetBounds(Tema.P(14), Tema.P(36), cRes.Width - Tema.P(28), cRes.Height - Tema.P(48));
            int lw = lvRes.ClientSize.Width;
            lvRes.Columns[0].Width = lw * 40 / 100; lvRes.Columns[1].Width = lw * 17 / 100; lvRes.Columns[2].Width = lw * 17 / 100; lvRes.Columns[3].Width = -2; // a última coluna ocupa o resto (sem faixa branca no cabeçalho)
        }

        string JogoDoTeste()
        {
            string j = txtJogo.Text.Trim().Trim('"');
            return j.Length > 0 && File.Exists(j) ? j : null;
        }

        const string SEM_MEDIDA = "Não deu para medir: as ferramentas de teste não rodaram (quase sempre é o antivírus que apagou). A medição anterior continua valendo. Veja Backup e registro.";
        void Medir(bool antes)
        {
            if (ocupado || an == null) return;
            if (txtJogo.Text.Trim().Length > 0 && JogoDoTeste() == null) { Avisar("O jogo escolhido não foi encontrado. Escolha de novo ou clique em Limpar."); return; }
            string jogo = JogoDoTeste();
            Rodar(antes ? "Medindo ANTES…" : "Medindo DEPOIS…", () =>
            {
                var sis = Testes.Sistema(e => Status(e, -1), est);
                Dictionary<string, double> jg = jogo != null && !Testes.Cancelado ? Testes.Jogo(jogo, antes ? "ANTES" : "DEPOIS", e => Status(e, -1), Aviso) : new Dictionary<string, double>();
                if (Testes.Cancelado) return null;
                if (sis.Count == 0 && jg.Count == 0) return SEM_MEDIDA;
                if (antes) { est.SistemaAntes = sis; est.JogoAntes = jg; est.SistemaDepois = new Dictionary<string, double>(); est.JogoDepois = new Dictionary<string, double>(); est.Data = DateTime.Now.ToString("s"); }
                else
                {
                    est.SistemaDepois = sis; est.JogoDepois = jg;
                    // DEPOIS feito à mão também conclui a otimização completa (some o aviso e a tarefa de continuar)
                    if (est.Fase == "aguardando_reboot") { est.Fase = "concluido"; if (!Core.Simular && est.Pendentes.Count == 0) Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000); }
                }
                est.JogoTeste = jogo; if (jogo != null && !est.Ativos.Contains("jogo")) est.JogoExe = jogo; // com o cartão ligado, o jogo dele não muda por causa de um teste
                Core.SalvarEstado(est);
                UI(MostrarResultados);
                bool rel = !antes && GerarRelatorio();
                return antes ? "Medição ANTES salva. Agora otimize e depois clique em Medir DEPOIS." : "Medição DEPOIS concluída. " + (rel ? "Relatório salvo na área de trabalho." : "O relatório não pôde ser salvo na área de trabalho.");
            }, false, true);
        }

        // otimização completa: mede, aplica o recomendado, (reinicia) e mede de novo
        void Completa()
        {
            if (ocupado || an == null) return;
            string jogo = JogoDoTeste();
            if (txtJogo.Text.Trim().Length > 0 && jogo == null) { Avisar("O jogo escolhido não foi encontrado. Escolha de novo ou clique em Limpar, na página do teste."); return; }
            Ir("teste");
            Rodar("Otimização completa…", () =>
            {
                est.JogoTeste = jogo; if (jogo != null) est.JogoExe = jogo;
                Status("Teste ANTES…", -1);
                est.SistemaAntes = Testes.Sistema(e => Status("ANTES — " + e, -1), est);
                est.JogoAntes = jogo != null && !Testes.Cancelado ? Testes.Jogo(jogo, "ANTES", e => Status(e, -1), Aviso) : new Dictionary<string, double>();
                if (Testes.Cancelado) { est = Core.CarregarEstado(); Otim.Est = est; return null; } // cancelou no teste ANTES: não aplica nada
                if (est.SistemaAntes.Count == 0 && est.JogoAntes.Count == 0) Core.Log("aviso: " + SEM_MEDIDA);
                UI(() => btnCancelar.Visible = false); // daqui pra frente aplica otimizações: não dá para parar no meio
                est.SistemaDepois = new Dictionary<string, double>(); est.JogoDepois = new Dictionary<string, double>();
                est.Data = DateTime.Now.ToString("s"); Core.SalvarEstado(est);
                UI(MostrarResultados);
                var lista = Catalogo.Recomendados(itens).Where(i => !est.Ativos.Contains(i.Id) || Catalogo.PorJogo(i.Id)).ToList(); // o que já está ativo não precisa entrar de novo
                if (jogo != null) { var j = itens.FirstOrDefault(i => i.Id == "jogo"); if (j != null) lista.Add(j); }
                est.Aplicados.Clear(); est.Pulados.Clear();
                bool reboot = false, driver = DriverSemReiniciar(), radeon = SemPerfilRadeon(); var adiados = new List<string>();
                for (int i = 0; i < lista.Count && !fechando; i++)
                {
                    if (driver && ESPERA_DRIVER.Contains(lista[i].Id)) { adiados.Add(lista[i].Id); Core.Log("> " + lista[i].Titulo + ": fica para depois de reiniciar, por causa do driver novo"); continue; }
                    Status("Otimizando (" + (i + 1) + "/" + lista.Count + "): " + lista[i].Titulo, 100 * i / lista.Count);
                    Core.Log("> " + lista[i].Titulo);
                    if (Otim.Ativar(lista[i])) { est.Aplicados.Add(lista[i].Titulo); if (Catalogo.DriverDeVideo(lista[i].Id) && !Otim.SemMudanca) { driver = true; est.DriverBoot = BootAtual(); } if (lista[i].Reboot && !Otim.SemMudanca) { reboot = true; if (!Core.Simular) MarcarReinicio(); } } else est.Pulados.Add(lista[i].Titulo + " (" + Otim.UltimoMotivo + ")");
                    UI(AtualizarTela);
                }
                est.Pulados.AddRange(itens.Where(i => !lista.Contains(i) && !i.Acao && !est.Ativos.Contains(i.Id)).Select(i => i.Titulo));
                Core.SalvarEstado(est);
                if (driver) { Reanalisar(); Pendurar(adiados, radeon); }
                if (fechando) return null;
                if (reboot && !Core.Simular)
                {
                    MarcarReinicio();
                    est.Fase = "aguardando_reboot"; Core.SalvarEstado(est);
                    try { Core.Tarefa("continuar", "OtimizadorGabriel_Continuar", Path.Combine(Core.Base, "OtimizadorGabriel.exe"), "--continuar", 20, "Teste final após reiniciar", false); }
                    catch (Exception e) { Core.Log("aviso: " + e.Message); } // sem a tarefa, o app avisa do teste quando a pessoa abrir
                    UI(() =>
                    {
                        var r = MessageBox.Show(this, "Tudo aplicado!\n\nAlgumas otimizações só valem depois de reiniciar.\nQuando o PC voltar, o teste DEPOIS abre sozinho e mostra o ganho.\n\nSalve o que estiver aberto antes. Reiniciar agora?", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                        if (r == DialogResult.Yes) Reiniciar(false);
                    });
                    return "Aplicado. Reinicie quando quiser: o teste DEPOIS abre sozinho depois do reinício.";
                }
                return TesteFinal(false);
            }, true, true);
        }

        string TesteFinal(bool aposReinicio)
        {
            UI(() => { btnCancelar.Enabled = true; btnCancelar.Visible = true; });
            Status("Esperando o Windows assentar antes de medir…", -1);
            int espera = Core.Simular ? 2000 : aposReinicio ? 45000 : 20000;
            for (int t = 0; t < espera && !Testes.Cancelado; t += 250) Thread.Sleep(250);
            if (!Testes.Cancelado) est.SistemaDepois = Testes.Sistema(e => Status("DEPOIS — " + e, -1), est);
            string jogo = est.JogoTeste ?? (est.JogoAntes.Count > 0 ? est.JogoExe : null); if (jogo != null && !File.Exists(jogo)) jogo = null;
            if (jogo != null && !Testes.Cancelado) est.JogoDepois = Testes.Jogo(jogo, "DEPOIS", e => Status(e, -1), Aviso);
            if (Testes.Cancelado)
            {   // as otimizações ficam; só a medição DEPOIS não foi feita (dá para fazer depois no botão Medir DEPOIS)
                est.SistemaDepois = new Dictionary<string, double>(); est.JogoDepois = new Dictionary<string, double>();
                est.Fase = "concluido"; Core.SalvarEstado(est); return null;
            }
            est.Fase = "concluido"; Core.SalvarEstado(est);
            UI(MostrarResultados);
            if (est.SistemaDepois.Count == 0 && est.JogoDepois.Count == 0) return "Tudo aplicado, mas o teste não rodou (quase sempre é o antivírus que apagou as ferramentas). Veja Backup e registro.";
            return "Concluído! O ganho está na tabela" + (GerarRelatorio() ? " e o relatório foi salvo na área de trabalho." : ".");
        }

        void Aviso(string t)
        {
            UI(() =>
            {
                bool on = !string.IsNullOrEmpty(t); lblAviso.Text = t; lblAviso.Visible = on;
                if (on) { if (atual != "teste") Ir("teste"); lblAviso.BringToFront(); System.Media.SystemSounds.Exclamation.Play(); }
                LayoutTeste();
            });
        }

        // nome, chave, maior é melhor?
        static readonly string[][] MetJogo = { new[] { "FPS médio", "avg_fps", "1" }, new[] { "1% low (quedas)", "one_pct_low_fps", "1" }, new[] { "0,1% low (travadas)", "point_one_pct_low_fps", "1" }, new[] { "Frametime P99 (ms)", "p99_frametime_ms", "0" }, new[] { "Pior quadro (ms)", "max_frametime_ms", "0" }, new[] { "Uso da placa de vídeo (%)", "gpu_uso_pct", "2" } };
        static readonly string[][] MetSis = { new[] { "Latência cache L3 (ns)", "l3_latency_ns", "0" }, new[] { "Latência da RAM (ns)", "dram_latency_ns", "0" }, new[] { "Banda da RAM (GB/s)", "dram_read_bw_gbs", "1" }, new[] { "Timer: atraso médio (ms)", "timer_1ms_avg_ms", "0" }, new[] { "Timer: variação (ms)", "timer_1ms_sd_ms", "0" }, new[] { "Timer: pior atraso (ms)", "timer_1ms_max_ms", "0" }, new[] { "Interrupções DPC+ISR (ms/10s)", "dpcisr_total_ms", "0" }, new[] { "Maior DPC/ISR (µs)", "dpc_max_us", "0" }, new[] { "GPU: banda VRAM (GB/s)", "gddr7_stream_bw_gbs", "1" }, new[] { "GPU: FP32 (TFLOPS)", "gpu_fp32_tflops", "1" } };

        // ganho só conta se a diferença for maior que a variação entre repetições (senão: empate/ruído)
        static string Ganho(double a, double d, bool maiorMelhor, double ruido)
        {
            if (double.IsNaN(a) || double.IsNaN(d) || a == 0) return "";
            double g = (maiorMelhor ? (d - a) / a : (a - d) / a) * 100;
            string t = (g >= 0 ? "+" : "") + g.ToString("F1") + "%";
            if (!double.IsNaN(ruido) && Math.Abs(d - a) <= ruido) return "≈ " + t + " (ruído)";
            return t;
        }

        static double Ruido(Dictionary<string, double> a, Dictionary<string, double> d, string k)
        {
            double ra = double.NaN, rd = double.NaN, t;
            if (a != null && a.TryGetValue(k + "__r", out t)) ra = t;
            if (d != null && d.TryGetValue(k + "__r", out t)) rd = t;
            if (double.IsNaN(ra) && double.IsNaN(rd)) return double.NaN;
            return Math.Max(double.IsNaN(ra) ? 0 : ra, double.IsNaN(rd) ? 0 : rd);
        }

        void Linhas(string grupo, string[][] mets, Dictionary<string, double> a, Dictionary<string, double> d)
        {
            if (a == null || a.Count == 0) return;
            lvRes.Items.Add(new ListViewItem(new[] { grupo, "", "", "" }) { ForeColor = Tema.Destaque });
            foreach (var m in mets)
            {
                double va, vd; if (!a.TryGetValue(m[1], out va)) continue; if (d == null || !d.TryGetValue(m[1], out vd)) vd = double.NaN;
                string gg = m[2] == "2" ? "" : Ganho(va, vd, m[2] == "1", Ruido(a, d, m[1])); // "2" = informativo, sem melhor/pior
                var li = new ListViewItem(new[] { "   " + m[0], va.ToString("F2"), double.IsNaN(vd) ? "–" : vd.ToString("F2"), gg }) { UseItemStyleForSubItems = false };
                foreach (ListViewItem.ListViewSubItem si in li.SubItems) si.ForeColor = Tema.Texto;
                li.SubItems[1].ForeColor = li.SubItems[2].ForeColor = Tema.Suave;
                if (gg.StartsWith("≈")) li.SubItems[3].ForeColor = Tema.Suave; else if (gg.StartsWith("+")) li.SubItems[3].ForeColor = Tema.Verde; else if (gg.StartsWith("-")) li.SubItems[3].ForeColor = Tema.Vermelho;
                lvRes.Items.Add(li);
            }
        }

        void MostrarResultados()
        {
            lvRes.BeginUpdate(); lvRes.Items.Clear();
            Linhas("JOGO: " + Path.GetFileName(est.JogoTeste ?? est.JogoExe ?? ""), MetJogo, est.JogoAntes, est.JogoDepois);
            double ma, md;
            if (est.JogoAntes != null && est.JogoDepois != null && est.JogoAntes.TryGetValue("auto_cs2", out ma) && est.JogoDepois.TryGetValue("auto_cs2", out md) && ma != md)
                lvRes.Items.Add(new ListViewItem(new[] { "   Atenção: ANTES e DEPOIS do jogo foram medidos de jeitos diferentes (automático x F10); o ganho do jogo não vale", "", "", "" }) { ForeColor = Tema.Vermelho });
            // quem limita o FPS: com a placa de vídeo folgada, o processador é o gargalo (overclock da placa não muda nada nesse jogo)
            double uso; var ult = est.JogoDepois != null && est.JogoDepois.ContainsKey("gpu_uso_pct") ? est.JogoDepois : est.JogoAntes;
            if (ult != null && ult.TryGetValue("gpu_uso_pct", out uso) && !double.IsNaN(uso))
                lvRes.Items.Add(new ListViewItem(new[] { uso >= 95 ? "   Quem limita o FPS: a placa de vídeo (está no máximo)" : uso < 85 ? "   Quem limita o FPS: o processador (a placa de vídeo tem folga)" : "   Quem limita o FPS: os dois estão perto do limite", "", "", "" }) { ForeColor = Tema.Suave });
            Linhas("SISTEMA", MetSis, est.SistemaAntes, est.SistemaDepois);
            if (lvRes.Items.Count == 0) lvRes.Items.Add(new ListViewItem(new[] { "Nenhuma medição ainda. Clique em Medir ANTES.", "", "", "" }) { ForeColor = Tema.Suave });
            lvRes.EndUpdate();
        }

        // ============================================================ backup e registro
        void MontarRegistro()
        {
            var p = paginas["registro"];
            cBackup = new Cartao("Backup");
            lblBackup = Rotulo("", Tema.Corpo, Tema.Texto, false); lblBackup.Location = new Point(Tema.P(16), Tema.P(38));
            btnDesfazerTudo = new Botao("Desfazer tudo", EstiloBotao.Perigo) { Size = new Size(Tema.P(170), Tema.P(36)), Icone = "" };
            btnPonto = new Botao("Criar ponto de restauração", EstiloBotao.Secundario) { Size = new Size(Tema.P(230), Tema.P(36)) };
            btnPasta = new Botao("Abrir pasta do backup", EstiloBotao.Secundario) { Size = new Size(Tema.P(190), Tema.P(36)), Icone = "" };
            btnRelatorio = new Botao("Abrir relatório", EstiloBotao.Secundario) { Size = new Size(Tema.P(150), Tema.P(36)) };
            btnDesfazerTudo.Click += (s, e) => DesfazerTudo();
            btnPonto.Click += (s, e) => { if (Otim.Est == null) return; pontoFeito = false; Rodar("Criando ponto de restauração…", () => { return GarantirPonto(true) ? "Ponto de restauração criado (ou já havia um das últimas 24 horas)." : "Não deu para criar o ponto de restauração: o Windows recusou. O backup próprio do app continua valendo."; }, false); };
            btnPasta.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + Core.Base + "\""); } catch { } };
            btnRelatorio.Click += (s, e) =>
            {
                string f = Path.Combine(Core.Base, "relatorio.txt");
                if (File.Exists(f)) Process.Start("notepad.exe", "\"" + f + "\""); else Avisar("Ainda não há relatório: ele é gerado depois do Medir DEPOIS.");
            };
            cBackup.Controls.AddRange(new Control[] { lblBackup, btnDesfazerTudo, btnPonto, btnPasta, btnRelatorio });

            var cLog = new Cartao("Registro do que o app fez");
            txtLog = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, BackColor = Color.FromArgb(14, 14, 18), ForeColor = Color.FromArgb(190, 190, 200), BorderStyle = BorderStyle.None, Font = Tema.Mono, WordWrap = true };
            cLog.Controls.Add(txtLog); Tema.Escurecer(txtLog);
            p.Controls.AddRange(new Control[] { cBackup, cLog });
            this.cLog = cLog;
            p.Resize += (s, e) => LayoutRegistro();
        }

        Cartao cLog;
        void LayoutRegistro()
        {
            var p = paginas["registro"];
            int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, y = p.Padding.Top;
            if (w < 100) return;
            // texto quebra na largura e os botões descem para a linha de baixo quando não cabem
            lblBackup.MaximumSize = new Size(w - Tema.P(32), 0); lblBackup.AutoSize = true;
            int bx = Tema.P(16), by = lblBackup.Bottom + Tema.P(14);
            foreach (var b in new[] { btnDesfazerTudo, btnPonto, btnPasta, btnRelatorio })
            {
                if (bx > Tema.P(16) && bx + b.Width > w - Tema.P(16)) { bx = Tema.P(16); by += b.Height + Tema.P(10); }
                b.Location = new Point(bx, by); bx += b.Width + Tema.P(10);
            }
            cBackup.SetBounds(x0, y, w, by + btnDesfazerTudo.Height + Tema.P(18));
            y += cBackup.Height + Tema.P(14);
            cLog.SetBounds(x0, y, w, Math.Max(Tema.P(100), p.ClientSize.Height - p.Padding.Bottom - y));
            txtLog.SetBounds(Tema.P(16), Tema.P(36), cLog.Width - Tema.P(26), cLog.Height - Tema.P(46));
        }

        void AtualizarBackupInfo()
        {
            int n = Core.Backup.Count;
            string g = ""; try { string f = Path.Combine(Core.Base, "guardiao_ultimo.txt"); if (File.Exists(f)) g = "   •   Guardião: " + File.ReadAllText(f).Trim(); } catch { }
            lblBackup.Text = n + " mudança(s) guardada(s) com o valor original, prontas para desfazer." + g + "\nPasta: " + Core.Base + "\nTambém é criado um ponto de restauração do Windows antes da primeira mudança.";
            LayoutRegistro(); // a altura do texto pode ter mudado
        }

        void DesfazerTudo()
        {
            if (ocupado || Otim.Est == null || !bRecomendado.Enabled) return; // ainda lendo o backup e o PC
            if (MessageBox.Show(this, "Desfazer TODAS as mudanças feitas pelo app e voltar o PC ao estado anterior?", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Rodar("Desfazendo tudo…", () =>
            {
                if (Core.Simular) Core.Log("[simulação] desfazer não executado");
                else { Reverter.Tudo(); Otim.ZerarRegras(); }
                est = Core.CarregarEstado(); Otim.Est = est;
                if (!Core.Simular) MarcarReinicio();
                if (!Core.Simular && Reverter.UltimasFalhas > 0 && Jogos.NaBateria() && Core.Backup.Any(m => m.Nome == Jogos.MODO_NOME)) return "O modo de energia só volta com o notebook na tomada. Ligue o carregador e clique em Desfazer tudo de novo.";
                if (!Core.Simular && Reverter.UltimasFalhas > 0) return Reverter.UltimasFalhas + " mudança(s) não voltaram e continuam no backup. Reinicie e clique em Desfazer tudo de novo.";
                return "Tudo desfeito. Reinicie o PC para concluir.";
            }, false);
        }

        // ============================================================ preparação e atualização
        void Preparar()
        {
            try
            {
                Status("Preparando as ferramentas…", -1);
                Core.ExtrairFerramentas();
                est = Core.CarregarEstado();
                Core.CarregarBackup();
                Otim.Est = est;
                if (!Core.Simular) { Reverter.Aposentar(); est = Otim.Est; Reverter.AnotarSistemaSeFalta(); }
                // com o app aberto o Guardião espera: se o PC caiu com o overclock, o degrau baixa já aqui, antes de o Afterburner abrir
                if (!Core.Simular && captura == null) try { OcSeguro.BaixarSeCaiu(); } catch (Exception e) { Core.Log("aviso: conferência do overclock: " + e.Message); }
                // o motivo vale para a vez em que deu errado: reinício, internet e driver podem ter mudado. O que ficou pela metade continua avisando
                foreach (var f in est.Falhas.Keys.Where(x => !est.Ativos.Contains(x) || Catalogo.EhDriver(x)).ToList()) est.Falhas.Remove(f);
                // 5.0: o perfil NVIDIA não inclui mais "preferir desempenho máximo" (no CS2 piorou o 0,1% low em 9%).
                // Quem ativou o perfil numa versão antiga ainda tinha esse valor no backup, e o guardião o reaplicava: volta ao original.
                if (!Core.Simular && !est.Ativos.Contains("nvidiamax"))
                    foreach (var m in Core.Backup.Where(x => x.Tipo == "drs" && x.Item == "nvidiaperfil" && x.Nome == "0x1057EB71").ToList())
                        if (Reverter.Desfazer(m)) { Core.Backup.Remove(m); Core.SalvarBackup(); Core.Log("Perfil NVIDIA: 'preferir desempenho máximo' voltou ao valor original (" + m.Antes + ")."); }
                if (est.ReinicioPendente && !MesmoBoot(est.BootRef)) { est.ReinicioPendente = false; Core.SalvarEstado(est); }
                // backup da versão 3 (sem a lista de ativas): o que tem valor guardado está ligado
                if (est.Ativos.Count == 0 && Core.Backup.Count > 0)
                {
                    est.Ativos = Core.Backup.Select(m => m.Item).Where(i => !string.IsNullOrEmpty(i) && i != "continuar").Distinct().ToList();
                    Core.SalvarEstado(est);
                    Core.Log("Backup da versão anterior: " + est.Ativos.Count + " otimização(ões) marcadas como ativas.");
                }
                if (captura == null) ConferirUsuario();
                Status("Analisando todas as peças e configurações do PC…", -1);
                an = Analisador.Rodar();
                Otim.An = an;
                // 5.2: com menos de 16 GB, desligar o SysMain tirava junto a compressão de memória; quem já tinha desligado volta ao original
                if (!Core.Simular && est.Ativos.Contains("sysmain") && PcFraco.PrecisaSysMain(an) && Reverter.Item("sysmain") == 0)
                { est.Ativos.Remove("sysmain"); Core.SalvarEstado(est); Core.Log("SysMain voltou ao original: com " + an.RamGB + " GB de RAM ele é necessário para a compressão de memória."); }
                // até a 5.9.9 "USB sempre acordado" ligava também em notebook: só gastava bateria
                if (!Core.Simular && an.Notebook && est.Ativos.Contains("usb") && Reverter.Item("usb") == 0) { est.Ativos.Remove("usb"); Core.SalvarEstado(est); Core.Log("USB sempre acordado voltou ao original: em notebook só gastava bateria."); }
                // até a 5.9.9 "Kernel fixo na RAM" valia com 16 GB e desligava a compressão de memória
                if (!Core.Simular && est.Ativos.Contains("memoria") && PcFraco.PrecisaSysMain(an) && Reverter.Item("memoria") == 0) { est.Ativos.Remove("memoria"); Core.SalvarEstado(est); Core.Log("Kernel fixo na RAM voltou ao original: com " + an.RamGB + " GB de RAM a compressão de memória ajuda mais."); }
                Reverter.AposentarPeloPc(an); if (Reverter.Devolvidos > 0 && est.Pendentes.Count == 0 && est.Fase != "aguardando_reboot") MarcarReinicio();
                Cs2Bench.DevolverPendente(); Otim.RenovarCs2();
                Otim.RenovarRegras(); ConfigJogos.ConsertarEnhanced();
                try { Afterburner.AtrasarAbertura(); } catch (Exception e) { Core.Log("aviso: tarefa do Afterburner: " + e.Message); }
                itens = Catalogo.Montar(an);
                // app fechado no meio de uma otimização: o original está no backup, mas ela não chegou a ser marcada como ligada (e ninguém conseguiria desligar só ela)
                if (!Core.Simular)
                {
                    var soltas = Core.Backup.SelectMany(m => new[] { m.Item }.Concat(m.Tambem ?? new List<string>())).Distinct().Where(i => !est.Ativos.Contains(i) && itens.Any(x => x.Id == i && !x.Acao)).ToList();
                    if (soltas.Count > 0) { est.Ativos.AddRange(soltas); foreach (var s in soltas) est.Falhas[s] = "o app fechou no meio dela: use o 1 clique para completar, ou desligue aqui para desfazer"; Core.SalvarEstado(est); itens = Catalogo.Montar(an); Core.Log("Ficaram pela metade na última vez e foram marcadas como ligadas, para dar para desligar: " + string.Join(", ", soltas)); }
                }
                LerNovidades();
                bool faltaTerminar = !Core.Simular && captura == null && est.Pendentes.Count > 0;
                if (!Core.Simular && !(est.ReinicioPendente && (faltaTerminar || (est.Fase == "aguardando_reboot" && !continuar))) && (continuar || Reverter.TarefaExiste("OtimizadorGabriel_Continuar"))) Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000); // some com a tarefa transitória
                UI(() =>
                {
                    MostrarPc(); MontarCartoes(); MostrarResultados(); AtualizarTela(); CarregarApps(); CarregarDebloat();
                    if (!string.IsNullOrEmpty(est.JogoTeste ?? est.JogoExe)) txtJogo.Text = est.JogoTeste ?? est.JogoExe;
                    foreach (var b in new[] { bRecomendado, bJogos, bMaximo, bCompleta }) b.Enabled = true;
                    if (txtBusca.Text.Trim().Length >= 2) Buscar(txtBusca.Text); // digitou antes de a análise terminar
                    if (est.Fase == "aguardando_reboot")
                    {
                        Ir("teste");
                        if (continuar && est.ReinicioPendente) Avisar("Ainda não deu para medir: o PC não reiniciou de verdade desde as mudanças. Reinicie pelo menu Iniciar e depois clique em Medir DEPOIS.");
                        else if (continuar) Rodar("Teste final depois do reinício…", () =>
                        {
                            if (!faltaTerminar) return TesteFinal(true);
                            string t = Terminar(); if (!trocouDriver) return TesteFinal(true);
                            AbrirDepoisDoReinicio(); return t + " O teste DEPOIS também fica para depois do reinício."; // medir com o driver pela metade daria número errado
                        }, false, true);
                        else if (faltaTerminar && !est.ReinicioPendente) Rodar("Terminando o que faltava…", () => Terminar() + (trocouDriver ? " Depois, clique em Medir DEPOIS para ver o ganho." : " Falta o teste DEPOIS para medir o ganho: clique em Medir DEPOIS."), true);
                        else Status("Falta o teste DEPOIS para medir o ganho: clique em Medir DEPOIS.", -2);
                    }
                    else if (faltaTerminar && !est.ReinicioPendente) Rodar("Terminando o que faltava…", Terminar, true);
                    else if (faltaTerminar) Status("Reinicie o PC para o app terminar: " + string.Join(" e ", est.Pendentes.Select(x => x == "afterburneroc" ? "overclock" : x == "amddriver" ? "painel da AMD" : "perfil da Radeon")) + ".", -2);
                    else Status("Pronto. Ligue cada otimização no interruptor dela (vale na hora) ou use a otimização com 1 clique no Início.", -2);
                    if (Reverter.Devolvidos > 0 && !ocupado) Avisar("A versão nova devolveu " + Reverter.Devolvidos + " ajuste(s) antigos que atrapalhavam. Reinicie o PC para valer por inteiro.");
                    if (captura != null) new Thread(Capturar) { IsBackground = true }.Start();
                });
            }
            catch (Exception e) { Core.Log("ERRO na preparação: " + e); Status("Erro ao preparar: " + e.Message, -2);
                if (captura == null) UI(() => MessageBox.Show(this, "O app não conseguiu se preparar neste PC:\n\n" + e.Message + "\n\nFeche e abra de novo. Se repetir, o detalhe está em " + Core.Base + ", no arquivo log.txt.", "Otimizador Gabriel", MessageBoxButtons.OK, MessageBoxIcon.Error)); }
        }

        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr h, uint acesso, out IntPtr token);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        // quem está usando o PC (dono do Explorer) é a mesma conta que abriu o app como administrador?
        // Se o UAC pediu a senha de OUTRA conta, os ajustes de usuário (mouse, Discord, tarefas de logon) iriam para ela.
        static string UsuarioDaTela()
        {
            try
            {
                int sessao = Process.GetCurrentProcess().SessionId;
                foreach (var p in Process.GetProcessesByName("explorer"))
                {
                    if (p.SessionId != sessao) continue;
                    IntPtr tk;
                    if (!OpenProcessToken(p.Handle, 0x0008, out tk)) continue;
                    try { using (var id = new System.Security.Principal.WindowsIdentity(tk)) return id.Name; } finally { CloseHandle(tk); }
                }
            }
            catch { }
            return null;
        }

        void ConferirUsuario()
        {
            string tela = UsuarioDaTela(), app = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            if (tela == null || string.Equals(tela, app, StringComparison.OrdinalIgnoreCase)) return;
            Core.Log("aviso: o PC está na conta " + tela + ", mas o app foi aberto como " + app + ".");
            UI(() => MessageBox.Show(this, "O app foi aberto com a senha de outra conta (" + app + "), mas quem está usando o PC é " + tela + ".\n\n" +
                "As otimizações de sistema valem para todos, mas as de usuário (mouse, Discord, notificações e tarefas que rodam ao entrar) vão para a conta " + app + ", não para " + tela + ".\n\n" +
                "Para otimizar a conta " + tela + ", entre com uma conta de administrador ou torne " + tela + " administrador antes.", "Otimizador Gabriel", MessageBoxButtons.OK, MessageBoxIcon.Warning));
        }

        void MostrarPc()
        {
            Func<string, string> v = x => string.IsNullOrEmpty(x) || x == "?" ? "não identificado" : x;
            var l = new List<string[]>
            {
                new[] { "CPU", v(an.Cpu) + (an.Nucleos > 0 ? "  (" + an.Nucleos + " núcleos / " + an.Threads + " threads)" : "") },
                new[] { "GPU", v(an.GpuNome) + (string.IsNullOrEmpty(an.GpuDriver) ? "" : "  (driver " + an.GpuDriver + ")") },
                new[] { "RAM", an.RamGB > 0 ? an.RamTexto : "não identificada" },
                new[] { "Placa", v(an.Placa) + (string.IsNullOrEmpty(an.Bios) || an.Bios == "?" ? "" : "  (BIOS " + an.Bios + ")") },
                new[] { "Disco", an.Discos.Count > 0 ? string.Join("  |  ", an.Discos) : "não identificado" },
                new[] { "Rede", an.Redes.Count > 0 ? string.Join("  |  ", an.Redes) : "nenhuma conectada" },
                new[] { "Windows", v(an.Windows) },
                new[] { "Energia", v(an.Plano) + (an.Notebook ? "  (notebook)" : "") },
            };
            if (an.Vbs == 2) l.Add(new[] { "VBS", an.Hvci == 0 ? "ligado, sem a Integridade de Memória (a parte que pesa)" : "LIGADO — custa desempenho" + (an.Hypervisor ? " (hipervisor ativo)" : ""), an.Hvci == 0 ? "" : "!" });
            else if (an.Vbs == 0) l.Add(new[] { "VBS", "desligado" });
            if (an.Fraco) l.Add(new[] { "Perfil", "PC mais fraco: as otimizações mais leves de interface já vêm no Recomendado", "!" });
            linhasPc = l.ToArray();
            MontarFichaPc(v);
            gGpu.Detalhe = v(an.GpuNome); gCpu.Detalhe = an.Nucleos > 0 ? an.Nucleos + " núcleos / " + an.Threads + " threads" : gCpu.Detalhe;
            cBios.Visible = an.Recomendacoes.Any(r => !r.StartsWith("PC detectado"));
            lblBios.Text = string.Join("\n", an.Recomendacoes.Where(r => !r.StartsWith("PC detectado")).Select(r => "•  " + r));
            LayoutInicio();
        }

        // ficha visual: valor principal em destaque e o detalhe ao lado
        void MontarFichaPc(Func<string, string> v)
        {
            var ps = new List<FichaPc.Peca>();
            Action<string, string, string, string, Color?> add = (ic, nome, valor, det, cor) => ps.Add(new FichaPc.Peca { Icone = ic, Nome = nome, Valor = valor, Detalhe = det, Cor = cor });
            string cpu = Regex.Replace(v(an.Cpu), @"\s+(\d+-Core\s+)?Processor\b|\(R\)|\(TM\)|\s+CPU\b", "").Replace("  ", " ").Trim();
            add("\uE950", "Processador", cpu, an.Nucleos > 0 ? an.Nucleos + " núcleos · " + an.Threads + " threads" : null, null);
            add("\uE7F4", "Placa de vídeo", v(an.GpuNome), string.IsNullOrEmpty(an.GpuDriver) ? null : "driver " + an.GpuDriver, null);
            string ram = an.RamGB > 0 ? an.RamTexto : "não identificada", ramDet = null;
            int ia = ram.IndexOf(" a "); if (ia > 0) { ramDet = ram.Substring(ia + 3).Replace("(1 pente(s))", "(1 pente)").Replace("pente(s)", "pentes").Replace(" (", " · ").Replace(")", ""); ram = ram.Substring(0, ia); }
            add("\uE964", "Memória RAM", ram, ramDet, null);
            add("\uE977", "Placa-mãe", v(an.Placa), string.IsNullOrEmpty(an.Bios) || an.Bios == "?" ? null : "BIOS " + an.Bios, null);
            // "Modelo (SSD, 477 GB)" vira valor "Modelo" e detalhe "SSD · 477 GB"; "Tipo - Placa (1 Gbps)" vira "Placa" e "Tipo · 1 Gbps"
            Func<string, string[]> partir = t =>
            {
                string pre = null, det = null; var m = Regex.Match(t, @"^(.*?)\s*\(([^()]*)\)\s*$");
                if (m.Success) { t = m.Groups[1].Value; det = m.Groups[2].Value.Replace(", ", " · "); }
                int h = t.IndexOf(" - "); if (h > 0 && h < 20) { pre = t.Substring(0, h); t = t.Substring(h + 3); }
                return new[] { t.Trim(), string.Join(" · ", new[] { pre, det }.Where(z => !string.IsNullOrEmpty(z))) };
            };
            Func<int, string, string, string> mais = (n, um, varios) => n <= 1 ? null : "+" + (n - 1) + " " + (n == 2 ? um : varios);
            Func<string, string, string> juntar = (a, b) => string.Join(" · ", new[] { a, b }.Where(z => !string.IsNullOrEmpty(z)));
            if (an.Discos.Count > 0) { var d = partir(an.Discos[0]); add("\uEDA2", "Armazenamento", d[0], juntar(d[1], mais(an.Discos.Count, "disco", "discos")), null); }
            else add("\uEDA2", "Armazenamento", "não identificado", null, null);
            if (an.Redes.Count > 0)
            {
                var r = partir(an.Redes[0]);
                bool wifi = an.Redes[0].IndexOf("Wi-Fi", StringComparison.OrdinalIgnoreCase) >= 0 || an.Redes[0].IndexOf("Wireless", StringComparison.OrdinalIgnoreCase) >= 0;
                add(wifi ? "\uE701" : "\uE839", "Rede", r[0], juntar(r[1], mais(an.Redes.Count, "rede", "redes")), null);
            }
            else add("\uE839", "Rede", "nenhuma conectada", null, null);
            string win = v(an.Windows).Replace("Microsoft ", ""), winDet = null;
            var mb = Regex.Match(win, @"\s*\((build [^)]+)\)"); if (mb.Success) { winDet = mb.Groups[1].Value; win = win.Remove(mb.Index, mb.Length); }
            add("\uE770", "Sistema", win, winDet, null);
            add("\uE945", "Plano de energia", v(an.Plano), an.Notebook ? "notebook" : null, null);
            if (an.Vbs == 2) add("\uEA18", "Segurança (VBS)", "Ligada", an.Hvci == 0 ? "sem a Integridade de Memória, que é o que pesa" : "custa desempenho" + (an.Hypervisor ? " · hipervisor ativo" : ""), an.Hvci == 0 ? Tema.Verde : Tema.Destaque);
            else if (an.Vbs == 0) add("\uEA18", "Segurança (VBS)", "Desligada", "sem custo de desempenho", Tema.Verde);
            if (an.Fraco) add("\uE9D9", "Perfil", "PC mais fraco", "Recomendado com ajustes leves", Tema.Destaque);
            fichaPc.Pecas = ps; fichaPc.Invalidate();
        }

        string TextoPc()
        {
            var sb = new StringBuilder();
            foreach (var l in linhasPc) sb.AppendLine(l[0].PadRight(9) + l[1]);
            return sb.ToString();
        }

        // redesenha contadores, cartões e a faixa de reinício
        void AtualizarTela()
        {
            if (est == null) return;
            bool altura = false; var mexidos = new HashSet<string>(); try { foreach (var m in Core.Backup.ToList()) if (m.DaPessoa && m.Item != null) mexidos.Add(m.Item); } catch { }
            foreach (var c in cartoes.Concat(cartoesBusca))
            {
                string falha; est.Falhas.TryGetValue(c.It.Id, out falha); if (c.Falha != falha) { c.Falha = falha; altura = true; }
                c.Ativo = est.Ativos.Contains(c.It.Id); c.Trabalhando = ocupado && c.Trabalhando; c.Enabled = !ocupado;
                string info; c.Info = est.Resumo.TryGetValue(c.It.Id, out info) ? info : c.Ativo && mexidos.Contains(c.It.Id) ? "parte mudada fora do app" : null;
                if (c.It.Id == "jogo" && c.Ativo && !string.IsNullOrEmpty(est.JogoExe)) c.Info = Path.GetFileName(est.JogoExe);
                c.Invalidate();
            }
            if (altura) { if (Catalogo.Ordem.Contains(atual)) LayoutCartoes(atual); else if (atual == "busca") LayoutBusca(); }
            foreach (var cat in Catalogo.Ordem)
            {
                var daCat = itens.Where(i => i.Categoria == cat && i.Motivo == null && (i.Acao || Conta(i))).ToList();
                menu[cat].Contador = cat == Catalogo.LIMP ? daCat.Count.ToString() : daCat.Count(i => est.Ativos.Contains(i.Id)) + "/" + daCat.Count;
                menu[cat].Invalidate();
            }
            int total = itens.Count(i => !i.Acao && i.Motivo == null && Conta(i)), ativas = itens.Count(i => !i.Acao && i.Motivo == null && Conta(i) && est.Ativos.Contains(i.Id));
            nivel.Contador = ativas + " de " + total + " otimizações ativas";
            nivel.Valor = total == 0 ? 0 : (float)ativas / total;
            var av = new List<KeyValuePair<string, Color>>();
            Action<string, Color> aviso = (t, c) => av.Add(new KeyValuePair<string, Color>(t, c));
            if (ativas == 0) aviso("Nada otimizado ainda. Use a otimização com 1 clique abaixo ou entre nas categorias do menu.", Tema.Suave);
            else if (ativas == total) aviso("Tudo de 1 clique que se aplica a este PC está ativo. Os opcionais ficam em cada página.", Tema.Verde);
            else aviso("Faltam " + (total - ativas) + " otimização(ões) que se aplicam a este PC.", Tema.Destaque);
            if (est.Falhas.Count > 0) aviso(est.Falhas.Count + " não deu(ram) certo: o motivo está no cartão.", Tema.Vermelho);
            if (!est.ReinicioPendente && est.Ativos.Contains("amddriver") && itens.Any(i => i.Id == "radeonperfil" && i.Motivo == null && !est.Ativos.Contains(i.Id))) aviso("Falta 1 passo do driver novo: ligue \"Radeon: perfil de FPS\" em GPU & Jogos.", Tema.Amarelo);
            if (est.ReinicioPendente) aviso("Reinício pendente para concluir algumas mudanças.", Tema.Amarelo);
            if (est.Fase == "aguardando_reboot") aviso("Falta o teste DEPOIS (página Teste de desempenho).", Tema.Amarelo);
            else if (est.Fase == "concluido" && est.SistemaDepois.Count > 0) aviso("Teste antes × depois concluído: veja em Teste de desempenho.", Tema.Verde);
            aviso("Backup: " + Core.Backup.Count + " valor(es) original(is) guardado(s).", Tema.Suave);
            nivel.Avisos = av; nivel.Invalidate();
            LayoutInicio();
            cSit.Invalidate();
            faixa.Visible = est.ReinicioPendente;
            if (novidades != null) lblNovos.Text = novidades;
            faixaNovos.Visible = novidades != null;
            foreach (var b in new Control[] { btnAcaoA, btnAcaoB, bRecomendado, bJogos, bMaximo, bCompleta, btnAntes, btnDepois, btnDesfazerTudo, btnPonto, btnReiniciar, btnNovos, btnDepoisNovos })
                b.Enabled = !ocupado && an != null;
            if (atual == "registro") AtualizarBackupInfo();
        }

        // ============================================================ execução em segundo plano
        // roda uma tarefa fora da tela (a janela não trava); trabalho devolve a mensagem final
        void Rodar(string status, Func<string> trabalho, bool alteraPc) { Rodar(status, trabalho, alteraPc, false); }
        void LerNovidades() { try { novidades = an == null || est == null ? null : Otim.Novidades(); } catch { novidades = null; } }
        void Rodar(string status, Func<string> trabalho, bool alteraPc, bool cancelavel)
        {
            if (ocupado) return;
            ocupado = true; Status(status, -1); AtualizarTela();
            Testes.Cancelado = false;
            if (cancelavel) { btnCancelar.Enabled = true; btnCancelar.Visible = true; }
            new Thread(() =>
            {
                string fim = null;
                try { if (alteraPc) GarantirPonto(false); fim = trabalho(); }
                catch (Exception e) { Core.Log("ERRO: " + e); fim = "Erro: " + e.Message; }
                finally
                {
                    LerNovidades();
                    if (fechando) UI(() => { ocupado = false; Close(); });
                    if (Testes.Cancelado) fim = "Teste cancelado. Nada do que foi medido nesta rodada foi salvo.";
                    UI(() => { ocupado = false; btnCancelar.Visible = false; AtualizarTela(); if (atual == "apps") AtualizarDebloat(); CarregarApps(); Status(fim ?? "Pronto.", -2); Notificar(fim); });
                }
            }) { IsBackground = true }.Start();
        }

        // na tela que mudou, e voltando sozinha: se ela ficou preta, ninguém consegue clicar
        bool ConfirmarTela(string device, string texto)
        {
            bool sim = false;
            try
            {
                Invoke(new Action(() =>
                {
                    using (var f = new Form { Text = "Otimizador Gabriel", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, TopMost = true, ShowInTaskbar = true, BackColor = Tema.Fundo, ForeColor = Tema.Texto, Font = Tema.Corpo, ClientSize = new Size(Tema.P(440), Tema.P(150)), StartPosition = FormStartPosition.Manual })
                    using (var rel = new System.Windows.Forms.Timer { Interval = 1000 })
                    {
                        int falta = 20;
                        var l = new Label { Text = texto, Bounds = new Rectangle(Tema.P(20), Tema.P(16), Tema.P(400), Tema.P(64)) };
                        var ok = new Button { Text = "Manter", FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.OK, Bounds = new Rectangle(Tema.P(20), Tema.P(94), Tema.P(150), Tema.P(38)) };
                        var nao = new Button { Text = "Voltar (" + falta + ")", FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel, Bounds = new Rectangle(Tema.P(180), Tema.P(94), Tema.P(150), Tema.P(38)) };
                        f.Controls.AddRange(new Control[] { l, ok, nao }); f.AcceptButton = nao; f.CancelButton = nao; // Enter às cegas, com a tela preta, volta a taxa
                        var a = (Screen.AllScreens.FirstOrDefault(x => string.Equals(x.DeviceName, device, StringComparison.OrdinalIgnoreCase)) ?? Screen.PrimaryScreen).WorkingArea;
                        f.Location = new Point(a.X + (a.Width - f.Width) / 2, a.Y + (a.Height - f.Height) / 2);
                        rel.Tick += (s, e) => { falta--; nao.Text = "Voltar (" + falta + ")"; if (falta <= 0) f.DialogResult = DialogResult.Cancel; };
                        f.Shown += (s, e) => { rel.Start(); f.Activate(); nao.Select(); };
                        sim = f.ShowDialog() == DialogResult.OK;
                    }
                }));
            }
            catch (Exception e) { Core.Log("   aviso: não deu para perguntar sobre a tela (" + e.Message + ")"); }
            return sim;
        }

        volatile bool fechando; // a pessoa mandou fechar: o passo atual termina e a janela fecha
        // fechar no meio de uma tarefa deixaria uma otimização pela metade: pergunta antes
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (ocupado && e.CloseReason == CloseReason.UserClosing && captura == null)
            {
                var r = MessageBox.Show(this, fechando ? "Ainda falta terminar: " + lblStatus.Text + "\n\nFechar à força agora pode deixar essa parte pela metade (dá para desfazer depois). Fechar à força?"
                    : "O app ainda está trabalhando (" + lblStatus.Text + ").\n\nSe continuar, ele termina só o passo atual, não começa os outros e fecha sozinho. O que já foi aplicado continua valendo e pode ser desfeito depois.\n\nFechar?",
                    "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (r != DialogResult.Yes) { e.Cancel = true; return; }
                if (ocupado && !fechando) { e.Cancel = true; fechando = true; btnCancelar.Enabled = false; if (Core.Baixando) Core.PararDownload = true; new Thread(Testes.Cancelar) { IsBackground = true }.Start(); return; }
            }
            base.OnFormClosing(e);
        }

        void Status(string t, int progresso)
        {
            UI(() => { if (t != null) lblStatus.Text = t; lblStatus.ForeColor = progresso == -2 ? Tema.Suave : Tema.Texto; barra.Valor = progresso; });
        }

        // ponto de restauração do Windows antes da PRIMEIRA mudança da sessão
        bool GarantirPonto(bool forcar)
        {
            if (Core.Simular || (pontoFeito && !forcar)) return true;
            Status("Criando ponto de restauração do Windows (só antes da primeira mudança)…", -1);
            string r = Core.PS("Enable-ComputerRestore -Drive \"$env:SystemDrive\\\" -ErrorAction SilentlyContinue; Checkpoint-Computer -Description 'Otimizador Gabriel' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop -WarningAction SilentlyContinue; 'OK'", 180000);
            bool criou = Regex.IsMatch(r, @"(?m)^\s*OK\s*$");
            Core.Log("Ponto de restauração: " + (criou ? "criado (ou já havia um nas últimas 24 h)" : "não criado (" + r.Trim() + ") — o backup próprio do app continua valendo"));
            pontoFeito = true; return criou;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        // a hora do boot é calculada: um acerto do relógio pode mudar o minuto sem ter havido reinício
        static bool MesmoBoot(string r) { DateTime a, b; return DateTime.TryParse(r, out a) && DateTime.TryParse(BootAtual(), out b) && Math.Abs((a - b).TotalMinutes) <= 1; }
        static string BootAtual() { return DateTime.Now.AddMilliseconds(-(double)GetTickCount64()).ToString("yyyy-MM-dd HH:mm"); }

        void MarcarReinicio()
        {
            est.ReinicioPendente = true; est.BootRef = BootAtual(); Core.SalvarEstado(est);
        }

        void Reiniciar(bool perguntar = true)
        {
            if (perguntar && MessageBox.Show(this, "Reiniciar o PC agora? Salve o que estiver aberto.", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (Core.Simular) { Status("[simulação] o PC seria reiniciado agora.", -2); return; }
            Core.Run("shutdown.exe", "/r /t 0", 10000); // com espera maior que zero o Windows força o fechamento (/f) e corta a Steam e o que não foi salvo
            if (Core.Codigo != 0) Avisar("Não deu para reiniciar pelo app. Reinicie pelo menu Iniciar.");
        }

        string EscolherExe(string titulo)
        {
            using (var d = new OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = titulo })
            {
                string common = an == null || string.IsNullOrEmpty(an.SteamPath) ? null : Path.Combine(an.SteamPath.Replace('/', '\\'), @"steamapps\common");
                if (common != null && Directory.Exists(common)) d.InitialDirectory = common;
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
            }
        }

        bool GerarRelatorio()
        {
            var sb = new StringBuilder();
            sb.AppendLine("OTIMIZADOR GABRIEL " + Versao + " - RELATÓRIO (" + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + ")\r\n");
            string pc = ""; try { pc = (string)Invoke(new Func<string>(TextoPc)); } catch { }
            sb.AppendLine(pc);
            foreach (var r in an.Recomendacoes) sb.AppendLine("DICA: " + r);
            sb.AppendLine("\r\nRESULTADOS (antes -> depois, ganho):");
            Action<string[][], Dictionary<string, double>, Dictionary<string, double>> L = (mets, a, d) =>
            {
                if (a == null) return;
                foreach (var m in mets) { double va, vd; if (a.TryGetValue(m[1], out va) && d != null && d.TryGetValue(m[1], out vd)) sb.AppendLine(string.Format("  {0,-32} {1,10:F2} -> {2,10:F2}   {3}", m[0], va, vd, (m[2] == "2" ? "" : Ganho(va, vd, m[2] == "1", Ruido(a, d, m[1]))))); }
            };
            L(MetJogo, est.JogoAntes, est.JogoDepois); L(MetSis, est.SistemaAntes, est.SistemaDepois);
            sb.AppendLine("  (≈ ... (ruído) = diferença menor que a variação entre repetições do mesmo teste: não conta como ganho)");
            sb.AppendLine("\r\nATIVAS AGORA:"); foreach (var it in itens.Where(i => est.Ativos.Contains(i.Id))) sb.AppendLine("  + " + it.Titulo);
            sb.AppendLine("\r\nDESLIGADAS OU QUE NÃO SE APLICAM:"); foreach (var it in itens.Where(i => !i.Acao && !est.Ativos.Contains(i.Id))) sb.AppendLine("  - " + it.Titulo + (it.Motivo != null ? " (" + it.Motivo + ")" : ""));
            sb.AppendLine("\r\nPara desfazer: abra o app, página Backup e registro, 'Desfazer tudo'. Backup em " + Core.Base);
            string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OtimizadorGabriel_Relatorio.txt");
            try { File.WriteAllText(f, sb.ToString(), Encoding.UTF8); File.Copy(f, Path.Combine(Core.Base, "relatorio.txt"), true); Core.Log("Relatório salvo em " + f); return true; }
            catch (Exception e) { Core.Log("aviso: relatório não salvo (" + e.Message + ")"); return false; }
        }

        // conferência visual (só --simular --captura=pasta): salva cada página em PNG e fecha
        void Capturar()
        {
            try
            {
                Directory.CreateDirectory(captura);
                var rel = new StringBuilder();
                if (autoteste)
                {
                    est.JogoExe = @"C:\Jogos\teste\cs2.exe";
                    var lig = itens.Where(i => i.Motivo == null).ToList();
                    // 1) uma por uma: liga sozinha, confere o backup, desfaz e confere que não sobrou nada
                    rel.AppendLine("== uma por uma ==");
                    int okUm = 0, totUm = 0;
                    Func<string, int> doItem = id => { Core.CarregarBackup(); return Core.Backup.Count(m => m.Item == id || (m.Tambem != null && m.Tambem.Contains(id))); };
                    foreach (var it in lig)
                    {
                        totUm++;
                        Core.Log("> [autoteste uma por uma] " + it.Titulo);
                        bool a = Otim.Ativar(it);
                        if (it.Acao) { if (a) okUm++; rel.AppendLine((a ? "OK    " : "FALHOU") + " " + it.Id.PadRight(18) + " ação única (limpeza)"); continue; }
                        int n = doItem(it.Id); bool ativa = est.Ativos.Contains(it.Id);
                        bool d = Otim.Desativar(it);
                        int sobra = doItem(it.Id);
                        bool ok = a && ativa && d && sobra == 0 && !est.Ativos.Contains(it.Id) && Otim.TotalRegras == 0;
                        if (ok) okUm++;
                        rel.AppendLine((ok ? "OK    " : "FALHOU") + " " + it.Id.PadRight(18) + " ligou=" + a + " mudanças=" + n + " desfez=" + d + " sobrou=" + sobra + (n == 0 ? "  (nada a mudar neste PC)" : ""));
                    }
                    rel.AppendLine("botões de 1 clique: recomendado=" + Catalogo.Recomendados(itens).Count + " | máximo=" + itens.Count(Catalogo.UmClique) + " | arriscados no recomendado=" + Catalogo.Recomendados(itens).Count(i => Catalogo.Arriscado(i.Id)));
                    rel.AppendLine("uma por uma: " + okUm + " de " + totUm + " OK | sobrou no backup=" + Core.Backup.Count + " | regras=" + Otim.TotalRegras + "\r\n== todas juntas ==");
                    foreach (var it in lig) { Core.Log("> [autoteste] " + it.Titulo); bool ok = Otim.Ativar(it); rel.AppendLine((ok ? "OK    " : "FALHOU") + " ativar   " + it.Id); }
                    rel.AppendLine("ativas=" + est.Ativos.Count + " de " + lig.Count(i => !i.Acao) + " | backup=" + Core.Backup.Count + " | regras=" + Otim.TotalRegras);
                    Invoke(new Action(AtualizarTela));
                }
                // alguns segundos para o monitor ao vivo ter gráfico, e um aviso de exemplo na primeira página
                Thread.Sleep(6000);
                Invoke(new Action(() => Notificar("Ativado: Plano de energia máximo.")));
                Thread.Sleep(1500);
                Invoke(new Action(() =>
                {   // o DrawToBitmap da janela não respeita a ordem dos controles sobrepostos: o aviso é salvo à parte
                    File.WriteAllText(Path.Combine(captura, "aviso.txt"), "visivel=" + aviso.Visible + " bounds=" + aviso.Bounds + " area=" + principal.ClientSize + " indice=" + principal.Controls.GetChildIndex(aviso));
                    using (var b = new Bitmap(aviso.Width, aviso.Height)) { aviso.DrawToBitmap(b, new Rectangle(0, 0, aviso.Width, aviso.Height)); b.Save(Path.Combine(captura, "aviso.png")); }
                }));
                foreach (var pg in Paginas)
                {
                    string id = pg[0];
                    if (id == "busca") continue;
                    Invoke(new Action(() => Ir(id)));
                    Thread.Sleep(700);
                    Invoke(new Action(() =>
                    {
                        using (var bmp = new Bitmap(Width, Height))
                        {
                            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                            bmp.Save(Path.Combine(captura, Array.IndexOf(Paginas, pg).ToString("00") + "_" + new string(id.Where(char.IsLetterOrDigit).ToArray()) + ".png"));
                        }
                    }));
                }
                // a busca, como se tivesse digitado
                Invoke(new Action(() => txtBusca.Text = "skyrim"));
                Thread.Sleep(700);
                Invoke(new Action(() => { using (var bmp = new Bitmap(Width, Height)) { DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save(Path.Combine(captura, "99_busca.png")); } txtBusca.Text = ""; }));
                if (autoteste)
                {
                    foreach (var it in itens.Where(i => est.Ativos.Contains(i.Id)).ToList()) { Otim.Desativar(it); rel.AppendLine("desfeito " + it.Id); }
                    Core.CarregarBackup();
                    rel.AppendLine("depois de desfazer: ativas=" + est.Ativos.Count + " | backup=" + Core.Backup.Count + " | regras=" + Otim.TotalRegras);
                    File.WriteAllText(Path.Combine(captura, "autoteste.txt"), rel.ToString(), Encoding.UTF8);
                    Invoke(new Action(() => File.WriteAllText(Path.Combine(captura, "registro.txt"), txtLog.Text, Encoding.UTF8)));
                }
            }
            catch (Exception e) { Core.Log("captura: " + e); try { File.WriteAllText(Path.Combine(captura, "erro.txt"), e.ToString()); } catch { } }
            UI(Close);
        }
    }
}
