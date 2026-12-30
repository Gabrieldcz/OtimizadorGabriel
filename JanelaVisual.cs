// Liga a tela nova (Visual.cs) ao motor: o que cada botão faz, o que cada página mostra e as perguntas dentro do próprio app.
// Quem usa só vê botões de decisão; as opções uma por uma ficam em Ajustes > Opções avançadas, que é a janela antiga.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using Cor = System.Windows.Media.Color;

namespace REIOtimizador
{
    public partial class Janela
    {
        Tela8 nova; ElementHost hospeda; bool avancado; // avancado = a janela antiga, com cada opção separada
        static readonly Cor LARANJA = Cor.FromRgb(0xFF, 0x7A, 0x1A), VERDE = Cor.FromRgb(0x4A, 0xD0, 0x80), VERMELHO = Cor.FromRgb(0xF0, 0x5C, 0x5C), CINZA = Cor.FromRgb(0xA0, 0xA0, 0xA7);
        static readonly string[] NIVEIS = { "Poucas", "Médias", "Recomendadas", "Todas" }, IMAGENS = { "Equilibrado", "Competitivo", "FPS máximo" };
        int nivelEscolhido = -1, imagemEscolhida = -1; bool soImagem; // soImagem = entrou pelo botão ao lado do Iniciar CS2
        bool noCiclo, pedirReinicio; string voltarPara = "inicio", trabalho = "", achados, achadosDe, linkVersao; volatile string naTela = "inicio"; DateTime comecouEm, mediuEm; volatile string medindo; int medidaMin;
        System.Windows.Forms.Timer relogio;

