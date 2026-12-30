using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace REIOtimizador
{
    // Na tela: "Achar o que piorou" (rede de segurança) e "Meu FPS cai do nada" (gravação de uma partida)
    public partial class Janela
    {
        Botao btnAchar, btnQueda; Label lblQueda; System.Windows.Forms.Timer relQueda; Process gravador; string gravandoEm;

        // ------------------------------------------------------------ rede de segurança
        bool Pior() { return est != null && (est.Caca != null || Rede.Julgar(est.JogoAntes, est.JogoDepois) == Veredito.Piorou && est.Ativos.Count > 0 && MesmoPc()); }
        // mede só o jogo, sem mexer no ANTES nem no DEPOIS guardados. null = cancelou; vazio = não rodou
        Dictionary<string, double> MedirJogo(string jogo, string etapa, bool f10)
        {
            Queda.Soltar(); UI(() => PodeCancelar(true)); Medindo("Procurando o que piorou", f10 ? 5 : 8);
            try { return MedirJogo1(jogo, etapa, f10); } finally { Medindo(null); }
        }
        Dictionary<string, double> MedirJogo1(string jogo, string etapa, bool f10)
        {
            string aviso = "PROCURANDO O QUE PIOROU: " + etapa + ".\nNão use o PC. O jogo abre e fecha sozinho algumas vezes; se fechar o app, ele continua daqui quando abrir de novo.";
            Aviso(f10 ? "PROCURANDO O QUE PIOROU: " + etapa + "." : aviso);
            if (Num(est.SistemaAntes, "bateria") == 0) for (int t = 0; t < 1200 && Jogos.NaBateria() && !Testes.Cancelado; t++) { if (t % 20 == 0) Status("Ligue o notebook na tomada para o teste ser justo…", -1); Thread.Sleep(250); }
            if (!Testes.Cancelado && Num(est.SistemaAntes, "bateria") == 0 && Jogos.NaBateria()) { Core.Log("procura: na bateria o teste sairia mais lento; não foi feito"); Aviso(""); return new Dictionary<string, double>(); }
            Calma.Esperar(Num(est.SistemaAntes, "cpu_fundo"), 180, false, e => Status(etapa + " — " + e, -1), () => Testes.Cancelado);
            var d = Testes.Cancelado ? null : Testes.Jogo(jogo, "DEPOIS", e => Status(etapa + " — " + e, -1), Aviso, f10);
            Aviso(""); if (Testes.Cancelado) return null;
            if (d.Count > 0) Core.Log("procura (" + etapa + "): " + Num(d, "avg_fps").ToString("F1") + " FPS, 1% low " + Num(d, "one_pct_low_fps").ToString("F1"));
            return d;
        }

        Rede.Meios MeiosDaRede(string jogo, bool f10)
        {
            Func<string, Item> it = id => itens.FirstOrDefault(i => i.Id == id);
            return new Rede.Meios
            {
                Ativa = id => est.Ativos.Contains(id) && it(id) != null,
                Nome = id => it(id) == null ? id : it(id).Titulo,
                Fechando = () => fechando,
                Salvar = () => Core.SalvarEstado(est),
                Medir = etapa => MedirJogo(jogo, etapa, f10),
                Desligar_tudo = () => { bool sim = true; try { Invoke(new Action(() => sim = MessageBox.Show(this, "A procura parou no meio, então ainda não dá para dizer o que deixou o jogo pior.\n\nSim: por segurança, o app desliga agora todas as opções que podem ter causado isso.\nNão: fica como está, e você continua depois em \"Achar o que piorou\".", "Achar o que piorou", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)); } catch { } return sim; },
                Desligar = id => { Status("Desligando para testar: " + it(id).Titulo, -1); Core.Log("> procura: sem " + it(id).Titulo); bool ok = Otim.Desativar(it(id)); if (id == "afterburneroc" || id == "afterburner") Afterburner.Concluir(); UI(AtualizarTela); return ok; },
                Ligar = id => { Status("Ligando de novo: " + it(id).Titulo, -1); Core.Log("> procura: de volta " + it(id).Titulo); bool ok = Otim.Ativar(it(id)); UI(AtualizarTela); return ok; },
                DesfazerTudo = () =>
                {
                    Status("Voltando tudo ao original…", -1); Reverter.OutraConta = null; Reverter.Tudo(); Otim.ZerarRegras(); est = Core.CarregarEstado(); Otim.Est = est; MarcarReinicio();
                    return Reverter.UltimasFalhas == 0;
                }
            };
        }

        // começa ou continua a procura. Devolve a frase para a tela, ou null se o app está fechando
        string Procurar(bool nova)
        {
            string jogo = est.JogoTeste != null && File.Exists(est.JogoTeste) ? est.JogoTeste : null;
            if (jogo == null) { est.Caca = null; Core.SalvarEstado(est); return "O jogo do teste não está mais neste PC: não dá para procurar o que piorou."; }
            if (nova || est.Caca == null) est.Caca = new Caca { Ruim = est.JogoDepois, Data = est.Data, Calor = Cs2Bench.Calor(est.JogoDepois) }; else if (est.Caca.Parada) est.Caca.Parada = false; else est.Caca.Retomadas++;
            string calor = est.Caca.Calor;
            Core.SalvarEstado(est); bool driver = est.Ativos.Any(Catalogo.DriverDeVideo); int conta = est.Ativos.Count;
            Core.Log("=== O jogo ficou pior depois das otimizações: procurando o que causou" + (nova ? "" : " (continuação)") + " ===");
            var f = Rede.Seguir(est, MeiosDaRede(jogo, !Cs2Bench.Sozinho(est.JogoAntes)), Piora.Assinatura(an));
            if (!f.Terminou) { if (f.Texto != null) { abrirFim = "resultados"; Core.Log("procura: " + f.Texto); UI(AtualizarTela); } return f.Texto; }
            abrirFim = "resultados"; Core.SalvarEstado(est); Core.Log("procura: " + f.Texto); UI(() => { MostrarResultados(); AtualizarTela(); });
            return Esfriar(calor) + f.Texto + (Piora.Tem(Piora.PACOTE) && driver ? " O driver de vídeo novo continua instalado, e ele também pode ser a causa." : "");
        }

        // perdas pequenas, uma por vez, passariam sempre como variação: a soma aparece contra o primeiro teste. Só com o mesmo PC, o mesmo jogo, a mesma tomada ou bateria e até 30 dias
        string DesdeOPrimeiro()
        {
            DateTime q; string p;
            if (est.PrimeiroPc == null || est.PrimeiroPc != est.AntesPc || est.PrimeiroData == est.Data || !DateTime.TryParse(est.PrimeiroData, out q) || (DateTime.Now - q).TotalDays > 30) return "";
            if (!string.Equals(est.PrimeiroJogo, est.JogoTeste, StringComparison.OrdinalIgnoreCase) || !Num(est.SistemaPrimeiro, "bateria").Equals(Num(est.SistemaDepois, "bateria")) || Rede.Julgar(est.JogoPrimeiro, est.JogoDepois, out p) != Veredito.Piorou) return "";
            return " Atenção: em comparação com o primeiro teste deste PC, de " + DataCurta(est.PrimeiroData) + ", o jogo está " + p + ". Pode ser uma atualização do jogo. Para tirar a dúvida, use Voltar ao original e meça de novo.";
        }

        // depois do DEPOIS: melhorou, empatou, piorou ou não dá para dizer. Nunca "o ganho" com perda
        string Veredicto(out bool pior)
        {
            abrirFim = "resultados"; string frase; var v = Rede.Julgar(est.JogoAntes, est.JogoDepois, out frase); pior = v == Veredito.Piorou;
            string rel = GerarRelatorio() ? " O relatório está na Área de Trabalho." : "";
            string desde = pior ? "" : DesdeOPrimeiro();
            if (v == Veredito.Melhorou) return "Concluído! O jogo ficou " + frase + ". Os números estão na tabela." + desde + rel;
            if (v == Veredito.Empatou) return "Concluído. No jogo não apareceu diferença que dê para medir: o que mudou está dentro da variação do próprio teste." + desde + rel;
            if (v == Veredito.Piorou) return "O jogo ficou " + frase + "." + rel;
            if (v == Veredito.NaoCompara) return "Concluído, mas o jogo foi medido de um jeito antes e de outro depois: o FPS não dá para comparar." + rel;
            if (est.JogoAntes.Count > 0) return "Concluído, mas " + (est.JogoTeste == null ? "o jogo" : Otim.NomeDoJogo(Path.GetFileName(est.JogoTeste)) ?? Path.GetFileNameWithoutExtension(est.JogoTeste)) + " não rodou no teste DEPOIS: não dá para dizer se o FPS melhorou ou piorou. Clique em Medir de novo." + rel;
            return "Concluído. Este teste mediu só o Windows, então ainda não dá para falar de FPS. Para isso, escolha um jogo na hora de começar." + rel;
        }

        // ------------------------------------------------------------ o que está valendo, e o resultado para mandar
        List<Valendo.Linha> valendo;
        // só lê. O que o Windows desfez aparece no cartão com o motivo, e o 1 clique tenta de novo
        string ConferirValendo(bool reiniciou = false)
        {
            if (Core.Simular) return "[simulação] releria as opções ligadas.";
            valendo = Valendo.Agora(est); string f = Valendo.Frase(valendo); Core.Log("conferência: " + f);
            foreach (var x in valendo.Where(x => x.S != Valendo.Situacao.Certo)) { var it = itens.FirstOrDefault(i => i.Id == x.Id); Core.Log("   " + (it == null ? x.Id : it.Titulo) + ": " + (x.S == Valendo.Situacao.Desfeito ? "NÃO está valendo, " : x.S == Valendo.Situacao.DaPessoa ? "" : "não conferida, ") + x.Motivo); } // só depois de reiniciar dá para dizer que foi o Windows: no meio do uso, pode ter sido a pessoa
            foreach (var x in valendo.Where(x => x.S == Valendo.Situacao.Certo)) { string m; if (est.Falhas.TryGetValue(x.Id, out m) && m.StartsWith("o Windows ou outro programa desfez")) est.Falhas.Remove(x.Id); }
            if (reiniciou) foreach (var x in valendo.Where(x => x.S == Valendo.Situacao.Desfeito && !est.Falhas.ContainsKey(x.Id))) est.Falhas[x.Id] = "o Windows ou outro programa desfez: " + x.Motivo;
            Core.SalvarEstado(est); UI(AtualizarTela); return f;
        }
        void CopiarResultado()
        {
            if (an == null || est == null) return;
            string t = Valendo.Limpar(Valendo.Resultado(Versao, an, est, itens, TabelaTexto(), valendo, Environment.UserName, Environment.MachineName), Valendo.Contas());
            try { Clipboard.SetText(t); Avisar("Copiado. É só colar onde quiser: o texto tem as peças, as opções ligadas e os números. Não tem o seu nome, e-mail, pastas nem endereço de rede, e o app não envia nada sozinho."); }
            catch (Exception e) { Avisar("Não deu para copiar: " + e.Message); }
        }

        // ------------------------------------------------------------ conferência no meio da otimização
        // chamado no fim de cada grupo: "novas" é o que acabou de ser ligado. Devolve a frase para a tela, ou null se está tudo funcionando
        // grupos que voltaram sem resolver o problema: no fim, se o PC já normalizou, ganham uma segunda chance
        readonly List<string> soltos = new List<string>(); Meio.Foto comecou; string soltosNome = "";
        string TentarDeNovo()
        {
            if (soltos.Count == 0 || comecou == null) return null; var l = soltos.Select(x => itens.FirstOrDefault(i => i.Id == x)).Where(i => i != null && !est.Ativos.Contains(i.Id)).ToList(); soltos.Clear(); if (l.Count == 0) return null;
            Status("Vendo se o PC já normalizou…", -1); var agora = Meio.Tirar(25, true); Func<string, bool> prop = s => Core.Backup.ToList().Any(m => m.Alvo != null && m.Alvo.EndsWith(@"\Services\" + s, StringComparison.OrdinalIgnoreCase));
            string nomes = l.Count <= 4 ? string.Join(", ", l.Select(i => i.Titulo)) : l.Count + " opções (" + soltosNome + ")";
            if (Meio.Quebrou(comecou, agora, prop).Count > 0) return (l.Count == 1 ? " Ficou desligada por segurança: " : " Ficaram desligadas por segurança: ") + nomes + ". Quando isso normalizar, clique de novo para ligar.";
            Core.Log("conferência: o PC normalizou; ligando de novo " + nomes); foreach (var i in l) { Core.Log("> " + i.Titulo); Otim.Ativar(i); } UI(AtualizarTela);
            var novas = l.Where(i => est.Ativos.Contains(i.Id)).ToList(); string q = ConferirGrupo(ref agora, novas, soltosNome); soltos.Clear();
            return q ?? " Depois normalizou, e liguei o grupo de novo.";
        }

        string ConferirGrupo(ref Meio.Foto foto, List<Item> novas, string nome)
        {
            if (foto == null || novas.Count == 0) return null;
            var g = novas.Where(x => !Catalogo.EhDriver(x.Id)).ToList(); if (g.Count < novas.Count) foto.SoBasico = true; novas.Clear(); // driver instalado não volta por aqui, e até reiniciar é normal a tela e a placa estranharem
            if (g.Count == 0) { foto = Meio.Tirar(25, true); return null; }
            Status("Conferindo depois de " + nome + ": internet, som, placa, monitor e serviços…", -1);
            Func<string, Item> it = id => itens.FirstOrDefault(i => i.Id == id);
            Action<string> desligar = id => { Core.Log("> conferência: desligar " + it(id).Titulo); Otim.Desativar(it(id)); if (id.StartsWith("afterburner")) Afterburner.Concluir(); };
            var p = new Meio.Passos
            {
                Tirar = () => Meio.Tirar(25, true), Parar = () => fechando, Log = s => Core.Log("   " + s),
                DeProposito = s => Core.Backup.ToList().Any(m => m.Alvo != null && m.Alvo.EndsWith(@"\Services\" + s, StringComparison.OrdinalIgnoreCase)),
                Desfazer = () => { foreach (var x in Enumerable.Reverse(g)) desligar(x.Id); UI(AtualizarTela); return !g.Any(x => est.Ativos.Contains(x.Id)); }
            };
            string motivo; var fim = Meio.Conferir(ref foto, p, out motivo);
            if (fim == Meio.Fim.Certo || fim == Meio.Fim.Cancelado) return null;
            if (fim == Meio.Fim.NaoFoiOApp) { soltos.AddRange(g.Select(x => x.Id)); soltosNome = soltosNome == "" || soltosNome == nome ? nome : soltosNome + " e " + nome; }
            if (fim == Meio.Fim.NaoFoiOApp) return " Durante a otimização, " + motivo + ". Voltei o grupo " + nome + " ao original, e não resolveu: pode ser algo de fora do app, ou só normalizar depois de reiniciar.";
            var culpados = new List<string>(); Status("Achando qual opção de " + nome + " causou isso…", -1);
            Meio.Achar(g.Select(x => x.Id).ToList(), foto, p, id => { Core.Log("> conferência: ligar " + it(id).Titulo); Otim.Ativar(it(id)); }, desligar, id => { Piora.Marcar(id, motivo); culpados.Add(it(id).Titulo); });
            UI(AtualizarTela); Core.Log("conferência: " + (culpados.Count == 0 ? "ligando de novo não se repetiu" : "causa: " + string.Join(", ", culpados)));
            return culpados.Count == 0 ? null : " Desliguei " + string.Join(", ", culpados) + ", porque " + motivo + ".";
        }

        // a placa esquentou e perdeu velocidade no teste: overclock só piora isso, então ele sai deste PC
        string Esfriar(string calor)
        {
            if (calor == null) return "";
            var oc = itens.FirstOrDefault(i => i.Id == "afterburneroc"); string t = char.ToUpper(calor[0]) + calor.Substring(1) + ". ";
            if (oc == null || !est.Ativos.Contains(oc.Id) || Core.Simular)
            {
                if (!Core.Simular && est.Ativos.Contains("afterburner") && Afterburner.EnergiaAcima()) { Afterburner.Fechar(); Afterburner.EnergiaDeFabrica(); Afterburner.Abrir(); t += "Voltei o limite de energia da placa ao de fábrica. "; }
                return t + "Limpe a poeira e confira se as ventoinhas da placa giram. ";
            }
            Core.Log("> Desligar: " + oc.Titulo + " (" + calor + ")"); Piora.Marcar(oc.Id, calor);
            bool ok = Otim.Desativar(oc); Afterburner.Fechar(); Afterburner.EnergiaDeFabrica(); Afterburner.Abrir(); Afterburner.Concluir(); UI(AtualizarTela);
            return t + (ok ? "Desliguei o overclock. " : "Tentei desligar o overclock, mas parte não voltou. ") + "Limpe a poeira e confira se as ventoinhas da placa giram. ";
        }

        void AcharOQuePiorou()
        {
            if (ocupado || an == null || Core.Simular) return;
            if (!Pior()) { Avisar("Nenhum teste de jogo guardado saiu pior que o ANTES."); return; }
            if (est.Caca != null) { if (MessageBox.Show(this, "A procura do que piorou parou no meio. Continuar de onde estava?\n\nO jogo abre e fecha sozinho algumas vezes. Não use o PC enquanto isso.", "Achar o que piorou", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Rodar("Procurando o que piorou…", () => Procurar(false), false, true); return; }
            string frase; Rede.Julgar(est.JogoAntes, est.JogoDepois, out frase); bool auto = Cs2Bench.Sozinho(est.JogoAntes);
            if (MessageBox.Show(this, "No teste guardado, " + (est.JogoTeste == null ? "o jogo" : Otim.NomeDoJogo(Path.GetFileName(est.JogoTeste)) ?? Path.GetFileNameWithoutExtension(est.JogoTeste)) + " ficou " + frase + ".\n\nO app vai repetir o teste e, se confirmar, desligar um grupo de opções por vez até achar o que causou. O que piorou fica desligado; o resto continua.\n\n" + (auto ? "Leva de 20 a 60 minutos, com o CS2 abrindo e fechando sozinho. Não use o PC enquanto isso." : "Você vai precisar repetir a mesma cena e apertar F10 algumas vezes.") + "\n\nComeçar agora?", "Achar o que piorou", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Rodar("Procurando o que piorou…", () => Procurar(true), false, true);
        }

        // quem já estava pior antes desta versão: pergunta uma vez por resultado
        void OferecerProcura()
        {
            if (Core.Simular || captura != null || ocupado || est.Caca != null || !Pior() || est.Fase == "aguardando_reboot") return;
            string marca = (est.Data ?? "?") + "|" + Num(est.JogoDepois, "avg_fps").ToString("F1", System.Globalization.CultureInfo.InvariantCulture), arq = Path.Combine(Core.Base, "oferta_procura.txt");
            try { if (File.Exists(arq) && File.ReadAllText(arq) == marca) return; File.WriteAllText(arq, marca); } catch { return; }
            AcharOQuePiorou();
        }

        // o conjunto já piorou este PC e o culpado não apareceu: aplicar de novo só com a pessoa sabendo
        bool AceitaPacote()
        {
            string m = Piora.Motivo(Piora.PACOTE); if (m == null) return true;
            if (MessageBox.Show(this, "Em " + Piora.Quando(Piora.PACOTE) + ", neste PC, " + m + ". Por isso tudo voltou ao original.\n\nAplicar o pacote de novo mesmo assim? O app mede antes e depois outra vez.", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
            est.Piorou.Remove(Piora.PACOTE); Core.SalvarEstado(est); return true;
        }

        // ------------------------------------------------------------ "Meu FPS cai do nada"
        static string PastaQuedas { get { return Path.Combine(Core.Base, "quedas"); } }

        Botao btnFino; const string QUEDA = "Meu FPS cai do nada"; // o texto do botão conta em que pé está a gravação
        void MontarQueda(Cartao c)
        {
            btnQueda = new Botao(QUEDA, EstiloBotao.Secundario) { Size = new Size(Tema.P(230), Tema.P(38)) };
            btnAchar = new Botao("Achar o que piorou", EstiloBotao.Secundario) { Size = new Size(Tema.P(200), Tema.P(38)), Visible = false };
            lblQueda = Rotulo("O app grava uma partida sua e diz o que derrubou o FPS: calor, memória, outro programa ou driver. Só lê, não mexe no jogo.", Tema.Pequena, Tema.Suave, false);
            btnFino = new Botao("Ajuste fino deste PC", EstiloBotao.Secundario) { Size = new Size(Tema.P(210), Tema.P(38)), Visible = false }; btnFino.Click += (s, e) => AjusteFino(); c.Controls.Add(btnFino);
            btnQueda.Click += (s, e) => Queda1(); btnAchar.Click += (s, e) => AcharOQuePiorou();
            relQueda = new System.Windows.Forms.Timer { Interval = 2000 }; relQueda.Tick += (s, e) => OlharGravador();
            c.Controls.AddRange(new Control[] { btnQueda, btnAchar, lblQueda });
        }
        // devolve quanto a mais o quadro precisa de altura: em janela estreita os botões descem de linha em vez de sumir
        int LayoutQueda(int y, int largura)
        {
            int y0 = y; btnQueda.Location = new Point(Tema.P(16), y); int x = btnQueda.Right + Tema.P(10);
            btnAchar.Visible = Pior(); btnFino.Visible = temCs2;
            foreach (var b in new[] { btnAchar, btnFino }.Where(b => b == btnAchar ? Pior() : temCs2))
            {
                if (x + b.Width + Tema.P(16) > largura) { x = Tema.P(16); y += Tema.P(46); }
                b.Location = new Point(x, y); x = b.Right + Tema.P(10);
            }
            lblQueda.Visible = largura - x > Tema.P(180); // janela pequena: os botões valem mais que a explicação
            lblQueda.SetBounds(x + Tema.P(4), y, Math.Max(Tema.P(60), largura - x - Tema.P(20)), Tema.P(38));
            return y - y0;
        }

        void Queda1()
        {
            if (gravador != null) { PararGravador(); return; }
            if (an == null) return; if (ocupado) { Avisar("Espere o app terminar o que está fazendo e clique de novo."); return; }
            if (adiada != null) { string a = adiada; Pronta(); LerQuedas(a, true); return; }
            if (!Core.TemTool("REI_Queda.exe")) { Avisar("A ferramenta de gravação não está no lugar: quase sempre é o antivírus que apagou. Abra o app de novo."); return; }
            if (Core.Simular) { Avisar("[simulação] gravaria uma partida."); return; }
            if (MessageBox.Show(this, "Clique em Continuar, abra o jogo e jogue normalmente, uma ou duas partidas. O app grava uma vez por segundo o FPS, a placa de vídeo, a memória e os outros programas.\n\nQuando você fechar o jogo, a gravação para sozinha e o app mostra o que derrubou o FPS. Pode minimizar ou fechar o app: o resultado aparece quando você abrir de novo.\n\nNada é enviado para a internet.", "Meu FPS cai do nada", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            try
            {
                Directory.CreateDirectory(PastaQuedas);
                foreach (var v in new DirectoryInfo(PastaQuedas).GetFiles("*.csv").OrderByDescending(x => x.LastWriteTime).Skip(5)) try { v.Delete(); } catch { }
                string lista = Path.Combine(PastaQuedas, "jogos.txt"), jogo = JogoDoTeste();
                File.WriteAllLines(lista, Otim.ExesParaGravar().Concat(new[] { jogo, est.JogoExe }.Where(x => !string.IsNullOrEmpty(x)).Select(Path.GetFileName)).Where(x => x.IndexOf("valorant", StringComparison.OrdinalIgnoreCase) < 0).Distinct(StringComparer.OrdinalIgnoreCase), new UTF8Encoding(false));
                gravandoEm = Path.Combine(PastaQuedas, DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".csv");
                gravador = Process.Start(new ProcessStartInfo(Core.Tool("REI_Queda.exe"), "--saida \"" + gravandoEm + "\" --lista \"" + lista + "\" --espera 3600 --max 7200") { UseShellExecute = false, CreateNoWindow = true });
                Core.Log("gravando a próxima partida para achar as quedas de FPS"); relQueda.Start(); OlharGravador();
            }
            catch (Exception e) { gravador = null; Avisar("Não deu para gravar: " + e.Message); }
        }
        static void PararGravador() { Queda.Parar(); }

        void OlharGravador()
        {
            if (gravador == null) { if (adiada == null) relQueda.Stop(); else if (!ocupado && !JogoAberto(adiada)) { string a = adiada; Pronta(); LerQuedas(a); } return; }
            if (!gravador.HasExited) { string t = File.Exists(gravandoEm + ".tmp") || Directory.GetFiles(PastaQuedas, "*.csv.tmp").Any(x => File.GetLastWriteTime(x) > DateTime.Now.AddSeconds(-20)) ? "Gravando… parar agora" : "Esperando o jogo… cancelar"; if (btnQueda.Text != t) { btnQueda.Text = t; btnQueda.Invalidate(); } return; }
            if (ocupado) return; // terminou no meio de um teste: lê assim que o app ficar livre
            int cod = -1; try { cod = gravador.ExitCode; } catch { }
            gravador = null; relQueda.Stop(); btnQueda.Text = QUEDA;
            // app reaberto no meio: não sabe o nome do arquivo, então pega o que acabou de ficar pronto
            if (!File.Exists(gravandoEm)) { var n = new DirectoryInfo(PastaQuedas).GetFiles("*.csv").OrderByDescending(x => x.LastWriteTime).FirstOrDefault(); if (n != null && n.LastWriteTime > DateTime.Now.AddMinutes(-2) && !File.Exists(n.FullName + ".lida")) gravandoEm = n.FullName; } btnQueda.Invalidate();
            bool calada = Queda.Calada; Queda.Calada = false; // foi o próprio app que parou a gravação para medir o jogo: um aviso agora cobriria o resultado do teste
            if (cod == 7) { if (!calada) Avisar("Gravação cancelada."); }
            else if (cod == 3) Avisar("Nenhum jogo conhecido abriu: nada foi gravado. Se o seu jogo não está na lista, escolha o .exe dele em Ajustes > Opções avançadas > Teste de desempenho e tente de novo. O Valorant fica de fora por causa do anticheat dele.");
            else if (cod == 5) { if (!calada) Avisar("A partida gravada foi curta demais para dizer alguma coisa. Jogue pelo menos 3 minutos."); }
            else if (cod == 4) Avisar("O Windows não deixou gravar. Reinicie o PC e tente de novo.");
            else if (cod == 0 || (cod == -1 && File.Exists(gravandoEm))) LerQuedas(gravandoEm); else Avisar("A gravação parou antes da hora (código " + cod + ").");
        }

        // gravação que terminou com o app fechado, e gravador que ainda está rodando
        void RetomarQuedas()
        {
            if (Core.Simular || captura != null) return;
            try
            {
                var p = Process.GetProcessesByName("REI_Queda").FirstOrDefault();
                var ult = Directory.Exists(PastaQuedas) ? new DirectoryInfo(PastaQuedas).GetFiles("*.csv").OrderByDescending(x => x.LastWriteTime).FirstOrDefault() : null;
                if (p != null) { gravador = p; gravandoEm = Path.Combine(PastaQuedas, "-"); relQueda.Start(); return; }
                // o PC travou ou desligou no meio da partida: é justamente a gravação que mais interessa
                if (Directory.Exists(PastaQuedas)) foreach (var t in new DirectoryInfo(PastaQuedas).GetFiles("*.csv.tmp"))
                {
                    string fim = t.FullName.Substring(0, t.FullName.Length - 4); if (File.Exists(fim) || t.Length < 9000) { t.Delete(); continue; }
                    t.MoveTo(fim); Core.Log("gravação de quedas: a última não foi fechada direito (o PC desligou ou travou no meio); vou ler o que deu para gravar"); if (ult == null || t.LastWriteTime > ult.LastWriteTime) ult = new FileInfo(fim);
                }
                if (ult != null && !File.Exists(ult.FullName + ".lida") && DateTime.Now - ult.LastWriteTime < TimeSpan.FromDays(7)) LerQuedas(ult.FullName);
            }
            catch (Exception e) { Core.Log("gravação de quedas: " + e.Message); }
        }

        // a leitura pode desligar o overclock: com a partida ainda aberta, espera ela fechar (ou a pessoa clicar)
        string adiada; void Pronta() { adiada = null; relQueda.Stop(); btnQueda.Text = QUEDA; btnQueda.Invalidate(); }
        static bool JogoAberto(string arq)
        {
            try { string l = File.ReadLines(arq).FirstOrDefault() ?? ""; var m = System.Text.RegularExpressions.Regex.Match(l, @"^#jogo=(.+?)\.exe;", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (!m.Success) return false;
                var p = Process.GetProcessesByName(m.Groups[1].Value); foreach (var x in p) x.Dispose(); return p.Length > 0; } catch { return false; }
        }
        void LerQuedas(string arq, bool agora = false)
        {
            if (ocupado || arq == null || !File.Exists(arq)) return;
            if (!agora && captura == null && JogoAberto(arq)) { adiada = arq; btnQueda.Text = "Ver o que derrubou o FPS"; btnQueda.Invalidate(); relQueda.Start(); Avisar("A gravação está pronta. O resultado aparece quando você fechar o jogo; para ver agora, clique em \"Ver o que derrubou o FPS\"."); return; }
            Queda.Laudo l = null;
            Rodar("Lendo a partida gravada…", () =>
            {
                var g = Queda.Ler(File.ReadAllLines(arq)); File.WriteAllText(arq + ".lida", "");
                if (g.Segs.Count < 60) return "A partida gravada foi curta demais para dizer alguma coisa. Jogue pelo menos 3 minutos.";
                l = Queda.Analisar(g, OcSeguro.HorasDasQuedas(g.Inicio), est.Ativos, Otim.NomeDoJogo(g.Jogo)); string extra = "";
                if (l.Desligar != null)
                {
                    var it = itens.FirstOrDefault(i => i.Id == l.Desligar);
                    if (it != null && est.Ativos.Contains(it.Id))
                    {
                        Core.Log("> Desligar: " + it.Titulo + " (" + l.Porque + ")"); Piora.Marcar(it.Id, "derrubou o FPS numa partida sua: " + l.Porque);
                        bool ok = Otim.Desativar(it); if (it.Id.StartsWith("afterburner")) { if (!Core.Simular) { Afterburner.Fechar(); Afterburner.EnergiaDeFabrica(); Afterburner.Abrir(); } Afterburner.Concluir(); } if (!Core.Simular) Desfez(); // a energia extra também esquenta: volta junto
                        extra = ok ? "\n\nA opção \"" + it.Titulo + "\" já foi desligada e não volta na otimização automática deste PC. Jogue de novo e grave outra vez para confirmar." : "\n\nTentei desligar \"" + it.Titulo + "\", mas parte não voltou. " + Porque();
                    }
                }
                Core.Log("quedas de FPS: " + l.Texto + extra.Replace("\n", " "));
                UI(() => MessageBox.Show(this, l.Texto + extra, "Meu FPS cai do nada", MessageBoxButtons.OK, MessageBoxIcon.Information));
                return l.Eventos.Count == 0 ? "Partida lida: nenhuma queda do nada." : "Partida lida: " + l.Eventos.Count + (l.Eventos.Count == 1 ? " queda" : " quedas") + ". O motivo está em \"O que o app fez\".";
            }, false);
        }
    }
}
