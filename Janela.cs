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
        public const string Versao = "7.0";

        Analise an; Estado est; List<Item> itens = new List<Item>();
        bool continuar, ocupado, pontoFeito;
        readonly string captura; // modo de conferência visual: salva cada página em PNG e fecha (só com --simular)
        readonly bool semCs2, comTeste, trocaPerfil; // com --captura: PC sem o jogo, e um resultado de exemplo na tela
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
        Cartao cBackup; Label lblBackup; Botao btnDesfazerTudo, btnPasta, btnPonto, btnRelatorio, btnValendo, btnCopiar; TextBox txtLog;

        static readonly string[][] Paginas = {
            new[] { "inicio", "Início", "", "Visão geral do PC e otimização com 1 clique." },
            new[] { "cs2", "FPS no CS2", "\uE945", "Escolha um perfil, e o app mede o ganho no seu PC." },
            new[] { "teste", "Teste de desempenho", "", "Mede antes e depois para mostrar o ganho real." },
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
            new[] { "busca", "Busca", "", "Otimizações de todas as categorias que combinam com o que você digitou." },
            new[] { "registro", "Backup e registro", "", "Desfazer tudo, ponto de restauração e o que o app fez." } };

        public Janela(string[] args)
        {
            continuar = args.Contains("--continuar");
            var cap = args.FirstOrDefault(a => a.StartsWith("--captura="));
            if (cap != null && Core.Simular) captura = cap.Substring(10).Trim('"');
            autoteste = captura != null && args.Contains("--autoteste"); semCs2 = captura != null && args.Contains("--semcs2"); comTeste = captura != null && args.Contains("--comteste"); trocaPerfil = captura != null && args.Contains("--trocaperfil");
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
            MontarBusca(Tema.P(78));
            MontarCs2();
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

            MontarJogar(Tema.P(122)); // em cima fica a busca
            int y = 0; Action<string> grupo = t => { var tm = new TituloMenu(t) { Width = lateral.Width - 1 }; lateral.Controls.Add(tm); itensMenu.Add(tm); };
            foreach (var pg in Paginas)
            {
                if (pg[0] == "busca") continue; // a busca não tem item no menu: abre ao digitar
                if (pg[0] == Catalogo.ENE) grupo("OTIMIZAÇÕES"); else if (pg[0] == "inicializacao") grupo("FERRAMENTAS");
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
            btnNovos.Click += (s, e) => { string jt = JogoSozinho(); Rodar("Aplicando nos jogos novos…", () => { if (!TesteAntes(jt, false)) return SEM_ANTES; GarantirPonto(false); Core.Log("> Jogos novos"); string mk = Marca(); Otim.AplicarNovidades(an, itens); if (mk != Marca()) Mudou(); return Otim.Novidades() == null ? "Pronto: os jogos novos já estão com os ajustes." : "Parte não deu para aplicar. O motivo está em Backup e registro; jogo aberto é só fechar e tentar de novo."; }, false, true); };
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
            btnCancelar.Click += (s, e) => { btnCancelar.Enabled = false; if (!Core.Baixando) Testes.Cancelado = true; if (Core.Baixando) { Core.PararDownload = true; Status("Cancelando o download…", -1); return; } Status("Cancelando… (termina a etapa atual)", -1); new Thread(Testes.Cancelar) { IsBackground = true }.Start(); };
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
        volatile bool abrirFim; // o teste demorou minutos e a pessoa pode ter saído de perto: o resultado espera por ela em vez de sumir
        void Notificar(string msg, bool abrir = false)
        {
            if (string.IsNullOrEmpty(msg)) return;
            if (abrir && captura == null && !Core.Simular) { MessageBox.Show(this, msg, "Resultado do teste", MessageBoxButtons.OK, msg.StartsWith("O jogo ficou") || msg.StartsWith("Ficou") ? MessageBoxIcon.Warning : MessageBoxIcon.Information); return; }
            bool erro = msg.StartsWith("Erro") || msg.StartsWith("Não deu") || msg.StartsWith("Parte") || msg.StartsWith("O jogo escolhido não") || msg.StartsWith("O jogo ficou") || msg.StartsWith("Ficou") || msg.Contains("não voltaram");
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

            lblUmClique = Rotulo("TODOS OS JOGOS, COM 1 CLIQUE  ·  MEDE ANTES E, DEPOIS DE REINICIAR, MEDE DE NOVO", Tema.PequenaB, Tema.Suave);
            bRecomendado = new Bloco("Recomendado", "Liga tudo que é seguro e faz sentido para este PC, com o driver de vídeo mais novo e o overclock da placa.", "", true);
            bJogos = new Bloco("Só jogos", "Energia, GPU, rede e periféricos, mais o guardião que mantém tudo aplicado. Não mexe no resto do Windows.", "", false);
            bMaximo = new Bloco("Máximo", "O Recomendado e mais o visual simples do Windows e os navegadores leves, que mudam a aparência. Em PC fraco, os dois são iguais.", "", false);
            bCompleta = new Bloco("Completa com FPS", "O Recomendado, medindo também o FPS do jogo escolhido na página Teste de desempenho.", "", false);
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

            MontarHeroi(p);
            p.Controls.AddRange(new Control[] { cSit, cPc, lblAoVivo, gCpu, gRam, gGpu, lblUmClique, bRecomendado, bJogos, bMaximo, bCompleta, cBios });
            p.Resize += (s, e) => LayoutInicio();
        }

        // menu: itens de 36 px; em tela pequena (ou escala grande) os títulos dos grupos viram um risco e os itens encolhem até 22 px, para tudo caber sem sobrepor
        readonly List<Control> itensMenu = new List<Control>(); readonly HashSet<string> semMenu = new HashSet<string>(); // semMenu: páginas que não servem para este PC
        void LayoutMenu()
        {
            if (itensMenu.Count == 0) return;
            var fora = semMenu.Select(x => (Control)menu[x]).ToList();
            int topo = temCs2 ? Tema.P(174) : Tema.P(122), livre = lateral.ClientSize.Height - topo - (Core.Simular ? Tema.P(66) : Tema.P(10));
            int n = itensMenu.Count(c => c is ItemMenu && !fora.Contains(c)), grupos = itensMenu.Count(c => c is TituloMenu);
            int h = Tema.P(36), hg = Tema.P(30);
            if (n * h + grupos * hg > livre) h = Math.Max(Tema.P(30), (livre - grupos * hg) / Math.Max(1, n));
            if (n * h + grupos * hg > livre) { hg = Tema.P(9); h = Math.Max(Tema.P(22), (livre - grupos * hg) / Math.Max(1, n)); }
            int y = topo;
            foreach (var c in itensMenu)
            {
                if (fora.Contains(c)) continue;
                int hc = c is TituloMenu ? hg : h; c.SetBounds(0, y, lateral.Width - 1, hc); y += hc;
            }
        }

        void LayoutInicio()
        {
            var p = paginas["inicio"];
            int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, gap = Tema.P(16);
            if (w < 100) return;
            int oy = p.AutoScrollPosition.Y, y = p.Padding.Top + oy;
            y += LayoutHeroi(x0, y, w) + Tema.P(22);
            lblUmClique.Location = new Point(x0, y); y += Tema.P(24);
            var bs = new[] { bRecomendado, bJogos, bMaximo, bCompleta };
            // 4 lado a lado; se ficarem estreitos demais (tela pequena ou escala grande), 2 x 2
            int colsB = (w - gap * 3) / 4 >= Tema.P(200) ? 4 : 2;
            int bw = (w - gap * (colsB - 1)) / colsB, bh = Math.Max(Tema.P(96), bs.Max(b => b.AlturaPara(bw)));
            for (int i = 0; i < 4; i++) bs[i].SetBounds(x0 + (i % colsB) * (bw + gap), y + (i / colsB) * (bh + gap), bw, bh);
            y += (4 / colsB) * (bh + gap) - gap + Tema.P(22);

            int wSit = Math.Max(Tema.P(250), w * 30 / 100), wPc = w - wSit - gap;
            // os dois cartões do topo têm a altura do que tiver mais conteúdo (nada é cortado)
            int hTopo = Math.Max(Tema.P(250), Tema.P(40) + Tema.P(16) + Math.Max(nivel.AlturaPara(wSit - Tema.P(32)), fichaPc.AlturaPara(wPc - Tema.P(32))));
            cSit.SetBounds(x0, y, wSit, hTopo);
            nivel.Size = new Size(wSit - Tema.P(32), hTopo - Tema.P(40) - Tema.P(12));
            cPc.SetBounds(x0 + wSit + gap, y, wPc, hTopo);
            fichaPc.Size = new Size(wPc - Tema.P(32), hTopo - Tema.P(40) - Tema.P(12));
            y += hTopo + Tema.P(22);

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
                    if (s.SemGpu) gGpu.SemDados = true; else if (s.Gpu >= 0) { gGpu.Adicionar(s.Gpu); gGpu.Valor = Math.Round(s.Gpu) + "%"; }
                    gGpu.Invalidate();
                });
                Thread.Sleep(1000);
            }
        }

        // ============================================================ páginas de categoria (cartões)
        void MontarCartoes()
        {
            foreach (var c in cartoes) c.Dispose();
            cartoes.Clear(); try { temCs2 = !semCs2 && (Core.Simular || Cs2Bench.Exe() != null); } catch { temCs2 = false; } MostrarCs2(); MontarCartoesCs2();
            foreach (var cat in Catalogo.Ordem)
            {
                var p = paginas[cat];
                foreach (var it in itens.Where(i => i.Categoria == cat))
                {
                    var c = new CartaoOtim(it) { Icone = Paginas.First(pg => pg[0] == cat)[2], Testavel = Testavel(it) }; c.Testar += TestarCartao;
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
                est.JogoExe = exe; if (est.Fase != "aguardando_reboot") txtJogo.Text = exe; // o jogo medido (JogoTeste) só muda junto com um ANTES novo: senão o DEPOIS compararia dois jogos
            }
            if (!desfazer && ESPERA_DRIVER.Contains(it.Id) && DriverSemReiniciar() && !Core.Simular)
            {
                Pendurar(new List<string> { it.Id }, false); Avisar("O driver de vídeo acabou de ser trocado. Reinicie o PC: o app abre sozinho e liga \"" + it.Titulo + "\" com o driver novo."); return;
            }
            c.Trabalhando = true; c.Invalidate();
            string jt = JogoSozinho();
            Rodar((desfazer ? "Desfazendo: " : it.Acao ? "Limpando: " : "Aplicando: ") + it.Titulo, () =>
            {
                semTeste = null; antesOk = false; bool driver = Catalogo.EhDriver(it.Id); // o driver mede só se houver um mais novo para instalar
                if (!desfazer && !it.Acao) { if (!driver && !TesteAntes(jt, false)) return fechando ? null : SEM_ANTES; Status("Aplicando: " + it.Titulo, -1); GarantirPonto(false); }
                Core.Log("> " + (desfazer ? "Desfazer: " : "") + it.Titulo);
                if (desfazer && it.Reboot && !Core.Simular) MarcarReinicio();
                if (desfazer) { bool voltou = Otim.Desativar(it); Desfez(); return voltou ? "Desfeito: " + it.Titulo + (it.Reboot ? ". Vale depois de reiniciar." : ".") : "Parte de \"" + it.Titulo + "\" não voltou. O original continua guardado. " + Porque(); }
                string mk = Marca(); bool foi;
                if (driver) Otim.VaiMudar = () => TesteAntes(jt, false);
                try { foi = Otim.Ativar(it); } finally { Otim.VaiMudar = null; }
                if (!foi && driver && Testes.Cancelado) { est.Falhas.Remove(it.Id); Core.SalvarEstado(est); return SEM_ANTES; }
                if (!foi && Otim.Descartada) return "\"" + it.Titulo + "\" foi testada e não ajuda neste PC: " + Otim.UltimoMotivo + ". Ficou desligada.";
                if (!foi) { if (!it.Acao && mk != Marca()) Mudou(); return "Não deu para aplicar \"" + it.Titulo + "\". " + Porque(); } // parou no meio: o que já entrou conta
                if (Otim.SemMudanca) return it.Titulo + ": já está em dia, nada foi instalado.";
                if (!it.Acao) Mudou();
                if (Catalogo.DriverDeVideo(it.Id)) est.DriverBoot = BootAtual();
                if (it.Reboot && !Core.Simular) MarcarReinicio();
                if (Catalogo.EhDriver(it.Id)) Reanalisar();
                if (it.Id == "amddriver" && est.Pendentes.Contains(it.Id)) { Pendurar(new List<string>(), false); return "Driver da AMD instalado, mas o painel (Adrenalin) não entrou. Reinicie o PC: o app abre sozinho e tenta de novo." + semTeste; }
                if (it.Id == "amddriver" && PrecisaRefazer("radeonperfil")) { Pendurar(new List<string>(), false); return "Ativado: " + it.Titulo + ". Reinicie o PC: o app abre sozinho e confere o perfil da Radeon." + semTeste; }
                return (it.Acao ? "Feito: " : "Ativado: ") + it.Titulo + "." + (it.Reboot && est.Fase != "aguardando_reboot" ? " Vale depois de reiniciar." : "") + (it.Acao ? "" : FimDoCiclo());
            }, false, !desfazer && !it.Acao);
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
                Desfez();
                if (falhas > 0) return "Parte de " + falhas + " otimização(ões) de " + atual + " não voltou. O original continua guardado: veja em Backup e registro.";
                return "Desfeito: " + ativos.Count + " otimização(ões) de " + atual + ".";
            }, false);
        }

        // entra na conta do nível o que os botões de 1 clique ligam, mais o que a pessoa ligou à mão:
        // o arriscado (G-SYNC com teto de FPS, DLSS novo...) e o que piora neste PC não aparecem como "falta"
        bool Conta(Item i) { return Catalogo.UmClique(i) || est.Ativos.Contains(i.Id); }

        // ficou pela metade, ou alguém mudou parte dela fora do app: pedir o 1 clique põe tudo de volta
        bool Incompleta(string id) { return est.Falhas.ContainsKey(id) || Core.Backup.ToList().Any(m => m.DaPessoa && m.Item == id) || Core.SoDeOutraConta(id); }
        // dá para esperar mudança dela? O que o Windows recusa sempre (PARCIAL) não faz medir o PC de novo a cada clique
        bool VaiMexer(string id) { string f; return !est.Ativos.Contains(id) || (est.Falhas.TryGetValue(id, out f) && !f.StartsWith(Otim.PARCIAL + Otim.RECUSOU)) || Core.Backup.ToList().Any(m => m.DaPessoa && m.Item == id) || Core.SoDeOutraConta(id); }
        bool PrecisaRefazer(string id) { return est.Ativos.Contains(id) && Core.Backup.ToList().Any(m => m.Refazer && !m.DaPessoa && (m.Item == id || (m.Tambem != null && m.Tambem.Contains(id)))); }
        bool DriverSemReiniciar() { return est.DriverBoot != null && MesmoBoot(est.DriverBoot); }

        // Sem jogo no teste o app não enxerga FPS, e não tem como saber se o PC piorou no jogo. Quem tem o CS2 recebe a oferta uma vez por ciclo. false = desistiu do 1 clique
        bool UsarCs2(ref string jogo)
        {
            if (Core.Simular || captura != null || !temCs2 || txtJogo.Text.Trim().Length > 0 || !PrecisaAntes(est, DateTime.Now, null)) return true;
            string exe = null; try { exe = Cs2Bench.Exe(); } catch { } if (exe == null) return true;
            var r = MessageBox.Show(this, "Medir também o FPS no CS2?\n\nSim: o app abre o CS2 sozinho num mapa com bots, antes de otimizar (uns 4 minutos) e de novo depois de reiniciar (uns 6). Se algo piorar o FPS neste PC, ele acha o que foi e desliga.\n\nNão: mede só o processador, a memória e o Windows. Aí o app não tem como saber se o jogo ficou melhor ou pior.", "Teste antes e depois", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) { txtJogo.Text = exe; jogo = JogoSozinho(); }
            return true;
        }

        void AtivarVarios(List<Item> lista, string nome, string jogoF10 = null, List<Item> tirar = null)
        {
            if (ocupado || an == null) return;
            if (!Catalogo.Ordem.Contains(nome) && !AceitaPacote()) return;
            var pend = lista.Where(i => i.Motivo == null && (i.Acao || !est.Ativos.Contains(i.Id) || Catalogo.PorJogo(i.Id) || Incompleta(i.Id))).ToList();
            if (tirar != null && tirar.Count == 0) tirar = null;
            if (pend.Count == 0 && tirar == null) { Avisar("Tudo de \"" + nome + "\" já está ativo."); return; }
            string jt = jogoF10 ?? JogoSozinho(); bool mede = pend.Any(x => !x.Acao && (novidades != null || (!Catalogo.EhDriver(x.Id) && VaiMexer(x.Id)))), umClique = !Catalogo.Ordem.Contains(nome); // tudo já ligado e nenhum jogo novo: não há o que medir
            bool pior0 = umClique && mede && !Core.Simular && captura == null && Pior();
            if (pior0)
            {
                string frase; if (Rede.Julgar(est.JogoAntes, est.JogoDepois, out frase) != Veredito.Piorou) frase = "pior";
                var q = MessageBox.Show(this, "No último teste, o jogo ficou " + frase + " depois das otimizações.\n\nSim: o app procura o que causou e desliga só isso (de 10 a 40 minutos). Depois, clique de novo aqui.\n\nNão: aplica assim mesmo. " + (AntesBom(null) ? "O teste ANTES guardado continua sendo a referência, para o app não esquecer que piorou." : "O app mede um ANTES novo, porque o guardado é antigo, é de antes de uma troca no PC ou de um jogo que não está mais aqui.") + "\n\nCancelar: não muda nada.", "Achar primeiro o que piorou?", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                if (q == DialogResult.Cancel) return;
                if (q == DialogResult.Yes) { bool do0 = est.Caca == null; Rodar("Procurando o que piorou…", () => Procurar(do0), false, true); return; }
            }
            if (umClique && mede && jt == null && jogoF10 == null && !AntesBom(null) && !UsarCs2(ref jt)) return;
            Rodar("Aplicando " + pend.Count + " otimização(ões)…", () =>
            {
                if (est.Caca != null) { est.Caca = null; Core.SalvarEstado(est); Core.Log("a procura que tinha parado no meio foi encerrada: o pacote vai ser aplicado e medido de novo"); }
                semTeste = null; antesOk = false; bool mexeu = false, mede2 = pend.Any(x => Catalogo.EhDriver(x.Id));
                string preso = tirar == null ? "" : TirarImagem(tirar); if (fechando) return null;
                if (mede && !TesteAntes(jt, jogoF10 != null)) return fechando ? null : tirar == null ? SEM_ANTES : "Teste cancelado: a imagem do CS2 já voltou ao que era antes do perfil mais leve, e mais nada foi mudado." + preso;
                GarantirPonto(false);
                bool reboot = false, releia = false, driver = DriverSemReiniciar(), radeon = SemPerfilRadeon(); var ruins = new List<string>(); var fora = new List<string>(); var adiados = new List<string>(); int total = pend.Count;
                // de poucas em poucas, a pessoa vê na hora se algo quebrou; no 1 clique são dezenas de uma vez, então o app confere depois de cada grupo
                Meio.Foto foto = null; soltos.Clear(); comecou = null; var novas = new List<Item>(); string quebrou = "", q1;
                if (!Core.Simular && captura == null && umClique && pend.Count(x => !x.Acao && !est.Ativos.Contains(x.Id)) >= 5) { Status("Conferindo como o PC está antes de começar…", -1); foto = Meio.Tirar(4, true); comecou = foto; }
                for (int i = 0; i < pend.Count && !fechando; i++)
                {
                    if (i > 0 && pend[i].Categoria != pend[i - 1].Categoria && (q1 = ConferirGrupo(ref foto, novas, pend[i - 1].Categoria)) != null) quebrou += q1;
                    // driver de vídeo recém-trocado e ainda sem reiniciar: overclock em cima dele seria testado no driver antigo
                    if (driver && ESPERA_DRIVER.Contains(pend[i].Id)) { adiados.Add(pend[i].Id); total--; Core.Log("> " + pend[i].Titulo + ": fica para depois de reiniciar, por causa do driver novo"); continue; }
                    Status("Aplicando (" + (i + 1) + "/" + pend.Count + "): " + pend[i].Titulo, 100 * i / pend.Count);
                    Core.Log("> " + pend[i].Titulo);
                    string mk = Marca(); bool nova = !est.Ativos.Contains(pend[i].Id), foi;
                    if (Catalogo.EhDriver(pend[i].Id)) Otim.VaiMudar = () => TesteAntes(jt, jogoF10 != null);
                    try { foi = Otim.Ativar(pend[i]); } finally { Otim.VaiMudar = null; }
                    if (!foi && Testes.Cancelado && Catalogo.EhDriver(pend[i].Id)) { est.Falhas.Remove(pend[i].Id); Core.SalvarEstado(est); total--; continue; } // a pessoa cancelou o teste: o driver só não foi instalado
                    bool mudou = !pend[i].Acao && ((foi && nova && !Otim.SemMudanca) || mk != Marca());
                    if (mudou && !Otim.SemMudanca) { mexeu = true; Mudou(); }
                    if (nova && est.Ativos.Contains(pend[i].Id)) novas.Add(pend[i]);
                    if (!foi && Otim.Descartada) { fora.Add(pend[i].Titulo); total--; } // testada aqui e não ajudou: não é defeito
                    else if (!foi) ruins.Add(pend[i].Titulo);
                    else if (!Otim.SemMudanca && (mudou || pend[i].Acao))
                    {
                        if (pend[i].Reboot && !reboot) { reboot = true; if (!Core.Simular) MarcarReinicio(); } // na hora: se o app fechar no meio, o aviso de reinício não se perde
                        if (Catalogo.EhDriver(pend[i].Id)) releia = true;
                        if (Catalogo.DriverDeVideo(pend[i].Id)) { driver = true; est.DriverBoot = BootAtual(); Core.SalvarEstado(est); }
                    }
                    UI(AtualizarTela);
                }
                if (!fechando && pend.Count > 0 && (q1 = ConferirGrupo(ref foto, novas, pend[pend.Count - 1].Categoria)) != null) quebrou += q1;
                if (!fechando && (q1 = TentarDeNovo()) != null) quebrou += q1;
                if (releia) Reanalisar();
                string faltou = driver ? Pendurar(adiados, radeon) : null;
                string ciclo = FimDoCiclo(), fim = faltou != null ? (semTeste ?? "") + " Reinicie o PC: o app abre sozinho, termina " + faltou + (est.Fase == "aguardando_reboot" ? " e faz o teste DEPOIS." : ".") : ciclo.Length > 0 && semTeste == null ? ciclo : (reboot ? " Algumas valem depois de reiniciar." : "") + ciclo;
                if (fora.Count > 0) fim = " Testada e desligada, porque não ajuda neste PC: " + string.Join(", ", fora) + "." + fim;
                fim = preso + quebrou + fim; if (tirar != null && !mexeu && ruins.Count == 0) return (preso != "" ? "Parte do perfil anterior não saiu." : "Perfil trocado: a imagem do CS2 voltou.") + fim;
                if (umClique && mexeu && !Core.Simular && !fechando && est.Fase == "aguardando_reboot" && FaltaReiniciar())
                    UI(() =>
                    {
                        if (MessageBox.Show(this, (ruins.Count > 0 ? "Aplicado, menos " + ruins.Count + " (o motivo está no cartão de cada uma)." : "Tudo aplicado!") + "\n\nFalta reiniciar. Quando o PC voltar, o app abre sozinho, espera o Windows terminar de carregar e faz o teste DEPOIS.\n\nSalve o que estiver aberto antes. Reiniciar agora?", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes) Reiniciar(false);
                    });
                if (ruins.Count > 0) return "Parte não aplicou (" + ruins.Count + " de " + total + "): " + string.Join(", ", ruins.Take(3)) + (ruins.Count > 3 ? " e mais " + (ruins.Count - 3) : "") + ". O motivo está no cartão de cada uma." + fim;
                if (nome == Catalogo.LIMP) return "Limpeza feita: " + total + " de " + total + ". Cada cartão mostra quanto liberou.";
                if (mede2 && Testes.Cancelado && !fechando) { if (!mexeu) return SEM_ANTES; fim = " O driver novo não foi instalado: o teste ANTES dele foi cancelado." + fim; }
                if (!mexeu && pend.All(x => !x.Acao) && !Core.Simular) return "Conferido: tudo de \"" + nome + "\" já estava ligado e em dia." + fim;
                return total + " de " + total + " aplicada(s)." + fim;
            }, false, mede);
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
            var lista = ids.Select(x => itens.FirstOrDefault(i => i.Id == x)).Where(i => i != null && i.Motivo == null && !Piora.Tem(i.Id) && (!est.Ativos.Contains(i.Id) || Incompleta(i.Id) || i.Id == "amddriver" || PrecisaRefazer(i.Id))).ToList(); var ruins = new List<string>();
            // o driver já está valendo: overclock e perfil da Radeon entram agora. O painel, que baixa centenas de MB e pede outro reinício, vem por último
            var amd = lista.FirstOrDefault(i => i.Id == "amddriver"); if (amd != null) lista.Remove(amd);
            trocouDriver = false; bool semSite = false;
            foreach (var it in lista)
            {
                if (fechando) { est.Pendentes.Add(it.Id); Core.SalvarEstado(est); continue; } // fica para a próxima vez que abrir
                Status("Terminando o que faltava: " + it.Titulo, -1); Core.Log("> " + it.Titulo + " (ficou para depois do reinício)");
                // perfil já ligado que o instalador do driver pode ter zerado: só repõe o que voltou; o que a pessoa mudou no Radeon Software fica
                if (it.Id == "radeonperfil" && PrecisaRefazer(it.Id) && !est.Falhas.ContainsKey(it.Id)) { try { Core.Log("   " + Radeon.Vigiar() + " ajuste(s) do perfil repostos"); } catch (Exception e) { Core.Log("   aviso: " + e.Message); } }
                else if (!Otim.Ativar(it)) { if (!Otim.Descartada) ruins.Add(it.Titulo); else ruins.Add(it.Titulo + " (testada: não ajuda neste PC)"); }
                UI(AtualizarTela);
            }
            if (lista.Count > 0 || amd != null) SemTeste();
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
                var c = new CartaoOtim(it) { Icone = Paginas.First(pg => pg[0] == it.Categoria)[2], Testavel = Testavel(it) }; c.Testar += TestarCartao;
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
                bool abriu = Debloat.AbrirDesinstalador(l.App); if (abriu && !ocupado) SemTeste();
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
            btnAcaoA.Enabled = false; string jt = JogoSozinho();
            Rodar("Removendo " + (ls.Count == 1 ? ls[0].App.Nome : ls.Count + " itens") + "… (componente do Windows pode levar minutos)", () =>
            {
                int ok = 0;
                semTeste = null; antesOk = false;
                if (!TesteAntes(jt, false)) { UI(() => { foreach (var l in ls) { l.Ocupada = false; l.Atualizar(); } AtualizarDebloat(); }); return SEM_ANTES.Replace("aplicado", "removido"); }
                foreach (var l in ls)
                {
                    if (fechando) break;
                    Status("Removendo: " + l.App.Nome, -1);
                    bool r = Debloat.Remover(l.App);
                    if (r) { ok++; Mudou(); if (est.Fase == "aguardando_reboot" && !est.TesteRemovido) { est.TesteRemovido = true; Core.SalvarEstado(est); } }
                    var li = l;
                    UI(() =>
                    {
                        li.Ocupada = false;
                        if (r) Debloat.Removido(li.App);
                        li.Atualizar(); AtualizarDebloat();
                    });
                }
                return ok == ls.Count ? (ls.Count == 1 ? "Removido: " + ls[0].App.Nome + "." : "Removidos " + ok + " itens.") + FimDoCiclo()
                    : "Não deu para remover " + (ls.Count - ok) + " de " + ls.Count + " item(ns). Veja o motivo em Backup e registro." + (ok > 0 ? FimDoCiclo() : "");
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
                bool ok = Inicializacao.Definir(l.App, ligar); if (ok) SemTeste();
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
            var p = paginas["teste"]; p.AutoScroll = true;
            cComo = new Cartao("Como medir");
            lblComo = Rotulo("1. Qualquer otimização começa pelo teste ANTES, sozinho (de 1 a 3 minutos; não use o PC enquanto mede).\n2. Reinicie quando o app pedir: ele abre sozinho, espera o Windows carregar por completo e faz o teste DEPOIS.\n3. Os botões abaixo medem quando você quiser. Ganho dentro da variação normal aparece como \"≈ (ruído)\".", Tema.Corpo, Tema.Texto, false);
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
            cComo.Controls.AddRange(new Control[] { lblComo, lblJogo, txtJogo, btnEscolher, btnLimparJogo, btnAntes, btnDepois, btnCs2 }); MontarQueda(cComo);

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
                if (grupo)
                {   // título de grupo ou aviso: uma frase só, que ocupa a linha inteira (na primeira coluna ela era cortada)
                    if (e.ColumnIndex != 0) return;
                    using (var b = new SolidBrush(Tema.Painel)) e.Graphics.FillRectangle(b, e.Item.Bounds);
                    TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Tema.PequenaB, e.Item.Bounds, e.Item.ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    return;
                }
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
            int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, oy = p.AutoScrollPosition.Y, y = p.Padding.Top + oy;
            if (w < 100) return;
            int alt = Math.Max(Tema.P(64), TextRenderer.MeasureText(lblComo.Text, lblComo.Font, new Size(w - Tema.P(40), 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Tema.P(2)), mais = alt - Tema.P(64); // janela estreita: o texto quebra em mais linhas e empurra o resto
            cComo.SetBounds(x0, y, w, Tema.P(264) + mais + LayoutQueda(Tema.P(214) + mais, w));
            lblComo.Size = new Size(w - Tema.P(32), alt);
            lblJogo.Location = new Point(Tema.P(16), Tema.P(108) + mais);
            int yj = Tema.P(130) + mais;
            btnLimparJogo.SetBounds(cComo.Width - Tema.P(16) - btnLimparJogo.Width, yj, btnLimparJogo.Width, Tema.P(30));
            btnEscolher.SetBounds(btnLimparJogo.Left - Tema.P(8) - Tema.P(120), yj, Tema.P(120), Tema.P(30));
            txtJogo.SetBounds(Tema.P(16), yj + Tema.P(3), btnEscolher.Left - Tema.P(26), Tema.P(26));
            btnDepois.Location = new Point(cComo.Width - Tema.P(16) - btnDepois.Width, Tema.P(166) + mais);
            btnAntes.Location = new Point(btnDepois.Left - Tema.P(10) - btnAntes.Width, Tema.P(166) + mais);
            btnCs2.Location = new Point(Tema.P(16), Tema.P(166) + mais);
            if (cs2Exe == null && Otim.An != null) { try { cs2Exe = Cs2Bench.Exe() ?? ""; } catch { cs2Exe = ""; } } // procura uma vez só
            btnCs2.Visible = !string.IsNullOrEmpty(cs2Exe) && btnAntes.Left - Tema.P(26) > btnCs2.Width;
            y += cComo.Height + Tema.P(14);
            if (lblAviso.Visible) { lblAviso.SetBounds(x0, y, w, Tema.P(70)); y += lblAviso.Height + Tema.P(14); }
            int sobra = p.ClientSize.Height - p.Padding.Bottom - (y - oy); cRes.SetBounds(x0, y, w, Math.Max(Tema.P(150), sobra));
            p.AutoScrollMinSize = sobra >= Tema.P(150) ? Size.Empty : new Size(0, y - oy + Tema.P(150) + p.Padding.Bottom);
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
        // ---- o ciclo do teste: ANTES (antes de qualquer mudança) -> otimiza -> reinicia -> o app abre sozinho, espera o PC assentar e mede o DEPOIS
        static double Num(Dictionary<string, double> d, string k) { double v; return d != null && d.TryGetValue(k, out v) ? v : double.NaN; }
        bool TemAntes { get { return est.SistemaAntes.Count > 0 || est.JogoAntes.Count > 0; } }
        // as mudanças (ou o teste) ainda esperam o PC reiniciar de verdade?
        bool FaltaReiniciar() { return est.ReinicioPendente || (est.Fase == "aguardando_reboot" && est.TesteBoot != null && MesmoBoot(est.TesteBoot)); }

        // com um ciclo aberto o ANTES já está guardado; fora dele, só vale um ANTES recente, sem nada mudado depois
        static bool MesmoJogo(Estado e, string jogo) { return e.JogoAntes.Count > 0 && string.Equals(e.JogoTeste, jogo, StringComparison.OrdinalIgnoreCase); }
        internal static bool PrecisaAntes(Estado e, DateTime agora, string jogo)
        {
            if (e.Fase == "aguardando_reboot") return false;
            if (e.Fase == "concluido" || (e.SistemaAntes.Count == 0 && e.JogoAntes.Count == 0) || e.SistemaDepois.Count > 0 || e.JogoDepois.Count > 0) return true;
            if (jogo != null && !MesmoJogo(e, jogo)) return true; // o ANTES guardado é sem jogo, ou de outro
            DateTime d; return !DateTime.TryParse(e.Data, out d) || d > agora.AddMinutes(5) || agora - d > TimeSpan.FromHours(2);
        }

        // espera o PC ficar quieto, mede e guarda. null = deu certo; "" = a pessoa cancelou; texto = por que não deu
        string Medicao(bool antes, string jogo, bool f10)
        {
            string fase = antes ? "ANTES" : "DEPOIS"; Queda.Soltar(); Travadas.Driver = null; string pc = PcAgora(); // antes do jogo, que pode trocar a resolução da tela
            if (!Core.TemTool("REI_Bench.exe") && !Core.TemTool("REI_DpcIsr.exe")) { Core.Log("aviso: as ferramentas de teste não estão em " + Core.Bin); return SEM_MEDIDA; } // sem fazer ninguém esperar à toa
            UI(() => { btnCancelar.Enabled = true; btnCancelar.Visible = true; });
            Aviso("TESTE " + fase + ": não use o PC até ele terminar (de 1 a 3 minutos; com muita coisa abrindo, até " + (antes ? "6" : "13") + "). O app espera o PC ficar quieto e mede 3 vezes." + (jogo != null ? " Depois vem o teste do jogo." : ""));
            if ((antes ? an.Notebook : Num(est.SistemaAntes, "bateria") == 0) && Jogos.NaBateria())
            {
                Aviso(antes ? "Ligue o notebook na tomada para o teste ANTES: na bateria o processador e a placa de vídeo rodam mais devagar. Sem carregador, o teste começa em 1 minuto." : "Ligue o notebook na tomada: o teste ANTES foi feito com o carregador, e na bateria o DEPOIS sairia mais lento.");
                for (int t = 0; t < (antes ? 240 : 1200) && Jogos.NaBateria() && !Testes.Cancelado; t++) { if (t % 20 == 0) Status("Esperando o carregador para fazer o teste justo…", -1); Thread.Sleep(250); }
                if (!Testes.Cancelado) Aviso("TESTE " + fase + ": não use o PC até ele terminar (de 1 a 3 minutos).");
            }
            var c = Calma.Esperar(antes ? double.NaN : Num(est.SistemaAntes, "cpu_fundo"), antes ? 180 : 600, !antes, e => Status(fase + " — " + e, -1), () => Testes.Cancelado);
            if (!Testes.Cancelado) Core.Log("Teste " + fase + ": " + (c.Assentou ? "PC quieto" : "o PC não ficou quieto") + " depois de " + c.Segundos + " s (processador em " + c.Cpu.ToString("F0") + "%, disco em " + c.Disco.ToString("F0") + "%)");
            var sis = Testes.Cancelado ? new Dictionary<string, double>() : Testes.Sistema(e => Status(fase + " — " + e, -1), est);
            var jg = jogo != null && !Testes.Cancelado ? Testes.Jogo(jogo, fase, e => Status(e, -1), Aviso, f10) : new Dictionary<string, double>();
            Aviso("");
            if (Testes.Cancelado) return "";
            if (sis.Count == 0 && jg.Count == 0) return SEM_MEDIDA;
            sis["ocupado"] = c.Assentou ? 0 : 1; sis["bateria"] = Jogos.NaBateria() ? 1 : 0; if (!double.IsNaN(c.Cpu)) sis["cpu_fundo"] = c.Cpu;
            if (antes && est.ReinicioPendente && MesmoBoot(est.BootRef)) sis["reinicio"] = 1;
            // o ANTES de quando nada do app estava ligado fica guardado à parte: medir de novo depois de otimizado não apaga o começo verdadeiro
            if (antes && est.Ativos.Count == 0 && (est.SistemaPrimeiro.Count == 0 || (est.JogoPrimeiro.Count == 0 && jg.Count > 0))) { est.SistemaPrimeiro = sis; est.JogoPrimeiro = jg; est.PrimeiroJogo = jogo; est.PrimeiroData = DateTime.Now.ToString("s"); est.PrimeiroPc = pc; }
            if (antes) { est.SistemaAntes = sis; est.JogoAntes = jg; est.SistemaDepois = new Dictionary<string, double>(); est.JogoDepois = new Dictionary<string, double>(); est.Data = DateTime.Now.ToString("s"); est.Fase = "inicio"; est.JogoTeste = jogo; est.AntesPc = pc; est.AntesQuando = est.Data; }
            else { est.SistemaDepois = sis; est.JogoDepois = jg; est.Travou = false; ligar = null; }
            Core.SalvarEstado(est);
            UI(MostrarResultados);
            return null;
        }

        // nenhuma otimização entra sem o teste ANTES. false = a pessoa cancelou (nada é aplicado)
        string semTeste; // por que o ANTES não rodou, para a mensagem final
        bool antesOk;    // há um ANTES que vale para o que está sendo ligado agora
        // o último DEPOIS saiu pior, ou nunca terminou: medir um ANTES novo agora, com o culpado ligado, faria a piora sumir ("ficou igual a antes").
        // Só vale no mesmo PC e por 14 dias: placa, tela ou jogo que mudou no meio pareceria culpa do app
        bool AntesBom(string jogo) { return !Core.Simular && est.JogoTeste != null && File.Exists(est.JogoTeste) && Mantem(est, DateTime.Now, PcAgora(), jogo); }
        internal static bool Mantem(Estado e, DateTime agora, string pc, string jogo)
        {
            if (e.Ativos.Count == 0 || e.JogoAntes.Count == 0 || (e.AntesPc != null && e.AntesPc != pc)) return false;
            bool pior = Rede.Julgar(e.JogoAntes, e.JogoDepois) == Veredito.Piorou; string quando = e.AntesQuando ?? e.Data; DateTime q;
            if (quando == null) return pior; // até a 6.2, mexer num cartão apagava a data: a piora provada vale mais que não saber o dia
            if (!DateTime.TryParse(quando, out q) || (agora - q).TotalDays > 14 || q > agora.AddDays(1)) return false;
            if (pior) return true; // vale também se a pessoa escolheu outro jogo agora: a piora provada vem primeiro
            return e.Fase == "concluido" && e.JogoDepois.Count == 0 && (jogo == null || MesmoJogo(e, jogo));
        }
        bool MesmoPc() { return est.AntesPc == null || an == null || est.AntesPc == PcAgora(); }
        string PcAgora() { try { var t = Screen.PrimaryScreen.Bounds; return (OcSeguro.CodigoDaPlaca(an.GpuPnp) ?? an.GpuNome ?? "") + ";" + (an.Cpu ?? "") + ";" + t.Width + "x" + t.Height; } catch { return ""; } }
        bool TesteAntes(string jogo, bool f10)
        {
            semTeste = null; antesOk = false;
            if (!PrecisaAntes(est, DateTime.Now, jogo))
            {
                if (f10 && jogo != null && !MesmoJogo(est, jogo)) semTeste = " O FPS de " + Path.GetFileName(jogo) + " não entra nesta comparação: o teste ANTES já tinha sido feito " + (est.JogoAntes.Count == 0 ? "sem jogo." : "com " + Path.GetFileName(est.JogoTeste ?? "outro jogo") + ".");
                antesOk = true; return !fechando;
            }
            if (AntesBom(jogo))
            {
                if (jogo != null && !MesmoJogo(est, jogo)) semTeste = " O FPS de " + Path.GetFileNameWithoutExtension(jogo) + " não entra nesta comparação: ela continua com " + Path.GetFileNameWithoutExtension(est.JogoTeste ?? "o outro jogo") + ", que tinha ficado pior.";
                if (est.AntesQuando == null) est.AntesQuando = est.Data ?? DateTime.Now.ToString("s"); // estado antigo sem data: passa a contar os 14 dias daqui
                antesOk = true; Core.Log("o último DEPOIS saiu pior ou não terminou: o ANTES de " + DataCurta(est.AntesQuando ?? est.Data) + " continua sendo a referência, para a piora não sumir da comparação"); return !fechando;
            }
            string volta = atual, r; bool parou;
            // cancelou a pergunta: a comparação que estava guardada volta para o lugar
            var g = new { est.SistemaAntes, est.JogoAntes, est.SistemaDepois, est.JogoDepois, est.Data, est.Fase, est.JogoTeste, est.AntesPc, est.AntesQuando };
            Action devolve = () => { est.SistemaAntes = g.SistemaAntes; est.JogoAntes = g.JogoAntes; est.SistemaDepois = g.SistemaDepois; est.JogoDepois = g.JogoDepois; est.Data = g.Data; est.Fase = g.Fase; est.JogoTeste = g.JogoTeste; est.AntesPc = g.AntesPc; est.AntesQuando = g.AntesQuando; Core.SalvarEstado(est); UI(MostrarResultados); };
            for (; ; )
            {
                r = Medicao(true, jogo, f10);
                parou = true; try { Invoke(new Action(() => { btnCancelar.Visible = false; parou = Testes.Cancelado; })); } catch { } // daqui pra frente aplica otimizações: não dá para parar no meio
                if (r != null || parou || fechando || jogo == null || est.JogoAntes.Count > 0 || Core.Simular || captura != null) break;
                // a pessoa pediu para medir o jogo e ele não rodou: sem esse número, o app não teria como saber que o FPS piorou
                var q = DialogResult.Cancel; string qual = Path.GetFileNameWithoutExtension(jogo);
                try { Invoke(new Action(() => q = MessageBox.Show(this, "O teste ANTES de " + qual + " não rodou, então o FPS não foi medido. O motivo está em Backup e registro (Steam fechada, jogo atualizando ou já aberto são os mais comuns).\n\nSim: tentar de novo.\n\nNão: otimizar sem medir o FPS. O app não vai saber se o jogo ficou melhor ou pior.\n\nCancelar: não muda nada.", "O jogo não foi medido", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning))); } catch { }
                if (q == DialogResult.Cancel) { devolve(); return false; }
                if (q == DialogResult.No) { semTeste = " O FPS não entra nesta comparação: " + qual + " não rodou no teste ANTES."; break; }
            }
            if (r == "" || parou || fechando) { if (!ReferenceEquals(est.JogoAntes, g.JogoAntes) && est.JogoAntes.Count == 0) devolve(); return false; }
            if (r != null) { semTeste = " O teste não rodou: quase sempre é o antivírus que apagou as ferramentas."; Core.Log("aviso: " + SEM_MEDIDA); est.Data = null; Core.SalvarEstado(est); } // a comparação anterior continua na tabela, mas não serve para o que vai ser ligado agora
            else antesOk = true;
            UI(() => { if (atual == "teste" && volta != "teste") Ir(volta); });
            return true;
        }
        const string SEM_ANTES = "Teste cancelado: nada foi aplicado. O teste ANTES é obrigatório para mostrar o ganho de verdade.";

        // primeira mudança de verdade do ciclo: o DEPOIS fica marcado para quando o PC reiniciar (na hora, para não se perder se o app fechar no meio)
        void Mudou()
        {
            if (Core.Simular || (est.Fase == "aguardando_reboot" && est.TesteBoot != null && MesmoBoot(est.TesteBoot))) return;
            if (!TemAntes || (est.Fase != "aguardando_reboot" && !antesOk)) { SemTeste(); return; }
            if (est.Fase != "aguardando_reboot") { est.Travou = false; est.SistemaDepois = new Dictionary<string, double>(); est.JogoDepois = new Dictionary<string, double>(); } // com o ANTES mantido (AntesBom), o DEPOIS velho não fala do que entrou agora
            est.Fase = "aguardando_reboot"; est.TesteBoot = BootAtual(); est.TestesTentados = est.SemReinicio = 0; est.TesteRemovido = false; Core.SalvarEstado(est);
            AbrirDepoisDoReinicio();
        }
        // mudou o PC sem passar pelo teste: um ANTES guardado fora de um ciclo não vale mais
        void SemTeste() { if (!Core.Simular && est.Fase != "aguardando_reboot" && est.Data != null) { est.Data = null; Core.SalvarEstado(est); } }
        // o que o app já mexeu, para saber se uma otimização mudou alguma coisa de verdade
        static string Marca() { try { return string.Join("\n", Core.Backup.ToList().Select(m => m.Item + "|" + m.Tipo + "|" + m.Alvo + "|" + m.Nome + "|" + m.Depois + "|" + m.DaPessoa + m.Refazer + "|" + (m.Tambem == null ? 0 : m.Tambem.Count))); } catch { return Guid.NewGuid().ToString(); } }
        string FimDoCiclo() { return (semTeste ?? "") + (est.Fase == "aguardando_reboot" && FaltaReiniciar() ? " Reinicie o PC: o app abre sozinho e faz o teste DEPOIS." : ""); }

        void EncerrarCiclo()
        {
            est.Fase = "concluido"; est.TesteBoot = null; est.TesteRemovido = false; est.SemReinicio = 0; Core.SalvarEstado(est);
            if (!Core.Simular && (est.Pendentes.Count == 0 || !est.ReinicioPendente)) Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000);
        }

        // desfazer muda o PC: o ANTES guardado fora de um ciclo não vale mais, e um ciclo sem nada ligado não tem o que medir
        void Desfez()
        {
            if (Core.Simular) return;
            if (est.Fase == "aguardando_reboot" && est.Ativos.Count == 0 && !est.TesteRemovido) EncerrarCiclo(); else SemTeste();
        }

        // só o CS2 mede sozinho; os outros jogos pedem F10 e entram quando a pessoa escolhe a Completa
        string JogoSozinho() { string j = JogoDoTeste(); return Cs2Bench.EhCs2(j) ? j : null; }

        void Medir(bool antes)
        {
            if (ocupado || an == null) return;
            if (txtJogo.Text.Trim().Length > 0 && JogoDoTeste() == null) { Avisar("O jogo escolhido não foi encontrado. Escolha de novo ou clique em Limpar."); return; }
            if (!antes && est.Fase == "aguardando_reboot" && FaltaReiniciar()) { Avisar("O teste DEPOIS só vale com o PC recém-reiniciado. Clique em Reiniciar agora: o app abre sozinho e mede."); return; }
            if (antes && est.Fase == "aguardando_reboot" && MessageBox.Show(this, "O teste ANTES destas otimizações já está guardado, e falta só o DEPOIS.\n\nMedir o ANTES de novo joga fora o primeiro, e o ganho do que já foi ligado não aparece mais.\n\nMedir de novo?", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (antes && est.Fase != "aguardando_reboot" && Pior() && MessageBox.Show(this, "O último teste ficou pior que o ANTES guardado.\n\nMedir o ANTES de novo apaga essa comparação, e o app não consegue mais achar o que piorou.\n\nMedir de novo?", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string jogo = JogoDoTeste(), nota = "";
            // o DEPOIS só compara com o mesmo jogo do ANTES
            if (!antes && jogo != null && TemAntes && !MesmoJogo(est, jogo))
            {
                string dele = est.JogoAntes.Count > 0 && est.JogoTeste != null && File.Exists(est.JogoTeste) ? est.JogoTeste : null;
                nota = dele != null ? " O jogo medido foi " + Path.GetFileName(dele) + ", o mesmo do ANTES." : " O FPS do jogo não entrou: o ANTES " + (est.JogoAntes.Count > 0 ? "é de um jogo que não está mais aqui." : "foi feito sem ele.");
                jogo = dele;
            }
            Rodar(antes ? "Medindo ANTES…" : "Medindo DEPOIS…", () =>
            {
                bool ciclo = est.Fase == "aguardando_reboot";
                string r = Medicao(antes, jogo, true);
                if (r == "") return null;
                if (r != null) return r;
                if (!antes && !TemAntes) est.JogoTeste = jogo; if (jogo != null && !est.Ativos.Contains("jogo")) est.JogoExe = jogo; // com o cartão ligado, o jogo dele não muda por causa de um teste
                if (ciclo || !antes) EncerrarCiclo();
                if (antes) { est.Fase = "inicio"; Core.SalvarEstado(est); return "Medição ANTES salva. Agora é só otimizar: depois de reiniciar, o app abre sozinho e mede o DEPOIS."; }
                bool pior; string fim = Veredicto(out pior);
                return fim + (pior ? " Clique em \"Achar o que piorou\" para o app descobrir o que causou." : "") + nota;
            }, false, true);
        }

        // o Recomendado, medindo também o FPS do jogo escolhido na página do teste
        void Completa()
        {
            if (ocupado || an == null) return;
            string jogo = JogoDoTeste();
            if (txtJogo.Text.Trim().Length > 0 && jogo == null) { Avisar("O jogo escolhido não foi encontrado. Escolha de novo ou clique em Limpar, na página do teste."); return; }
            if (jogo == null) { Ir("teste"); Avisar("Escolha aqui o jogo para medir o FPS e clique em Completa de novo. Sem jogo, use o Recomendado: ele também mede antes e depois."); return; }
            est.JogoExe = jogo; Core.SalvarEstado(est);
            var lista = Catalogo.Recomendados(itens); var j = itens.FirstOrDefault(i => i.Id == "jogo"); if (j != null && !lista.Contains(j)) lista.Add(j);
            AtivarVarios(lista, "completa", jogo);
        }

        // depois do reinício, com o PC já assentado
        string TesteFinal()
        {
            est.TestesTentados++; Core.SalvarEstado(est); // se o PC cair no meio do teste, não vira um laço a cada boot
            bool outroPc = !MesmoPc(); // lido antes do jogo, que pode trocar a resolução da tela
            string jogo = est.JogoAntes.Count > 0 ? est.JogoTeste ?? est.JogoExe : null; if (jogo != null && !File.Exists(jogo)) jogo = null;
            // atualização do Windows ou do driver neste reinício pode ter desfeito ajuste: o guardião espera o app fechar, então a conferência é feita aqui, antes de medir
            Status("Conferindo se algum ajuste se desfez no reinício…", -1);
            try
            {
                using (var mb = new Mutex(false, Jogos.MUTEX_BACKUP))
                {
                    bool tem; try { tem = mb.WaitOne(15000); } catch (AbandonedMutexException) { tem = true; }
                    if (tem) try { int n = Reverter.Reaplicar(); if (n > 0) Core.Log("antes do teste DEPOIS: " + n + " ajuste(s) repostos"); } finally { mb.ReleaseMutex(); }
                }
                if (!fechando && !Testes.Cancelado) OcSeguro.Vigiar();
            }
            catch (Exception e) { Core.Log("aviso: conferência antes do teste: " + e.Message); }
            string r; Cs2Bench.ComCalor = true; bool procurou = false; try { r = Medicao(false, jogo, Num(est.JogoAntes, "auto_cs2") != 1); } finally { Cs2Bench.ComCalor = false; }
            if (r == "" && fechando) return null; // fechou no meio: na próxima vez que entrar no Windows, tenta de novo
            // o ANTES tem jogo e o DEPOIS não: o Windows foi medido, mas quem diz se piorou é o jogo. O ciclo continua aberto e o app tenta de novo
            if (r == null && est.JogoAntes.Count > 0 && est.JogoDepois.Count == 0 && est.TestesTentados < 3)
                return (jogo == null ? "O jogo do teste ANTES não está mais neste PC" : Path.GetFileNameWithoutExtension(jogo) + " não rodou agora (Steam fechada, atualizando ou sem responder)") + ", então ainda não dá para dizer se melhorou. O app tenta de novo na próxima vez que abrir, ou clique em Medir DEPOIS.";
            bool pior = false; string fim = r == null ? Veredicto(out pior) : null;
            // no CS2 o app mede sozinho: confirmou que piorou, já procura o culpado. O ciclo só encerra no fim, para o app reabrir se o PC reiniciar no meio
            // placa, processador ou resolução diferente do ANTES: o número pode ter mudado por isso, e o app não procura culpado nem desfaz nada sozinho
            if (outroPc && fim != null && est.JogoDepois.Count > 0) { pior = false; fim += " A placa, o processador ou a resolução da tela mudou desde o teste ANTES, então esta comparação pode não valer."; }
            if (pior && Num(est.JogoAntes, "auto_cs2") == 1 && Num(est.JogoDepois, "auto_cs2") == 1 && !Bateria2()) { fim = Procurar(true); if (fim == null) return null; pior = false; procurou = true; }
            if (r == null && !procurou) fim = Esfriar(Cs2Bench.Calor(est.JogoDepois)) + fim;
            if (!fechando && fim != null && !Core.Simular) { Status("Vendo quem gasta processador com o PC parado (20 s)…", -1); string quem = Parado.Medir(20, () => Testes.Cancelado || fechando, itens); if (quem != null) fim += " " + quem;
                if (Travadas.Driver != null) fim += " " + Travadas.Driver; Status("Testando a rede até o roteador…", -1); string rede = Travadas.MedirRede(() => Testes.Cancelado || fechando); if (rede != null) fim += " " + rede; }
            if (!fechando) fim = fim == null ? null : fim + " " + ConferirValendo(true);
            EncerrarCiclo(); if (r == null && !pior && !procurou && temCs2 && Cs2Bench.EhCs2(est.JogoTeste) && est.JogoDepois.Count > 0) irNoFim = "cs2"; // os números lado a lado; quando piora, quem ajuda é a página do teste
            if (r == "") return "Teste DEPOIS cancelado. As otimizações continuam ligadas, e dá para medir em Medir DEPOIS.";
            if (r != null) return "As otimizações estão ligadas, mas o teste DEPOIS não rodou (quase sempre é o antivírus que apagou as ferramentas). Veja Backup e registro.";
            return fim + (pior ? " Clique em \"Achar o que piorou\" para o app descobrir o que causou." : "");
        }

        static string DataCurta(string s) { DateTime d; return DateTime.TryParse(s, out d) ? d.ToString("dd/MM/yyyy") : ""; }
        bool Bateria2() { double a = Num(est.SistemaAntes, "bateria"), d = Num(est.SistemaDepois, "bateria"); return !double.IsNaN(a) && !double.IsNaN(d) && a != d; } // um teste na tomada e outro na bateria não se comparam
        // o que tira a força da comparação é dito junto do resultado
        List<string> Ressalvas()
        {
            var l = new List<string>(); double a = Num(est.SistemaAntes, "bateria"), d = Num(est.SistemaDepois, "bateria");
            if (Num(est.SistemaAntes, "reinicio") == 1) l.Add("O ANTES foi medido com mudanças ainda esperando o PC reiniciar: parte da diferença pode ser delas");
            if (Num(est.SistemaAntes, "ocupado") == 1) l.Add("No ANTES o PC estava ocupado (processador em " + Num(est.SistemaAntes, "cpu_fundo").ToString("F0") + "%): parte do ganho pode ser só isso");
            if (Num(est.SistemaDepois, "ocupado") == 1) l.Add("No DEPOIS o PC estava ocupado (processador em " + Num(est.SistemaDepois, "cpu_fundo").ToString("F0") + "%): o resultado pode estar pior do que é");
            if (!double.IsNaN(a) && !double.IsNaN(d) && a != d) l.Add("Um teste foi na bateria e o outro na tomada: a comparação não vale");
            return l;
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
            if (a == null || a.Count == 0) return; Cs2Bench.MesmaCena(ref a, ref d);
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

        string ligar; // "Ligar o Windows: 21 s antes, 17 s agora"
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
            if (est.JogoPrimeiro.Count > 0 && est.PrimeiroData != est.Data && est.JogoDepois.Count > 0 && string.Equals(est.PrimeiroJogo, est.JogoTeste, StringComparison.OrdinalIgnoreCase) && Num(est.JogoPrimeiro, "auto_cs2").Equals(Num(est.JogoDepois, "auto_cs2")))
                Linhas("DESDE O PRIMEIRO TESTE (" + DataCurta(est.PrimeiroData) + ")", MetJogo, est.JogoPrimeiro, est.JogoDepois);
            Linhas("SISTEMA", MetSis, est.SistemaAntes, est.SistemaDepois);
            foreach (var r in Ressalvas()) lvRes.Items.Add(new ListViewItem(new[] { "   " + r, "", "", "" }) { ForeColor = Tema.Amarelo });
            // lê o registro do Windows uma vez por ciclo, fora da tela: num HD isso pode levar segundos
            if (est.SistemaDepois.Count > 0 && ligar == null) { ligar = ""; string q = est.Data; if (captura != null) ligar = DiaADia.Frase(q) ?? ""; else System.Threading.ThreadPool.QueueUserWorkItem(z => { string t = DiaADia.Frase(q); if (!string.IsNullOrEmpty(t)) UI(() => { if (est.Data == q) { ligar = t; MostrarResultados(); } }); }); }
            if (est.SistemaDepois.Count > 0 && !string.IsNullOrEmpty(ligar)) lvRes.Items.Add(new ListViewItem(new[] { "   " + ligar, "", "", "" }) { ForeColor = Tema.Suave });
            string calor = Cs2Bench.Calor(est.JogoDepois); if (calor != null) lvRes.Items.Add(new ListViewItem(new[] { "   " + char.ToUpper(calor[0]) + calor.Substring(1), "", "", "" }) { ForeColor = Tema.Amarelo });
            if (lvRes.Items.Count == 0) lvRes.Items.Add(new ListViewItem(new[] { "Nenhuma medição ainda. O teste ANTES roda sozinho na primeira otimização.", "", "", "" }) { ForeColor = Tema.Suave });
            lvRes.EndUpdate(); LayoutTeste();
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
            btnValendo = new Botao("Conferir o que está valendo", EstiloBotao.Secundario) { Size = new Size(Tema.P(240), Tema.P(36)) };
            btnCopiar = new Botao("Copiar resultado", EstiloBotao.Secundario) { Size = new Size(Tema.P(170), Tema.P(36)) };
            btnValendo.Click += (s, e) => { if (Otim.Est == null) return; Rodar("Relendo as opções ligadas…", () => ConferirValendo(), false); };
            btnCopiar.Click += (s, e) => CopiarResultado();
            cBackup.Controls.AddRange(new Control[] { lblBackup, btnDesfazerTudo, btnPonto, btnValendo, btnCopiar, btnPasta, btnRelatorio });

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
            foreach (var b in new[] { btnDesfazerTudo, btnPonto, btnValendo, btnCopiar, btnPasta, btnRelatorio })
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

        void DesfazerTudo(bool perguntar = true)
        {
            if (ocupado || Otim.Est == null || !bRecomendado.Enabled) return; // ainda lendo o backup e o PC
            if (perguntar && MessageBox.Show(this, "Desfazer TODAS as mudanças feitas pelo app e voltar o PC ao estado anterior?", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Rodar("Desfazendo tudo…", () =>
            {
                if (Core.Simular) Core.Log("[simulação] desfazer não executado");
                else { Reverter.OutraConta = null; Reverter.Tudo(); Otim.ZerarRegras(); }
                est = Core.CarregarEstado(); Otim.Est = est;
                if (!Core.Simular) MarcarReinicio();
                if (!Core.Simular && Reverter.UltimasFalhas > 0 && Jogos.NaBateria() && Core.Backup.Any(m => m.Nome == Jogos.MODO_NOME)) return "O modo de energia só volta com o notebook na tomada. Ligue o carregador e clique em Desfazer tudo de novo.";
                if (!Core.Simular && Reverter.UltimasFalhas > 0 && Reverter.OutraConta != null) return "Parte das mudanças é da conta " + Reverter.OutraConta + " deste PC. Entre nela, abra o app e clique em Desfazer tudo por lá. O resto foi desfeito.";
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
                Reverter.AposentarPeloPc(an); if (Reverter.Devolvidos > 0 && est.Pendentes.Count == 0) { if (est.Fase == "aguardando_reboot") { est.TesteBoot = BootAtual(); est.TestesTentados = 0; } MarcarReinicio(); } // com o DEPOIS por fazer, ele também espera esse reinício
                Cs2Bench.DevolverPendente(); Otim.RenovarCs2();
                Otim.RenovarRegras(); ConfigJogos.Renovar();
                try { Afterburner.AtrasarAbertura(); } catch (Exception e) { Core.Log("aviso: tarefa do Afterburner: " + e.Message); }
                foreach (var x in Piora.Soltar(est, Piora.Assinatura(an))) Core.Log("peça ou driver trocado: \"" + x + "\" pode ser testada de novo neste PC");
                if (!Core.Simular && est.PrimeiroData == null && est.Data != null && est.SistemaAntes.Count > 0 && est.SistemaPrimeiro.Count == 0) { est.SistemaPrimeiro = est.SistemaAntes; est.JogoPrimeiro = est.JogoAntes; est.PrimeiroJogo = est.JogoTeste; est.PrimeiroData = est.Data; } // versões até a 6.2: o mais antigo que existe
                itens = Catalogo.Montar(an);
                if (!Core.Simular && captura == null) Prova.DevolverPendente(itens); // PC desligado no meio de "Testar neste PC"
                // o Guardião tirou o overclock desta placa, ou parte de algo que piorou não voltou: desliga o cartão
                if (!Core.Simular && captura == null) foreach (var x in est.Ativos.Where(i => Piora.Tem(i)).ToList()) { var ruim = itens.FirstOrDefault(i => i.Id == x); if (ruim != null) { Core.Log("> Desligar: " + ruim.Titulo + " (não ajuda neste PC)"); Otim.Desativar(ruim); if (x.StartsWith("afterburner")) Afterburner.Concluir(); } }
                // app fechado no meio de uma otimização: o original está no backup, mas ela não chegou a ser marcada como ligada (e ninguém conseguiria desligar só ela)
                if (!Core.Simular)
                {
                    var soltas = Core.Backup.SelectMany(m => new[] { m.Item }.Concat(m.Tambem ?? new List<string>())).Distinct().Where(i => !est.Ativos.Contains(i) && itens.Any(x => x.Id == i && !x.Acao)).ToList();
                    if (soltas.Count > 0) { est.Ativos.AddRange(soltas); foreach (var s in soltas) est.Falhas[s] = "o app fechou no meio dela: use o 1 clique para completar, ou desligue aqui para desfazer"; Core.SalvarEstado(est); itens = Catalogo.Montar(an); Core.Log("Ficaram pela metade na última vez e foram marcadas como ligadas, para dar para desligar: " + string.Join(", ", soltas)); }
                }
                LerNovidades();
                bool faltaTerminar = !Core.Simular && captura == null && est.Pendentes.Count > 0;
                // com o teste DEPOIS por fazer, a tarefa fica até ele terminar: nem desligar no meio nem a Inicialização rápida (que não reinicia de verdade) fazem o teste se perder
                bool esperando = est.Fase == "aguardando_reboot"; if (esperando && !TemAntes) { EncerrarCiclo(); esperando = false; }
                if (esperando && captura == null && est.TestesTentados >= 3 && est.Caca == null) { est.Travou = !Core.Simular && est.Ativos.Count > 0; EncerrarCiclo(); esperando = false; Core.Log("aviso: o teste DEPOIS não terminou em 3 tentativas; dá para medir em Medir DEPOIS"); }
                bool temTarefa = !Core.Simular && Reverter.TarefaExiste("OtimizadorGabriel_Continuar");
                // Inicialização rápida: o PC "liga" sem reiniciar. O app avisa até 3 vezes; depois para de abrir sozinho, e o teste sai na próxima vez que for aberto com o PC reiniciado
                bool cansou = false; if (esperando && continuar && !Core.Simular && captura == null && FaltaReiniciar()) { est.SemReinicio++; Core.SalvarEstado(est); cansou = est.SemReinicio >= 3; }
                if (cansou) { Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000); Core.Log("aviso: o PC ligou 3 vezes sem reiniciar de verdade; o app não abre mais sozinho"); }
                else if (esperando && !Core.Simular && captura == null && !temTarefa) AbrirDepoisDoReinicio();
                if (!Core.Simular && !esperando && !(est.ReinicioPendente && faltaTerminar) && (continuar || temTarefa)) Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000); // some com a tarefa transitória
                UI(() =>
                {
                    MostrarPc(); MontarCartoes(); MostrarResultados(); AtualizarTela(); CarregarApps(); CarregarDebloat();
                    if (!string.IsNullOrEmpty(est.JogoTeste ?? est.JogoExe)) txtJogo.Text = est.JogoTeste ?? est.JogoExe;
                    foreach (var b in new[] { bRecomendado, bJogos, bMaximo, bCompleta }) b.Enabled = true;
                    if (txtBusca.Text.Trim().Length >= 2) Buscar(txtBusca.Text); // digitou antes de a análise terminar
                    if (est.Fase == "aguardando_reboot")
                    {
                        Ir("teste");
                        if (Core.Simular || captura != null) Status("Falta o teste DEPOIS para medir o ganho.", -2);
                        else if (FaltaReiniciar()) Avisar((continuar ? "O PC não reiniciou de verdade: desligar e ligar com a Inicialização rápida só hiberna o Windows. " : "") + "Clique em Reiniciar agora: o app abre sozinho e faz o teste DEPOIS.");
                        else Rodar("Teste DEPOIS…", () =>
                        {
                            string t = ""; trocouDriver = false;
                            if (faltaTerminar) { t = Terminar(); if (fechando) return null; }
                            if (trocouDriver) { est.TesteBoot = BootAtual(); Core.SalvarEstado(est); AbrirDepoisDoReinicio(); return t + " O teste DEPOIS também fica para depois do reinício."; } // medir com o driver pela metade daria número errado
                            if (est.Caca != null) { string f = Procurar(false); if (f == null) return null; EncerrarCiclo(); return t + f; } // fechou no meio da procura: continua dela
                            return TesteFinal();
                        }, false, true);
                    }
                    else if (!Core.Simular && captura == null && est.Caca != null && est.Caca.Parada) { Ir("teste"); Avisar("A procura do que piorou está parada no meio. Para continuar, clique em Achar o que piorou."); }
                    else if (!Core.Simular && captura == null && est.Caca != null) { Ir("teste"); Rodar("Continuando a procura do que piorou…", () => Procurar(false), false, true); }
                    else if (faltaTerminar && !est.ReinicioPendente) Rodar("Terminando o que faltava…", Terminar, true);
                    else if (faltaTerminar) Status("Reinicie o PC para o app terminar: " + string.Join(" e ", est.Pendentes.Select(x => x == "afterburneroc" ? "overclock" : x == "amddriver" ? "painel da AMD" : "perfil da Radeon")) + ".", -2);
                    else Status("Pronto. Use a otimização com 1 clique no Início ou o interruptor de cada uma. A primeira faz o teste ANTES sozinha.", -2);
                    if (est.Travou && !ocupado && captura == null && !Core.Simular && est.Ativos.Count > 0)
                    {
                        bool sim = MessageBox.Show(this, "O teste DEPOIS começou 3 vezes e não terminou nenhuma.\n\nSe o PC travou, reiniciou ou desligou sozinho no meio dele, alguma otimização pode ser a causa.\n\nSim: desfaz tudo o que o app mudou.\n\nNão (você fechou o app ou desligou o PC): tudo continua ligado, e dá para medir em Medir DEPOIS.", "O PC travou durante o teste?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
                        est.Travou = false; Core.SalvarEstado(est); if (sim) DesfazerTudo(false); // a pergunta só some depois de respondida: se o PC travar de novo com ela na tela, volta
                    }
                    if (Reverter.Devolvidos > 0 && !ocupado) Avisar("A versão nova devolveu " + Reverter.Devolvidos + " ajuste(s) antigos que atrapalhavam. Reinicie o PC para valer por inteiro.");
                    RetomarQuedas(); OferecerProcura();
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
            foreach (var c in cartoes.Concat(cartoesBusca).Concat(cartoesCs2))
            {
                string falha; est.Falhas.TryGetValue(c.It.Id, out falha); if (falha == null && Core.SoDeOutraConta(c.It.Id)) falha = "ligada por outra conta deste PC: use o 1 clique para valer também nesta"; if (c.Falha != falha) { c.Falha = falha; altura = true; }
                string pior = Piora.Motivo(c.It.Id); if (c.Pior != pior) { c.Pior = pior; altura = true; }
                c.Ativo = est.Ativos.Contains(c.It.Id); c.Trabalhando = ocupado && c.Trabalhando; c.Enabled = !ocupado;
                string info; c.Info = est.Resumo.TryGetValue(c.It.Id, out info) ? info : c.Ativo && mexidos.Contains(c.It.Id) ? "parte mudada fora do app" : null;
                if (c.It.Id == "jogo" && c.Ativo && !string.IsNullOrEmpty(est.JogoExe)) c.Info = Path.GetFileName(est.JogoExe);
                c.Invalidate();
            }
            if (altura) { if (Catalogo.Ordem.Contains(atual)) LayoutCartoes(atual); else if (atual == "busca") LayoutBusca(); LayoutCs2(); }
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
            int ruins = est.Falhas.Count(x => !x.Value.StartsWith(Otim.PARCIAL + Otim.RECUSOU)); if (ruins > 0) aviso(ruins + " não deu(ram) certo: o motivo está no cartão.", Tema.Vermelho);
            if (!est.ReinicioPendente && est.Ativos.Contains("amddriver") && itens.Any(i => i.Id == "radeonperfil" && i.Motivo == null && !est.Ativos.Contains(i.Id))) aviso("Falta 1 passo do driver novo: ligue \"Radeon: perfil de FPS\" em GPU & Jogos.", Tema.Amarelo);
            if (est.ReinicioPendente) aviso("Reinício pendente para concluir algumas mudanças.", Tema.Amarelo);
            if (est.Fase == "aguardando_reboot") aviso(FaltaReiniciar() ? "Falta o teste DEPOIS: reinicie e ele roda sozinho." : "Falta o teste DEPOIS (página Teste de desempenho).", Tema.Amarelo);
            else if (est.Fase == "concluido" && est.SistemaDepois.Count > 0) aviso("Teste antes × depois concluído: veja em Teste de desempenho.", Tema.Verde);
            aviso("Backup: " + Core.Backup.Count + " valor(es) original(is) guardado(s).", Tema.Suave);
            nivel.Avisos = av; nivel.Invalidate();
            LayoutInicio();
            cSit.Invalidate();
            faixa.Visible = FaltaReiniciar();
            lblFaixa.Text = est.Fase == "aguardando_reboot" ? "Reinicie para valer por inteiro: o app abre sozinho e faz o teste DEPOIS." : "Algumas mudanças só passam a valer depois de reiniciar o PC.";
            if (novidades != null) lblNovos.Text = novidades;
            faixaNovos.Visible = novidades != null;
            foreach (var b in new Control[] { btnAcaoA, btnAcaoB, bRecomendado, bJogos, bMaximo, bCompleta, btnAntes, btnDepois, btnDesfazerTudo, btnPonto, btnValendo, btnReiniciar, btnNovos, btnDepoisNovos })
                b.Enabled = !ocupado && an != null;
            if (atual == "registro") AtualizarBackupInfo();
            AtualizarCs2();
        }

        // ============================================================ execução em segundo plano
        // roda uma tarefa fora da tela (a janela não trava); trabalho devolve a mensagem final
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
        void Rodar(string status, Func<string> trabalho, bool alteraPc) { Rodar(status, trabalho, alteraPc, false); }
        string irNoFim; // página que abre quando a tarefa termina
        void LerNovidades() { try { novidades = an == null || est == null ? null : Otim.Novidades(); } catch { novidades = null; } }
        void Rodar(string status, Func<string> trabalho, bool alteraPc, bool cancelavel)
        {
            if (ocupado) return;
            ocupado = true; Status(status, -1); AtualizarTela();
            Testes.Cancelado = false; abrirFim = false;
            if (cancelavel) { btnCancelar.Enabled = true; btnCancelar.Visible = true; }
            new Thread(() =>
            {
                string fim = null; try { SetThreadExecutionState(0x80000003); } catch { } // o PC não dorme nem apaga a tela no meio; vale só enquanto este trabalho roda
                try { if (alteraPc) GarantirPonto(false); fim = trabalho(); }
                catch (Exception e) { Core.Log("ERRO: " + e); fim = "Erro: " + e.Message; }
                finally
                {
                    LerNovidades();
                    if (fechando) UI(() => { ocupado = false; Close(); });
                    if (Testes.Cancelado) fim = fim ?? "Teste cancelado. Nada do que foi medido nesta rodada foi salvo.";
                    UI(() => { ocupado = false; btnCancelar.Visible = false; if (irNoFim != null) { Ir(irNoFim); irNoFim = null; } AtualizarTela(); if (atual == "apps") AtualizarDebloat(); CarregarApps(); Status(fim ?? "Pronto.", -2); bool abrir = abrirFim; abrirFim = false; Notificar(fim, abrir); });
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
                if (ocupado && !fechando) { e.Cancel = true; fechando = true; Testes.Cancelado = true; btnCancelar.Enabled = false; if (Core.Baixando) Core.PararDownload = true; new Thread(Testes.Cancelar) { IsBackground = true }.Start(); return; }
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
        // por isso a marca de verdade é uma chave volátil do registro, que o Windows apaga ao reiniciar: com a bateria da placa-mãe gasta, o relógio pula anos no meio da sessão
        static string MarcaDoBoot()
        {
            if (Core.Simular) return "";
            try { using (var k = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\OtimizadorGabriel_Boot", Microsoft.Win32.RegistryKeyPermissionCheck.ReadWriteSubTree, Microsoft.Win32.RegistryOptions.Volatile)) { var v = k.GetValue("Id") as string; if (string.IsNullOrEmpty(v)) k.SetValue("Id", v = Guid.NewGuid().ToString("N")); return v; } }
            catch { return ""; }
        }
        static bool MesmoBoot(string r)
        {
            if (r == null) return false;
            string eu = BootAtual(); int p = r.IndexOf('|'), q = eu.IndexOf('|');
            if (p >= 0 && q >= 0) return r.Substring(p) == eu.Substring(q);
            return MesmaHora(p >= 0 ? r.Substring(0, p) : r, q >= 0 ? eu.Substring(0, q) : eu);
        }
        static bool MesmaHora(string r, string agora) { DateTime a, b; return DateTime.TryParse(r, out a) && DateTime.TryParse(agora, out b) && Math.Abs((a - b).TotalMinutes) <= 1; }
        static string BootAtual() { string m = MarcaDoBoot(); return DateTime.Now.AddMilliseconds(-(double)GetTickCount64()).ToString("yyyy-MM-dd HH:mm") + (m == "" ? "" : "|" + m); }

        void MarcarReinicio()
        {
            est.ReinicioPendente = true; est.BootRef = BootAtual(); Core.SalvarEstado(est);
        }

        void Reiniciar(bool perguntar = true)
        {
            if (perguntar && MessageBox.Show(this, "Reiniciar o PC agora? Salve o que estiver aberto.", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (Core.Simular) { Status("[simulação] o PC seria reiniciado agora.", -2); return; }
            if (est != null && (est.Fase == "aguardando_reboot" || est.Pendentes.Count > 0)) AbrirDepoisDoReinicio(); // a tarefa pode ter saído depois de 3 ligadas sem reiniciar de verdade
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
            sb.AppendLine("\r\nRESULTADOS (antes -> depois, ganho):").Append(TabelaTexto());
            sb.AppendLine("  (≈ ... (ruído) = diferença menor que a variação entre repetições do mesmo teste: não conta como ganho)");
            sb.AppendLine("\r\nATIVAS AGORA:"); foreach (var it in itens.Where(i => est.Ativos.Contains(i.Id))) sb.AppendLine("  + " + it.Titulo);
            sb.AppendLine("\r\nDESLIGADAS OU QUE NÃO SE APLICAM:"); foreach (var it in itens.Where(i => !i.Acao && !est.Ativos.Contains(i.Id))) sb.AppendLine("  - " + it.Titulo + (it.Motivo != null ? " (" + it.Motivo + ")" : ""));
            sb.AppendLine("\r\nPara desfazer: abra o app, página Backup e registro, 'Desfazer tudo'. Backup em " + Core.Base);
            string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OtimizadorGabriel_Relatorio.txt");
            try { File.WriteAllText(f, sb.ToString(), Encoding.UTF8); File.Copy(f, Path.Combine(Core.Base, "relatorio.txt"), true); Core.Log("Relatório salvo em " + f); return true; }
            catch (Exception e) { Core.Log("aviso: relatório não salvo (" + e.Message + ")"); return false; }
        }
        string TabelaTexto()
        {
            var sb = new StringBuilder();
            Action<string[][], Dictionary<string, double>, Dictionary<string, double>> L = (mets, a, d) =>
            {
                if (a == null) return;
                foreach (var m in mets) { double va, vd; if (a.TryGetValue(m[1], out va) && d != null && d.TryGetValue(m[1], out vd)) sb.AppendLine(string.Format("  {0,-32} {1,10:F2} -> {2,10:F2}   {3}", m[0], va, vd, (m[2] == "2" ? "" : Ganho(va, vd, m[2] == "1", Ruido(a, d, m[1]))))); }
            };
            L(MetJogo, est.JogoAntes, est.JogoDepois); L(MetSis, est.SistemaAntes, est.SistemaDepois);
            foreach (var r in Ressalvas()) sb.AppendLine("  ATENÇÃO: " + r + ".");
            string lig = est.SistemaDepois.Count > 0 ? DiaADia.Frase(est.Data) : null; if (lig != null) sb.AppendLine("  " + lig);
            return sb.ToString();
        }

        // conferência visual (só --simular --captura=pasta): salva cada página em PNG e fecha
        // o menu e a página, sem a barra de título que o DrawToBitmap da janela desenha por cima
        Bitmap Foto()
        {
            var b = new Bitmap(ClientSize.Width, ClientSize.Height);
            lateral.DrawToBitmap(b, lateral.Bounds); principal.DrawToBitmap(b, principal.Bounds); return b;
        }
        void Capturar()
        {
            try
            {
                Directory.CreateDirectory(captura);
                if (comTeste) Invoke(new Action(() =>
                {   // números inventados, só para conferir o desenho da tela: nunca são gravados
                    est.JogoTeste = @"C:\exemplo\cs2.exe"; est.Data = DateTime.Now.ToString("s"); est.Fase = "concluido"; est.Ativos.AddRange(Catalogo.Recomendados(itens).Select(i => i.Id)); est.Ativos.Add("cs2leve");
                    est.JogoAntes = new Dictionary<string, double> { { "avg_fps", 111 }, { "one_pct_low_fps", 55 }, { "auto_cs2", 1 } };
                    est.JogoDepois = new Dictionary<string, double> { { "avg_fps", 122 }, { "one_pct_low_fps", 56 }, { "one_pct_low_fps__r", 3 }, { "auto_cs2", 1 } };
                    MostrarResultados(); AtualizarTela(); CopiarImagem();
                }));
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
                    rel.AppendLine("botões de 1 clique: recomendado=" + Catalogo.Recomendados(itens).Count + " | máximo=" + itens.Count(i => i.Motivo == null && Catalogo.UmClique(i)) + " | arriscados no recomendado=" + Catalogo.Recomendados(itens).Count(i => Catalogo.Arriscado(i.Id)));
                    rel.AppendLine("uma por uma: " + okUm + " de " + totUm + " OK | sobrou no backup=" + Core.Backup.Count + " | regras=" + Otim.TotalRegras + "\r\n== todas juntas ==");
                    foreach (var it in lig) { Core.Log("> [autoteste] " + it.Titulo); bool ok = Otim.Ativar(it); rel.AppendLine((ok ? "OK    " : "FALHOU") + " ativar   " + it.Id); }
                    rel.AppendLine("ativas=" + est.Ativos.Count + " de " + lig.Count(i => !i.Acao) + " | backup=" + Core.Backup.Count + " | regras=" + Otim.TotalRegras);
                    Invoke(new Action(AtualizarTela));
                }
                if (trocaPerfil) TestarPerfis(rel);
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
                        using (var bmp = Foto())
                        {
                            bmp.Save(Path.Combine(captura, Array.IndexOf(Paginas, pg).ToString("00") + "_" + new string(id.Where(char.IsLetterOrDigit).ToArray()) + ".png"));
                        }
                    }));
                    if (id != "inicio" && id != "cs2") continue;
                    Invoke(new Action(() => { var pn = paginas[id]; if (!pn.VerticalScroll.Visible) return; pn.AutoScrollPosition = new Point(0, 99999); using (var bmp = Foto()) bmp.Save(Path.Combine(captura, id + "_fim.png")); pn.AutoScrollPosition = Point.Empty; }));
                }
                // a busca, como se tivesse digitado
                Invoke(new Action(() => txtBusca.Text = "skyrim"));
                Thread.Sleep(700);
                Invoke(new Action(() => { using (var bmp = Foto()) bmp.Save(Path.Combine(captura, "99_busca.png")); txtBusca.Text = ""; }));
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