        void MontarVisual()
        {
            nova = new Tela8(Core.Simular && !Environment.GetCommandLineArgs().Contains("--limpo"), captura != null) { Comando = Comando, Arrastar = topo => { ReleaseCapture(); SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)(topo && WindowState == FormWindowState.Normal ? HTTOP : HTCAPTION), IntPtr.Zero); } };
            hospeda = new ElementHost { Dock = DockStyle.Fill, BackColor = Color.FromArgb(28, 28, 31), Child = nova.Raiz };
            Controls.Add(hospeda); hospeda.BringToFront(); lateral.Visible = principal.Visible = false;
            nova.Botao("btnVersao", "versão " + Versao); nova.Texto("sobreVersao", "Otimizador Gabriel " + Versao); nova.Ver("blocoJogar", false); nova.Pode("btnComecar", false);
            var chave = nova.Achar<System.Windows.Controls.CheckBox>("chaveAnim"); chave.IsChecked = !File.Exists(ArqSemAnim); nova.Animacoes(ligar: chave.IsChecked == true, olha: true);
            chave.Click += (s, e) => { bool on = chave.IsChecked == true; nova.Animacoes(ligar: on); try { if (on) File.Delete(ArqSemAnim); else File.WriteAllText(ArqSemAnim, ""); } catch { } };
            var fundo = nova.Achar<System.Windows.Controls.CheckBox>("chaveFundo"); fundo.IsChecked = SegundoPlano.Ligado;
            fundo.Click += (s, e) => { bool on = fundo.IsChecked == true; fundo.IsEnabled = false; new System.Threading.Thread(() => { string erro = null; try { if (on) SegundoPlano.Ligar(); else SegundoPlano.Desligar("pessoa"); } catch (Exception x) { erro = x.Message; Core.Log("segundo plano: " + x.Message); } UI(() => { fundo.IsEnabled = true; if (erro != null) { fundo.IsChecked = SegundoPlano.Ligado; Notificar("Não deu para mudar o segundo plano: " + erro); } }); }) { IsBackground = true }.Start(); };
            if (captura == null) { bool mini = false; Activated += (s, e) => Olhar(true); Deactivate += (s, e) => Olhar(false); Resize += (s, e) => { bool m = WindowState == FormWindowState.Minimized; if (m != mini) { mini = m; Olhar(GetForegroundWindow() == Handle); } }; }
            Resize += (s, e) => { nova.Maximizada = WindowState == FormWindowState.Maximized; if (captura == null && WindowState == FormWindowState.Minimized) nova.Animacoes(olha: false); };
            relogio = new System.Windows.Forms.Timer { Interval = 1000 }; relogio.Tick += (s, e) => MostrarTempo();
            btnQueda.TextChanged += (s, e) => nova.Botao("btnGravar", btnQueda.Text == QUEDA ? "Gravar minha partida" : btnQueda.Text); btnCancelar.EnabledChanged += (s, e) => MostrarCancelar();
            Cs2Bench.AoAbrir = Cs2Bench.AoFechar = () => { if (noCiclo) UI(Palco); };
            nova.Mudou = p => { naTela = p; if (p == "ajustes") { fundo.IsChecked = SegundoPlano.Ligado; string h = SegundoPlano.Hoje(); nova.Texto("fundoHoje", h ?? ""); nova.Ver("fundoHoje", h != null && SegundoPlano.Ligado); } }; nova.Ir("inicio"); AtualizarVisual();
        }
        // Parado quando a pessoa está em outro programa ou no jogo. Aplicando ajustes não para: a tela continua à vista, e um instalador que rouba a frente por um instante a congelaria
        void Olhar(bool ativo) { if (captura == null && nova != null) nova.Animacoes(olha: WindowState != FormWindowState.Minimized && !avancado && (ativo || (ocupado && medindo == null))); if (captura == null) Enxugar(!ativo); }
        // a pessoa foi para o jogo ou para outro programa: 3 s depois o app devolve a memória que só estava guardada. No meio de uma medição não mexe em nada
        System.Windows.Forms.Timer folga;
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
        void Enxugar(bool sim)
        {
            if (folga == null) { folga = new System.Windows.Forms.Timer { Interval = 3000 }; folga.Tick += (s, e) => { folga.Stop(); if (medindo != null || ocupado) return; bool fora = WindowState == FormWindowState.Minimized; if (fora) nova.SoltarFotos(); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); if (fora) using (var p = System.Diagnostics.Process.GetCurrentProcess()) SetProcessWorkingSetSize(p.Handle, (IntPtr)(-1), (IntPtr)(-1)); }; }
            folga.Stop(); if (sim) folga.Start();
        }
        static string ArqSemAnim { get { return Path.Combine(Core.Base, "sem_animacoes.txt"); } }
        bool temCancelar; void MostrarCancelar() { nova.Achar<System.Windows.UIElement>("btnCancelarNovo").Visibility = temCancelar ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden; nova.Pode("btnCancelarNovo", btnCancelar.Enabled); }
        // o Visible do WinForms responde "não" quando o painel de cima está escondido, então a intenção fica guardada à parte
        void PodeCancelar(bool sim) { temCancelar = sim; if (sim) btnCancelar.Enabled = true; btnCancelar.Visible = sim; if (nova != null) MostrarCancelar(); }

        // ------------------------------------------------------------ botões
        void Comando(string c)
        {
            int i = c.IndexOf(':'); string v = i > 0 ? c.Substring(i + 1) : ""; if (i > 0) c = c.Substring(0, i);
            switch (c)
            {
                case "fechar": Close(); break;
                case "minimizar": WindowState = FormWindowState.Minimized; break;
                case "maximizar": AlternarMaximizar(); break;
                case "fecharaviso": nova.FecharAviso(); break;
                case "versao": case "github": Abrir(c == "versao" && linkVersao != null ? linkVersao : "https://github.com/Gabrieldcz/OtimizadorGabriel" + (c == "versao" ? "/releases" : "")); break;
                case "creditos": Abrir("https://github.com/Gabrieldcz/OtimizadorGabriel/blob/main/fotos/CREDITOS.txt"); break;
                case "cancelar": Cancelar(); break;
                case "nivel":
                    if (v != "") { nivelEscolhido = int.Parse(v); break; }
                    if (Livre()) { soImagem = false; nova.Ir("nivel"); Passo(); } break;
                case "imagem": imagemEscolhida = int.Parse(v); break;
                case "imagemcs2": if (Livre()) { soImagem = true; if (NivelAtual() >= 0) nivelEscolhido = NivelAtual(); nova.Ir("imagem"); Passo(); } break;
                case "continuar": nova.Ir(nova.Pagina == "nivel" && temCs2 ? "imagem" : "confirmar"); AtualizarConfirmar(); Passo(); break;
                case "voltarpasso": nova.Ir(nova.Pagina == "confirmar" ? temCs2 ? "imagem" : "nivel" : nova.Pagina == "imagem" && !soImagem ? "nivel" : "inicio"); Passo(); break;
                case "comecar": Comecar("cs2"); break;
                case "seguirantes": seguir.Set(); break;
                case "pararantes": parouAntes = true; seguir.Set(); break;
                case "outrojogo": Comecar("outro"); break;
                case "semjogo": Comecar("sem"); break;
                case "jogar": JogarCs2(); break;
                case "reiniciar": Reiniciar(); break;
                case "reiniciarja": if (contagem != null) contagem.Stop(); Reiniciar(false); break;
                case "adiar": Adiar(); break;
                case "gravar": Queda1(); break;
                case "achar": AcharOQuePiorou(); break;
                case "finocomecar": AjusteFino(); break;
                case "medir": MedirDeNovo(); break;
                case "copiarimagem": CopiarImagem(); break;
                case "limpar": if (Livre()) AcaoPagina(true, Catalogo.LIMP); break;
                case "apps": if (!Livre()) break; if (linhasDeb.Any(x => x.App.Sugerido && !x.App.Feito)) RemoverSugeridos(); else Avancado("apps"); break;
                case "inicializacao": Avancado("inicializacao"); break;
                case "avancado": if (Livre()) Avancado(Catalogo.GPU); break;
                case "desfazer": DesfazerTudo(); break;
                case "ponto": CriarPonto(); break;
                case "valendo": Valer(); break;
                case "copiarresultado": CopiarResultado(); break;
                case "relatorio": AbrirRelatorio(); break;
                case "pasta": Abrir(Core.Base); break;
                case "novos": AplicarNovos(); break;
                case "novosnao": DispensarNovos(); break;
                case "registro": nova.Ir(c); var t = nova.Achar<System.Windows.Controls.TextBox>("registroTexto"); t.Text = txtLog.Text; t.ScrollToEnd(); AtualizarBackupInfo(); break;
                case "resultados": nova.Ir(c); AtualizarResultados(true); break;
                case "pros": nova.Ir(c); nova.AbrirPros(Pros.Escolha()); NaRede(() => Cena.AtualizarPros(), (mudou, erro) => { if (mudou && nova.Pagina == "pros" && !nova.ProsPendente) nova.AbrirPros(Pros.Escolha()); }); break;
                case "verpro": Comando("pros"); var pj = Pros.Achar(v); if (pj != null) nova.Detalhe(pj); break;
                case "prosaplicar": case "prosvoltar": ConfigPros(c == "prosaplicar"); break;
                case "prosapagar": if (nova.PerfilVazio || MessageBox.Show(this, "Apagar o perfil \"" + nova.NomeDoPerfil + "\"? O que já está no jogo não muda.", "Config dos pros", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) nova.ApagarPerfil(); break;
                case "ranking": nova.Ir(c); VerRanking(nova.AbaRank); break;
                case "rank": if (nova.Pagina == "ranking" && nova.AbaRank != v) nova.MostrarRanking(v, null); break;
                case "noticias": nova.Ir(c); VerNoticias(); break;
                case "not": if (nova.Pagina == "noticias" && nova.AbaNot != v) nova.MostrarNoticias(v, null); break;
                case "clipes": AbrirClipes(); break;
                case "clipesliga": LigarClipes(); break;
                case "clipespasta": case "clipesmudapasta": PastaDosClipes(c == "clipespasta"); break;
                case "clipever": case "clipeonde": case "clipeapaga": UmClipe(c, v); break;
                case "ler": if (Cena.Confiavel(v)) Abrir(new Uri(v).AbsoluteUri); break;
                default: nova.Ir(c); break;
            }
        }
        // ------------------------------------------------------------ páginas de CS2
        // busca na internet fora da tela; nunca durante um teste
        bool naRede; void NaRede(Func<bool> f, Action<bool, bool> fim)
        {
            if (naRede || ocupado || semRede) { fim(false, semRede); return; } naRede = true;
            new System.Threading.Thread(() => { bool r = false, erro = false; try { r = f(); } catch (Exception e) { erro = true; Core.Log("aviso: internet: " + e.Message); } UI(() => { naRede = false; fim(r, erro); }); }) { IsBackground = true }.Start();
        }
        static readonly bool semRede = Environment.GetCommandLineArgs().Contains("--semrede");
        // a tela só é refeita quando chega coisa nova: refazer à toa dava uma piscada
        static string MarcaTimes() { var g = Cena.Tudo; return g.dia + "|" + string.Join(";", g.times.Concat(g.timesAm).Select(x => x.pos + x.nome + x.pts + "," + x.mudou)) + "|" + string.Join(";", Cena.Jogadores().Select(x => x.ano + ":" + x.lista.Count)); }
        static string MarcaNoticias() { return string.Join("|", Cena.Tudo.noticias.Select(x => x.link)); }
        void VerRanking(string aba)
        {
            bool vazio = Cena.Tudo.times.Count == 0; string era = MarcaTimes(); nova.Entrando = true; nova.MostrarRanking(aba, vazio && aba == null ? "Buscando o ranking oficial…" : null); nova.Entrando = false;
            NaRede(() => { Cena.AtualizarTimes(); Cena.AtualizarNoticias(); return true; }, (ok, erro) => { if (nova.Pagina == "ranking" && (erro || vazio || era != MarcaTimes())) nova.MostrarRanking(nova.AbaRank, erro ? Cena.Tudo.times.Count == 0 ? "Sem internet agora. O ranking aparece quando ela voltar." : "Sem internet agora. Este é o último ranking que o app viu." : null); });
        }
        void VerNoticias()
        {
            string era = MarcaNoticias(); nova.Entrando = true; nova.MostrarNoticias(null, Cena.Tudo.noticias.Count == 0 ? "Buscando as notícias…" : null); nova.Entrando = false; int falhou = 0;
            NaRede(() => { falhou = Cena.AtualizarNoticias().Count; return true; }, (ok, erro) => { if (nova.Pagina == "noticias" && (erro || falhou == 3 || era == "" || era != MarcaNoticias())) nova.MostrarNoticias(null, erro || falhou == 3 ? Cena.Tudo.noticias.Count == 0 ? "Sem internet agora. As notícias aparecem quando ela voltar." : "Sem internet agora. Estas são as últimas que o app viu." : null); });
        }
        void ConfigPros(bool aplicar)
        {
            if (!Livre()) return; string m; try { m = aplicar ? Pros.Aplicar(nova.EscolhaPros) : Pros.Voltar(); } catch (Exception e) { Core.Log("aviso: config dos profissionais: " + e.Message); MessageBox.Show(this, "Não deu para gravar: " + e.Message.TrimEnd('.') + ".", "Config dos pros", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            nova.AbrirPros(Pros.Escolha()); if (m.Length > 90) MessageBox.Show(this, m, "Config dos pros", MessageBoxButtons.OK, MessageBoxIcon.Information); else Notificar(m);
        }

        bool Livre() { if (ocupado) Avisar("Ainda não: o app está no meio de uma tarefa. Espere terminar."); else if (!pronto) Avisar("Ainda não: o app está lendo as peças do PC. Leva alguns segundos."); return !ocupado && pronto; }
        static void Abrir(string o) { try { Process.Start("explorer.exe", "\"" + o + "\""); } catch { } } // pelo Explorer: o navegador abre sem administrador

        // a janela antiga: cada opção separada, busca, testes manuais
        void Avancado(string pagina)
        {
            avancado = true; Ir(pagina); lateral.Visible = principal.Visible = true; hospeda.Visible = false; nova.Animacoes(olha: false); AtualizarTela();
        }
        void VoltarDoAvancado()
        {
            avancado = false; hospeda.Visible = true; lateral.Visible = principal.Visible = false; nova.Animacoes(olha: true); if (ocupado) nova.Ir("rodando"); else nova.Ir("inicio"); Passo(); AtualizarVisual();
        }

        // ------------------------------------------------------------ passo a passo
        void Passo()
        {
            string p = nova.Pagina; bool segundo = est != null && est.Fase == "aguardando_reboot" && !FaltaReiniciar(); nova.Etapa(!noCiclo ? -1 : medindo != null ? segundo ? 4 : medindo.StartsWith("Preparando") ? 0 : 1 : segundo ? 4 : antesOk ? 2 : 0); int cs = temCs2 ? 1 : 0, n = p == "nivel" ? 1 : p == "imagem" ? 2 : p == "confirmar" ? 2 + cs : p == "reiniciar" ? 5 + cs : p == "resultados" ? 7 + cs : p == "antes" ? 3 + cs : medindo != null ? (est.Fase == "aguardando_reboot" && !FaltaReiniciar() ? 6 + cs : 3 + cs) : antesOk ? 4 + cs : 3 + cs;
            bool trabalhando = p == "rodando" || p == "antes"; if (trabalhando && !noCiclo) nova.Passos(0, 0, p == "antes" ? "Teste inicial" : trabalho, false); else nova.Passos(n, 7 + cs, "Mais FPS", !trabalhando && p != "reiniciar" && p != "resultados");
        }

        void AtualizarConfirmar()
        {
            int q = Catalogo.DoNivel(itens, nivelEscolhido).Count(i => !IMAGEM_CS2.Contains(i.Id)); bool guardado = est != null && AntesBom(null);
            nova.Texto("confirmaTexto", NIVEIS[nivelEscolhido] + "  ·  " + q + (q == 1 ? " otimização" : " otimizações") + (temCs2 ? "  ·  imagem: " + IMAGENS[imagemEscolhida] : ""));
            nova.Texto("conf_d1", guardado ? "O teste de antes já está guardado e continua valendo." : temCs2 ? "Fecha os programas abertos, abre o CS2 e mede o seu FPS. O mouse e o teclado ficam travados. Uns 9 minutos. No fim, você vê o resultado e clica em Continuar." : "Fecha os programas abertos e mede com o mouse e o teclado travados. De 1 a 3 minutos.");
            nova.Texto("conf_d2", "Tudo que muda fica guardado com o valor original, para você poder voltar atrás.");
            nova.Texto("conf_d4", temCs2 ? "O app abre sozinho, repete o teste no mesmo caminho e reabre os seus programas. Uns 10 minutos." : "O app abre sozinho, repete o teste e reabre os seus programas. De 1 a 4 minutos.");
            nova.QuadroConfirmar(guardado ? 0 : temCs2 ? 9 : 2, temCs2 ? 9 : 2); nova.Ver("btnSemJogo", temCs2);
        }

        string modoTeste = "cs2";
        // modo: cs2 = o app abre o jogo sozinho; outro = a pessoa joga e aperta F10; sem = mede só o Windows
        void Comecar(string modo)
        {
            if (!Livre()) return; string f10 = null; modoTeste = modo; if (!PerguntarChamada()) return;
                if (modo == "outro")
                {
                    string x = EscolherExe("Escolha o .exe do jogo para medir o FPS"); if (x == null) return;
                    if (!Cs2Bench.EhCs2(x)) { if (MessageBox.Show(this, "O app vai pedir para você abrir o jogo, ir até uma cena que dê para repetir e apertar F10. Ele mede duas vezes, 60 segundos cada vez.\n\nDepois de reiniciar, vá até a mesma cena e aperte F10 de novo.", "Medir em " + Path.GetFileNameWithoutExtension(x), MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return; f10 = x; est.JogoExe = x; Core.SalvarEstado(est); }
                    txtJogo.Text = x;
                }
                else if (est.Fase != "aguardando_reboot") // com um ciclo aberto, o jogo do ANTES continua o mesmo
                {
                    string exe = null; if (modo == "cs2" && temCs2) try { exe = Cs2Bench.Exe(); } catch { }
                    txtJogo.Text = exe ?? "";
                }
                AplicarNivel(nivelEscolhido, temCs2 ? imagemEscolhida : 0, f10);
        }

        void MedirDeNovo()
        {
            if (!Livre()) return;
            if (JogoDoTeste() == null) { string j = est.JogoAntes.Count > 0 && est.JogoTeste != null && File.Exists(est.JogoTeste) ? est.JogoTeste : null; if (j == null && temCs2) try { j = Cs2Bench.Exe(); } catch { } txtJogo.Text = j ?? ""; }
            Medir(!(TemAntes && (est.Ativos.Count > 0 || est.Fase == "aguardando_reboot")));
        }

        // ------------------------------------------------------------ tela de trabalho
        void VisualComecou(string status)
        {
            Cena.Parar = true; if (noCiclo) Palco(); Olhar(GetForegroundWindow() == Handle);
            trabalho = Regex.Replace(status, "…$", ""); if (Regex.IsMatch(trabalho, @"^Aplicando \d+ ")) trabalho = noCiclo ? "Preparando o seu PC" : "Aplicando os ajustes"; comecouEm = DateTime.Now; relogio.Start(); if (avancado) return;
            if (nova.Pagina != "rodando") voltarPara = nova.Pagina; nova.Agora(""); nova.Zerar(); feitoDe = null; nova.Ver("rodaAviso", false); mostraAntes = false; nova.Ver("rodaAntes", false); nova.LimparFeitos(); nova.Dicas = Dicas(); nova.Ir("rodando"); nova.ComecarDicas(); nova.Titulo(trabalho); MostrarTempo(); Passo();
        }
        void VisualStatus(string t, int pct)
        {
            if (nova == null) return; string x = t ?? lblStatus.Text; if (!pronto && !ocupado) nova.Texto("heroiTexto", x); if (!ocupado) return;
            var ap = Regex.Match(x, @"^Aplicando \((\d+)/(\d+)\): (.+)$"); feitoDe = null; x = Regex.Replace(x, @"^(ANTES|DEPOIS) — ", "");
            nova.Titulo(x.StartsWith("Cancelando") ? "Cancelando" : medindo ?? (ap.Success ? "Aplicando os ajustes" : x.StartsWith("Conferindo") || x.StartsWith("Vendo se") || x.StartsWith("Achando qual") ? "Conferindo se está tudo certo" : trabalho));
            if (ap.Success) { int i = int.Parse(ap.Groups[1].Value), n = int.Parse(ap.Groups[2].Value); feitoDe = i + " de " + n; pct = -1; parteAp = (i - 0.15) / n; x = ap.Groups[3].Value; }
            var sis = Regex.Match(x, @"^Teste do sistema: (.+?)\.* \((\d)/3\)$"); if (sis.Success) { int k = int.Parse(sis.Groups[2].Value); bool drv = sis.Groups[1].Value.StartsWith("interrup"); if (calado && k > 1 && !drv) silencio = (DateTime.Now - caladoEm).TotalSeconds / (k - 1) * 3; x = "Passada " + k + " de 3: " + (drv ? "drivers" : "processador, memória e placa de vídeo") + ". A tela fica parada de propósito, para não pesar na medição."; }
            if (x.Length > 1 && char.IsLower(x[0])) x = char.ToUpper(x[0]) + x.Substring(1); nova.Agora(x); progresso = pct; MostrarTempo(); if (nova.Pagina == "rodando") Passo();
        }
        string feitoDe; double parteAp; // "23 de 60" e até onde o anel anda enquanto esse ajuste é aplicado
        int progresso = -1;
        // enquanto mede, a barra segue o tempo que o teste costuma levar; fora isso, só anda quando o app sabe quanto falta
        void MostrarTempo()
        {
            if (!ocupado) { relogio.Stop(); return; } if (medindo != null && GetForegroundWindow() != Handle && captura == null) return; if (calado) { double s = (DateTime.Now - caladoEm).TotalSeconds; nova.Contagem(Math.Max(1, (int)Math.Ceiling(silencio - s)), Math.Max(0.004, 1 - s / silencio)); return; } var dur = DateTime.Now - (medindo != null ? mediuEm : comecouEm); string t = (int)dur.TotalMinutes + ":" + dur.Seconds.ToString("00");
            if (medindo != null) nova.Andar(Math.Min(0.97, dur.TotalMinutes / medidaMin), 1, t, t + " de uns " + medidaMin + " min"); else if (feitoDe != null) nova.Andar(parteAp, 0.8, t, feitoDe); else if (progresso >= 0) nova.Andar(progresso / 100.0, 0.6, t, t); else nova.Andar(double.NaN, 0, t, "");
        }
        // chamado pela medição, de fora da tela
        void Medindo(string t, int minutos = 3) { Clipes.Pausar(t != null); SegundoPlano.Pausar(t != null); medindo = t; medidaMin = minutos; mediuEm = DateTime.Now; feitoDe = null; UI(() => { Olhar(GetForegroundWindow() == Handle); if (t != null) nova.Titulo(t); if (nova.Pagina == "rodando") Passo(); }); }

        // o resultado do teste inicial ocupa a tela, e nada muda no PC até a pessoa clicar em Continuar. false = parou por aqui
        readonly System.Threading.ManualResetEvent seguir = new System.Threading.ManualResetEvent(false); volatile bool parouAntes, esperando;
        bool EsperarContinuar()
        {
            seguir.Reset(); parouAntes = false; esperando = true; Core.Log("teste inicial na tela, esperando o Continuar"); try { SetThreadExecutionState(0x80000000); } catch { } // a pessoa pode ter saído: o PC volta a poder apagar a tela
            UI(() => { if (noCiclo) Palco(); NaFrente(); Status("Teste inicial concluído. Clique em Continuar.", -1); ResultadoAntes(); Passo(); });
            while (!fechando && !seguir.WaitOne(200)) { } esperando = false; try { SetThreadExecutionState(0x80000003); } catch { }
            if (parouAntes || fechando) return false; Core.Log("a pessoa clicou em Continuar");
            UI(() => { comecouEm = DateTime.Now; nova.Zerar(); nova.Ir("rodando"); nova.ComecarDicas(); MostrarInicial(); MostrarTempo(); Passo(); }); return true;
        }
        void ResultadoAntes()
        {
            var d = Dados(); if (d == null) return; bool cs = d.Jogo == "CS2"; d.FpsD = double.NaN;
            nova.MostrarAntes(d, "Este é o seu FPS hoje", (cs ? "Medido agora no CS2, com os seus programas fechados. " : "Medido agora em " + d.Jogo + ". ") + "É com este número que o resultado vai ser comparado.",
                noCiclo ? "Quando você continuar, o app aplica os ajustes, reinicia o PC e repete o mesmo teste. " + (cs ? "Uns 12 minutos." : "Uns 5 minutos.") : "Quando você continuar, o app faz as mudanças. Depois de reiniciar, ele repete o mesmo teste.");
        }

        // o número do teste inicial fica na tela enquanto o app aplica
        bool mostraAntes;
        void MostrarInicial()
        {
            double f = Num(est.JogoAntes, "avg_fps"), l = Num(est.JogoAntes, "one_pct_low_fps"); if (double.IsNaN(f) || avancado) return; mostraAntes = true; nova.Ver("rodaAviso", false);
            nova.Titulo("Teste inicial concluído"); nova.Agora("Agora o app aplica os ajustes, reinicia o PC, repete o mesmo teste e mostra a diferença.");
            nova.Texto("rodaAntesNome", "Seu FPS " + (Cs2Bench.EhCs2(est.JogoTeste) ? "no CS2" : "em " + Path.GetFileNameWithoutExtension(est.JogoTeste ?? "jogo")) + " antes dos ajustes"); nova.Ver("rodaAntes", true); nova.Contar("rodaAntesFps", f); nova.Contar("rodaAntesLow", l);
        }

        // para onde ir quando o trabalho termina, e como contar o que aconteceu
        void VisualTerminou(string fim)
        {
            Cena.Parar = false; Olhar(GetForegroundWindow() == Handle);
            string onde = abrirFim; abrirFim = null; bool passos = noCiclo; noCiclo = false; relogio.Stop(); progresso = -1; if (avancado) { pedirReinicio = false; Notificar(fim, onde != null); return; }
            if (onde == "resultados") { achados = fim; achadosDe = est.Data; try { if (!Core.Simular) File.WriteAllText(ArqAchados, (est.Data ?? "") + "\n" + fim); } catch { } nova.Ir("resultados"); if (passos) { nova.Largo(true); Passo(); } AtualizarResultados(true); return; }
            if (pedirReinicio) { pedirReinicio = false; nova.Texto("reiniciaTitulo", fim != null && fim.StartsWith("Parte") ? "Quase tudo aplicado. Falta reiniciar" : "Tudo aplicado. Falta reiniciar"); nova.Texto("reiniciaTexto", (fim != null && fim.StartsWith("Parte") ? fim + "\n\n" : "") + "Quando o PC voltar, o app abre sozinho, espera o Windows terminar de carregar, mede de novo e reabre os seus programas. Antes de reiniciar, salve o que estiver aberto."); nova.Texto("reiniciaAntes", mostraAntes ? "Antes: " + Num(est.JogoAntes, "avg_fps").ToString("F0") + " FPS, 1% low de " + Num(est.JogoAntes, "one_pct_low_fps").ToString("F0") : ""); nova.Ver("reiniciaAntes", mostraAntes); nova.Ir("reiniciar"); Passo(); ContarReinicio(); return; }
            nova.Ir(voltarPara == "nivel" || voltarPara == "imagem" || voltarPara == "confirmar" || voltarPara == "antes" || voltarPara == "reiniciar" || voltarPara == "rodando" ? "inicio" : voltarPara); if (nova.Pagina == "resultados") AtualizarResultados(true);
            if (fim != null && (onde == "texto" || fim.Length > 230)) MessageBox.Show(this, fim, onde == "texto" ? "Resultado do teste" : "Pronto", MessageBoxButtons.OK, MessageBoxIcon.Information); else Notificar(fim);
        }
        static string ArqAchados { get { return Path.Combine(Core.Base, "ultimo_resultado.txt"); } }

        // ------------------------------------------------------------ o que cada página mostra
        // o nível mais parecido com o que está ligado (falta pouco e sobra pouco); -1 = nenhum
        int NivelAtual()
        {
            if (est == null || itens.Count == 0) return -1;
            var todos = Catalogo.DoNivel(itens, 3).Where(i => !IMAGEM_CS2.Contains(i.Id)).ToList(); int melhor = -1, erro = int.MaxValue;
            for (int n = 3; n >= 0; n--)
            {
                var l = Catalogo.DoNivel(itens, n).Where(i => !IMAGEM_CS2.Contains(i.Id)).ToList(); int tem = l.Count(i => est.Ativos.Contains(i.Id)), dif = l.Count - tem + todos.Count(i => est.Ativos.Contains(i.Id) && !l.Contains(i));
                if (l.Count > 0 && dif < erro) { melhor = tem >= l.Count * 0.6 ? n : -1; erro = dif; }
            }
            return melhor;
        }
        int ImagemAtual() { return est == null || NivelAtual() < 0 ? -1 : est.Ativos.Contains("cs2res") ? 2 : est.Ativos.Contains("cs2leve") ? 1 : 0; }

        void AtualizarVisual()
        {
            if (nova == null) return; bool livre = pronto && !ocupado;
            foreach (var b in new[] { "btnHeroi", "btnHeroi2", "btnNivelOk", "btnComecar", "btnOutroJogo", "btnSemJogo", "btnMedirNovo", "btnVazio", "btnVazio2", "btnAcharNovo", "btnAcharQueda", "btnFinoNovo", "limpa1", "limpa2", "limpa3", "btnDesfazerNovo", "btnPontoNovo", "btnValendoNovo", "btnNovosSim", "btnNovosNao", "btnReiniciarFaixa", "btnReiniciarJa" }) nova.Pode(b, livre);
            nova.Pode("btnJogar", !ocupado); nova.Pode("btnGravar", pronto && (!ocupado || gravador != null)); nova.Ver("blocoJogar", temCs2); nova.Ver("blocoCs", temCs2);
            if (!pronto) return;
            // Início
            bool falta = FaltaReiniciar(), esperando = est.Fase == "aguardando_reboot"; var d = Dados(); int total = itens.Count(i => !i.Acao && i.Motivo == null && Conta(i)), ativas = itens.Count(i => !i.Acao && i.Motivo == null && Conta(i) && est.Ativos.Contains(i.Id)), nv = NivelAtual();
            bool ganhou = d != null && d.TemDepois && d.GanhoFps.StartsWith("+"); string jogo = temCs2 ? "no seu CS2" : "nos seus jogos";
            nova.Texto("heroiSelo", temCs2 ? "Feito para CS2, serve para todos os jogos" : "Serve para todos os jogos");
            nova.Texto("heroiTitulo", esperando && falta ? "Falta só reiniciar" : ganhou ? "Seu " + d.Jogo + " ganhou " + d.GanhoFps.TrimStart('+').Replace('.', ',') + " de FPS" : "Mais FPS " + jogo);
            nova.Texto("heroiTexto", esperando && falta ? "Quando o PC voltar, o app abre sozinho, mede de novo e mostra o ganho." : esperando ? "Falta medir de novo para mostrar o ganho." : ganhou ? "Medido neste PC em " + d.Data + ", na mesma cena, antes e depois dos ajustes." : "Escolha a intensidade e clique em começar. O app mede " + (temCs2 ? "o seu FPS" : "o PC") + ", aplica, reinicia e mede de novo, tudo sozinho.");
            var h = nova.Achar<System.Windows.Controls.Button>("btnHeroi"); h.CommandParameter = esperando ? falta ? "reiniciar" : "medir" : "nivel"; h.Content = esperando ? falta ? "Reiniciar agora" : "Medir de novo" : nv >= 0 ? "Mudar a intensidade" : "Aumentar meu FPS"; nova.Ver("btnHeroi2", d != null || est.SistemaDepois.Count > 0);
            nova.Ver("quadroFps", d != null && d.TemDepois); nova.Ver("quadroNivel", d == null || !d.TemDepois);
            if (d != null && d.TemDepois) { nova.Texto("fpsTitulo", "Seu FPS " + d.No); nova.Texto("fpsSem", N0(d.FpsA)); nova.Texto("fpsCom", N0(d.FpsD)); nova.Texto("fpsFrase", d.GanhoFps.StartsWith("≈") ? "Igual, dentro da variação normal do teste." : d.GanhoFps.Replace('.', ',') + " no FPS médio" + (d.GanhoLow == "" ? "" : ", " + (d.GanhoLow.StartsWith("≈") ? "1% low igual" : d.GanhoLow.Replace('.', ',') + " no 1% low")) + "."); }
            else { nova.Texto("arcoNumero", ativas.ToString()); nova.Texto("arcoTotal", "de " + total + " ajustes"); nova.Texto("arcoFrase", ativas == 0 ? "Nada ligado ainda. O PC está como o Windows deixou." : nv >= 0 ? "Intensidade: " + NIVEIS[nv] + "." : "Parte dos ajustes está ligada."); nova.Arco(total == 0 ? 0 : (double)ativas / total, nova.Pagina == "inicio"); }
            nova.Ver("faixaReinicio", falta && !esperando); nova.Texto("textoReinicio", "Algumas mudanças só passam a valer depois de reiniciar o PC."); nova.Ver("faixaNovos", novidades != null); nova.Texto("textoNovos", novidades);
            // níveis e imagem
            int pad = an.Fraco ? 2 : 1, im = ImagemAtual(), antes = -1; if (nivelEscolhido < 0) nivelEscolhido = nv >= 0 ? nv : 2; if (imagemEscolhida < 0) imagemEscolhida = im >= 0 ? im : pad;
            for (int i = 0; i < 4; i++)
            {
                var c = nova.Achar<System.Windows.Controls.RadioButton>("nivel" + i); int q = Catalogo.DoNivel(itens, i).Count(x => !IMAGEM_CS2.Contains(x.Id)); Dados_(c, q == antes ? "Neste PC, igual a " + NIVEIS[i - 1] : q + " otimizações neste PC", i == nv ? "Em uso" : nv < 0 && i == 2 ? "Sugerido" : null); antes = q; c.IsChecked = i == nivelEscolhido;
            }
            for (int i = 0; i < 3; i++) { var c = nova.Achar<System.Windows.Controls.RadioButton>("imagem" + i); Dados_(c, null, i == im ? "Em uso" : im < 0 && i == pad ? "Sugerido" : null); c.IsChecked = i == imagemEscolhida; }
            // outras páginas
            nova.Ver("btnAcharQueda", Pior()); nova.Pode("btnFinoNovo", livre && temCs2); nova.Texto("finoNota", temCs2 ? "Não use o PC enquanto ele testa. Você escolhe entre o teste rápido e o completo." : "O ajuste fino usa o CS2, que não está neste PC.");
            var ls = linhasDeb.Count(x => x.App.Sugerido && !x.App.Feito); REIOtimizador.Dados.SetDetalhe(nova.Achar<System.Windows.DependencyObject>("limpa2"), linhasDeb.Count == 0 ? "Ver a lista" : ls == 0 ? "Nada sobrando. Ver a lista" : "Remover " + ls + (ls == 1 ? " app" : " apps"));
            nova.Texto("originalTexto", (Core.Backup.Count == 0 ? "O app ainda não mudou nada neste PC." : (est.Ativos.Count == 1 ? "1 ajuste ligado" : est.Ativos.Count + " ajustes ligados") + " e " + (Core.Backup.Count == 1 ? "1 valor original guardado" : Core.Backup.Count + " valores originais guardados") + ". Um clique deixa tudo como estava antes do app.") + " Antes da primeira mudança, ele também cria um ponto de restauração do Windows."); if (Core.Backup.Count == 0 && est.Ativos.Count == 0) nova.Pode("btnDesfazerNovo", false); nova.Guardados(Core.Backup.GroupBy(m => { var it = itens.FirstOrDefault(x => x.Id == m.Item); return it == null ? Catalogo.SIS : it.Categoria; }).ToDictionary(x => x.Key, x => x.Count()));
            var dic = an.Recomendacoes.Where(r => !r.StartsWith("PC detectado")).ToList(); nova.Ver("quadroDicas", dic.Count > 0); nova.Texto("dicas", string.Join("\n", dic.Select(x => "•  " + x)));
            if (nova.Pagina == "resultados") AtualizarResultados(false);
        }
        static void Dados_(System.Windows.DependencyObject c, string detalhe, string selo) { REIOtimizador.Dados.SetDetalhe(c, detalhe); REIOtimizador.Dados.SetSelo(c, selo); }
        static string N0(double v) { return double.IsNaN(v) ? "–" : Math.Round(v, MidpointRounding.AwayFromZero).ToString("F0"); }

        void AtualizarResultados(bool contar)
        {
            if (est == null) return; var d = Dados(); bool sis = est.SistemaDepois.Count > 0, tem = d != null || sis;
            nova.Ver("comResultado", tem); nova.Ver("semResultado", !tem);
            if (!tem)
            {
                nova.SemMedida(est.SistemaAntes.Count > 0);
                nova.Texto("vazioTitulo", est.SistemaAntes.Count > 0 ? "Falta o teste de depois" : "Ainda não há nada medido"); nova.Texto("vazioTexto", est.SistemaAntes.Count > 0 ? "O antes já está guardado. O resultado aparece aqui depois de aplicar os ajustes e reiniciar." : "O antes e o depois do seu PC aparecem aqui. O app só mostra números medidos na sua máquina."); return;
            }
            bool dep = d != null && d.TemDepois; nova.Ver("resCartao", d != null && !dep); nova.Ver("resSimples", !dep); nova.Ver("resDuplo", dep); nova.Texto("resTitulo", dep ? TituloFim(d) : d != null ? "Falta medir de novo" : "Seus resultados");
            nova.Texto("resData", d == null ? "Este teste mediu só o Windows. Para ver o FPS, meça num jogo." : (dep ? "Medido neste PC em " : "Antes dos ajustes, medido em ") + d.Data + (dep ? ", na mesma cena." : "."));
            if (d != null)
            {
                nova.Texto("resNome", "Seu FPS " + d.No + " antes dos ajustes"); if (dep) nova.Comparar(d, contar); else { nova.Texto("resFpsA", N0(d.FpsA)); nova.Texto("resLowA", N0(d.LowA)); }
                nova.Texto("resNota", d.Nota == null ? "" : d.Nota + "."); nova.Ver("resNota", d.Nota != null);
            }
            nova.Ver("btnCopiarImagem", dep); nova.Ver("btnAcharNovo", Pior());
            if (achadosDe != est.Data) { achados = null; achadosDe = est.Data; try { var l = File.ReadAllLines(ArqAchados); if (l.Length > 1 && l[0] == (est.Data ?? "") && !Core.Simular) achados = string.Join("\n", l.Skip(1)); } catch { } } // de outro teste: não fala deste
            nova.Ver("resAchados", !string.IsNullOrEmpty(achados)); nova.Texto("resTexto", achados);
            nova.Linhas(lvRes.Items.Cast<ListViewItem>().Select(i => { var s = Enumerable.Range(0, 4).Select(k => k < i.SubItems.Count ? i.SubItems[k].Text : "").ToArray(); var c = s[3] == "" ? i.ForeColor : i.SubItems[3].ForeColor; return new KeyValuePair<string[], Cor?>(s, Cor.FromRgb(c.R, c.G, c.B)); }).ToList());
        }
        static string TituloFim(DadosFps d) { string g = Tela8.Porcento(d.GanhoFps); return g.StartsWith("+") && g != "+0%" ? "Seu FPS subiu " + g.Substring(1) : g.StartsWith("-") && g != "-0%" ? "Seu FPS caiu " + g.Substring(1) : "Seu FPS ficou igual"; }

        // conferência visual: uma foto de cada página, das perguntas e do aviso
        void CapturarNova()
        {
            Action<string> foto = n => { System.Threading.Thread.Sleep(1300); Invoke(new Action(() => nova.Salvar(Path.Combine(captura, n + ".png")))); };
            System.Threading.Thread.Sleep(2500); bool soCs = Environment.GetCommandLineArgs().Contains("--socs2"); if (soCs) goto cs; foto("01_inicio"); Invoke(new Action(() => nova.Achar<System.Windows.Controls.ScrollViewer>("rolagem").ScrollToEnd())); foto("01_inicio_fim");
            string[] botoes = { "nivel", "continuar", "continuar", "resultados", "quedas", "fino", "limpeza", "original", "registro", "ajustes" };
            for (int i = 0; i < botoes.Length; i++) { string c = botoes[i]; if (i == 2 && !temCs2) continue; Invoke(new Action(() => Comando(c))); if (c == "resultados") System.Threading.Thread.Sleep(2500); string pagina = ""; Invoke(new Action(() => pagina = nova.Pagina)); foto((i + 2).ToString("00") + "_" + pagina);
                if (c == "resultados") { foreach (var q in new[] { 0.0, 0.2, 0.82, 1.0 }) { Invoke(new Action(() => nova.Puxar(q))); foto("05_resultados_" + (q * 100).ToString("000")); } Invoke(new Action(() => { nova.Puxar(0.5); nova.Achar<System.Windows.Controls.ScrollViewer>("rolagem").ScrollToEnd(); })); foto("05_resultados_fim"); } }
            cs: if (temCs2)
            {
                Invoke(new Action(() => Comando("pros"))); System.Threading.Thread.Sleep(3000); foto("13_pros"); Invoke(new Action(() => nova.AbrirLista(true))); foto("13_pros_lista"); Invoke(new Action(() => { nova.AbrirLista(false); nova.FotoDoArrasto("kscerato", "mira"); nova.FotoSolta(); nova.FotoDoArrasto("fallen", "arma"); })); foto("13_pros_arrasto"); Invoke(new Action(() => { nova.FotoSolta(); nova.FotoDoArrasto("donk", "radar"); nova.FotoSolta(); nova.FotoDoArrasto("fallen", "mouse"); nova.FotoSolta(); })); foto("13_pros_escolhido");
                Invoke(new Action(() => Comando("ranking"))); System.Threading.Thread.Sleep(4000); foto("14_ranking"); Invoke(new Action(() => nova.MostrarRanking("americas", null))); foto("14_ranking_americas"); foreach (var t in Cena.Jogadores()) { int an_ = t.ano; Invoke(new Action(() => nova.MostrarRanking(an_.ToString(), null))); foto("14_jogadores_" + an_); }
                Invoke(new Action(() => Comando("noticias"))); System.Threading.Thread.Sleep(2500); foto("15_noticias"); Invoke(new Action(() => nova.Achar<System.Windows.Controls.ScrollViewer>("rolagem").ScrollToVerticalOffset(520))); foto("15_noticias_meio");
            }
            if (soCs) return;
            Invoke(new Action(() => { nova.Ir("inicio"); Notificar("Ativado: Plano de energia máximo."); })); foto("20_aviso"); Invoke(new Action(() => { nova.FecharAviso(); noCiclo = ocupado = antesOk = true; VisualComecou("Aplicando 60 otimizações…"); PodeCancelar(true); VisualStatus("Aplicando (23/60): Perfil de FPS da placa de vídeo", 38); nova.Feito("Brave, Discord e Spotify fechados"); nova.Feito("PC quieto, pronto para medir"); nova.Feito("FPS medido"); })); foto("21_rodando"); Invoke(new Action(() => nova.ProximaDica())); System.Threading.Thread.Sleep(1500); foto("21b_dica");
            Invoke(new Action(() => { Medindo("Medindo como está agora", 9); mediuEm = DateTime.Now.AddSeconds(-207); nova.Ver("rodaAviso", true); avisoTrava = true; Aviso1(); VisualStatus("Medindo o seu FPS: voo 1 de 2…", -1); })); foto("22_medindo"); new System.Threading.Thread(() => Quieto(true)).Start(); System.Threading.Thread.Sleep(300); Invoke(new Action(() => { caladoEm = DateTime.Now.AddSeconds(-11); VisualStatus("ANTES — Teste do sistema: latência de CPU/memória, timer e GPU (1/3)", -1); })); foto("22a_silencio"); Quieto(false);
            Invoke(new Action(() => { Medindo(null); Destravar(); if (est.JogoAntes.Count > 0) { ResultadoAntes(); Passo(); } })); System.Threading.Thread.Sleep(2500); foto("22b_antes"); Invoke(new Action(() => { nova.Ir("rodando"); if (est.JogoAntes.Count > 0) MostrarInicial(); })); foto("22c_inicial");
            Invoke(new Action(() => { noCiclo = pedirReinicio = true; ocupado = false; PodeCancelar(false); VisualTerminou("60 de 60 aplicada(s)."); })); foto("23_reiniciar");
            int k = 24; Action<string, string, MessageBoxButtons, MessageBoxIcon> pergunta = (tit, msg, b, ic) =>
            {
                Invoke(new Action(() => { Cor cor; string i = MessageBox.Icone(ic, out cor); var ops = MessageBox.Opcoes(ref msg, b); var x = nova.MontarPergunta(tit, msg, ops, i, cor, 540, v => { }); double w = nova.Raiz.ActualWidth, h = nova.Raiz.ActualHeight; x.Resources.MergedDictionaries.Add(nova.Raiz.Resources); x.Width = w; x.Height = h; x.Measure(new System.Windows.Size(w, h)); x.Arrange(new System.Windows.Rect(0, 0, w, h)); nova.Salvar(Path.Combine(captura, k++ + "_pergunta.png"), x); }));
            };
            pergunta("Desligar o que fica de fora?", "18 ajustes que estão ligados não fazem parte de \"Poucas\".\n\nSim: desliga esses 18, volta cada um ao original e mede de novo a partir daí.\n\nNão: tudo o que já está ligado continua.\n\nCancelar: não muda nada.", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            pergunta("Voltar o PC ao que era antes do app?", "Todas as mudanças que o app fez são desfeitas, uma por uma, com o valor original guardado. Depois é só reiniciar.", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            Invoke(new Action(() => { nova.Ir("inicio"); AtualizarTela(); }));
        }

        // ------------------------------------------------------------ perguntas dentro do app
        // Mesmo nome do MessageBox do Windows de propósito: dentro desta janela, toda pergunta sai no desenho do app.
        // As linhas "Sim: ..." e "Não: ..." do texto viram a explicação de cada botão
        static class MessageBox
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h, bool inverte);
            internal static List<Tela8.Opcao> Opcoes(ref string msg, MessageBoxButtons b)
            {
                var l = new List<Tela8.Opcao>(); Action<string, DialogResult> op = (t, r) => l.Add(new Tela8.Opcao { Texto = t, Valor = (int)r });
                if (b == MessageBoxButtons.YesNo || b == MessageBoxButtons.YesNoCancel) { op("Sim", DialogResult.Yes); op("Não", DialogResult.No); if (b == MessageBoxButtons.YesNoCancel) op("Cancelar", DialogResult.Cancel); }
                else { op(b == MessageBoxButtons.OKCancel ? "Continuar" : "Entendi", DialogResult.OK); if (b == MessageBoxButtons.OKCancel) op("Cancelar", DialogResult.Cancel); }
                msg = msg.Replace("\r", ""); foreach (var o in l) { var m = Regex.Match(msg, "(?m)^" + o.Texto + @"\b([^:\n]*):[ ]*(.+)$"); if (!m.Success) continue; string cond = m.Groups[1].Value.Trim().Trim('(', ')'), t = m.Groups[2].Value.Trim(); o.Explica = cond == "" ? char.ToUpper(t[0]) + t.Substring(1) : char.ToUpper(cond[0]) + cond.Substring(1) + ": " + t; msg = msg.Remove(m.Index, m.Length); }
                msg = Regex.Replace(msg, @"\n{3,}", "\n\n").Trim(); return l;
            }
            internal static string Icone(MessageBoxIcon i, out Cor c) { c = i == MessageBoxIcon.Error ? VERMELHO : LARANJA; return i == MessageBoxIcon.Error ? "i_nao" : i == MessageBoxIcon.Warning ? "i_alerta" : "i_info"; }
            public static DialogResult Show(Janela j, string msg, string titulo, MessageBoxButtons b, MessageBoxIcon i, MessageBoxDefaultButton padrao = MessageBoxDefaultButton.Button1)
            {
                var sair = b == MessageBoxButtons.YesNo ? DialogResult.No : b == MessageBoxButtons.OK ? DialogResult.OK : DialogResult.Cancel; if (j.captura != null || j.nova == null) return j.nova == null ? System.Windows.Forms.MessageBox.Show(msg, titulo, b, i, padrao) : j.trocaPerfil && b != MessageBoxButtons.OK ? DialogResult.Yes : sair;
                var ops = Opcoes(ref msg, b); if (titulo == "Otimizador Gabriel") { var m = Regex.Match(msg, @"^([^\n]{4,70}\?)(\n|$)"); titulo = m.Success ? m.Groups[1].Value : "Atenção"; if (m.Success) msg = msg.Substring(m.Length).Trim(); }
                Cor cor; string ic = Icone(i, out cor); int p = padrao == MessageBoxDefaultButton.Button2 && ops.Count > 1 ? ops[1].Valor : ops[0].Valor;
                if (j.WindowState == FormWindowState.Minimized) j.WindowState = FormWindowState.Normal; j.Activate(); if (GetForegroundWindow() != j.Handle) FlashWindow(j.Handle, true);
                return (DialogResult)j.nova.Perguntar(j.Handle, j.RectangleToScreen(j.ClientRectangle), titulo, msg, ops, p, (int)sair, ic, cor);
            }
        }
    }
}
