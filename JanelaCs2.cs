// Página "FPS no CS2": escolhe um perfil, o app mede, aplica, reinicia, mede de novo e mostra os dois números lado a lado.
// Também o botão "Jogar CS2" do menu e o destaque do Início.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace REIOtimizador
{
    public partial class Janela
    {
        // o que cada perfil acrescenta ao Recomendado. A imagem só muda no 2 e no 3
        static readonly string[] IMAGEM_CS2 = { "cs2leve", "cs2res" };
        static readonly string[] CARTOES_CS2 = { "cs2cfg", "cs2hz", "cs2nucleos", "cs2leve", "cs2res", "cs2reflex" };
        Botao btnJogar, btnEngrenagem, btnAplicarPerfil, btnImagem, btnDetalhes, btnHeroi; Heroi heroi; PainelFps fpsInicio, fpsCs2; Etapas etapas;
        CartaoPerfil[] perfis; int perfil = -1; Label lblPerfil, lblPerfilInfo, lblAjustesCs2; readonly List<CartaoOtim> cartoesCs2 = new List<CartaoOtim>();
        bool perfilRodando;

        // ---------------------------------------------------------------- menu: botão de jogar
        void MontarJogar(int y)
        {
            int m = Tema.P(18), h = Tema.P(42);
            btnJogar = new Botao("Jogar CS2", EstiloBotao.Primario) { Icone = "\uE768", Bounds = new Rectangle(m, y, lateral.Width - 2 * m - h - Tema.P(6), h), Visible = false };
            btnEngrenagem = new Botao("", EstiloBotao.Secundario) { Icone = "\uE713", Bounds = new Rectangle(lateral.Width - m - h, y, h, h), Visible = false, AccessibleName = "Perfil e ajustes do CS2" };
            btnJogar.Click += (s, e) => JogarCs2(); btnEngrenagem.Click += (s, e) => Ir("cs2");
            lateral.Controls.Add(btnJogar); lateral.Controls.Add(btnEngrenagem);
        }

        // pela Steam e pelo Explorer: o jogo abre sem administrador, com as opções de inicialização da pessoa
        void JogarCs2()
        {
            if (ocupado) { Avisar("Ainda não: o app está no meio de uma tarefa. Espere ela terminar para jogar."); return; }
            if (Core.Simular) { Avisar("[simulação] abriria o CS2 pela Steam."); return; }
            try { Process.Start("explorer.exe", "\"steam://rungameid/730\""); Status("Abrindo o CS2 pela Steam…", -2); WindowState = FormWindowState.Minimized; }
            catch (Exception e) { Core.Log("abrir o CS2: " + e.Message); Avisar("Não deu para abrir o CS2. Abra pela Steam: as otimizações valem do mesmo jeito."); }
        }

        // sem o CS2 no PC, o app fica sem nada dele no menu e o Início fala de todos os jogos
        void MostrarCs2()
        {
            btnJogar.Visible = btnEngrenagem.Visible = temCs2; semMenu.Remove("cs2"); if (!temCs2) semMenu.Add("cs2"); menu["cs2"].Visible = temCs2;
            if (!temCs2 && atual == "cs2") Ir("inicio");
            heroi.Selo = temCs2 ? "FEITO PARA CS2, SERVE PARA TODOS OS JOGOS" : "MAIS FPS EM TODOS OS JOGOS";
            heroi.Titulo = temCs2 ? "Mais FPS no seu CS2" : "Mais FPS nos seus jogos";
            heroi.Linha = temCs2 ? "Escolha um perfil. O app mede o seu FPS, aplica, reinicia e mede de novo, no seu PC." : "O app mede o PC, aplica o que serve para ele, reinicia e mede de novo.";
            btnHeroi.Text = temCs2 ? "Aumentar meu FPS" : "Otimizar agora";
            LayoutMenu();
        }

        void MontarHeroi(Panel p)
        {
            heroi = new Heroi(); fpsInicio = new PainelFps { Titulo = "Seu resultado", Vazio = "Nenhum teste ainda. O FPS do seu PC aparece aqui, antes e depois das otimizações." };
            btnHeroi = new Botao("Otimizar agora", EstiloBotao.Primario) { Icone = "\uE945", Size = new Size(Tema.P(190), Tema.P(42)), Enabled = false };
            btnHeroi.Click += (s, e) => { if (temCs2) Ir("cs2"); else AtivarVarios(Catalogo.Recomendados(itens), "recomendado"); };
            heroi.Controls.AddRange(new Control[] { fpsInicio, btnHeroi }); p.Controls.Add(heroi);
            heroi.Titulo = "Mais FPS nos seus jogos"; heroi.Selo = "ANALISANDO O PC…"; heroi.Linha = "O app mede o PC, aplica o que serve para ele, reinicia e mede de novo.";
        }

        // devolve a altura usada
        int LayoutHeroi(int x, int y, int w)
        {
            int pad = Tema.P(24), wn = Math.Max(Tema.P(300), Math.Min(Tema.P(400), w * 42 / 100));
            heroi.Width = w; heroi.LarguraTexto = w - wn - 3 * pad + Tema.P(8);
            int fim = heroi.FimTexto + Tema.P(18), h = Math.Max(Tema.P(240), fim + btnHeroi.Height + pad);
            heroi.SetBounds(x, y, w, h);
            btnHeroi.Location = new Point(pad, fim);
            fpsInicio.SetBounds(w - wn - Tema.P(16), Tema.P(16), wn, h - Tema.P(32)); heroi.Invalidate();
            return h;
        }

        // ---------------------------------------------------------------- página
        void MontarCs2()
        {
            var p = paginas["cs2"]; p.AutoScroll = true;
            etapas = new Etapas();
            fpsCs2 = new PainelFps { Titulo = "Seu FPS no CS2" };
            btnImagem = new Botao("Copiar imagem", EstiloBotao.Secundario) { Icone = "\uE72D", Size = new Size(Tema.P(170), Tema.P(34)) };
            btnDetalhes = new Botao("Ver detalhes", EstiloBotao.Secundario) { Icone = "\uE9D9", Size = new Size(Tema.P(170), Tema.P(34)) };
            btnImagem.Click += (s, e) => CopiarImagem(); btnDetalhes.Click += (s, e) => Ir("teste");
            lblPerfil = Rotulo("ESCOLHA O PERFIL", Tema.PequenaB, Tema.Suave);
            perfis = new[]
            {
                new CartaoPerfil(0, "Equilibrado", "A imagem do CS2 fica como você deixou. Entram só os ajustes do Windows, da placa de vídeo e do jogo."),
                new CartaoPerfil(1, "Competitivo", "O Equilibrado e mais a imagem leve: sombras, texturas e efeitos no baixo. A resolução fica a sua."),
                new CartaoPerfil(2, "FPS máximo", "O Competitivo em 1280x960. A imagem fica menos nítida e pode esticar. Só em tela cheia.")
            };
            for (int i = 0; i < perfis.Length; i++) { int n = i; perfis[i].Click += (s, e) => EscolherPerfil(n); }
            btnAplicarPerfil = new Botao("Aplicar perfil", EstiloBotao.Primario) { Icone = "\uE945", Size = new Size(Tema.P(190), Tema.P(42)), Enabled = false };
            btnAplicarPerfil.Click += (s, e) => AplicarPerfil();
            lblPerfilInfo = Rotulo("O app abre o CS2 sozinho num mapa com bots para medir: uns 4 minutos antes e uns 6 depois de reiniciar. Não use o PC enquanto ele mede.", Tema.Pequena, Tema.Suave, false);
            lblAjustesCs2 = Rotulo("AJUSTES DO CS2, UM POR UM", Tema.PequenaB, Tema.Suave);
            p.Controls.AddRange(new Control[] { etapas, fpsCs2, btnImagem, btnDetalhes, lblPerfil, btnAplicarPerfil, lblPerfilInfo, lblAjustesCs2 }); p.Controls.AddRange(perfis);
            p.Resize += (s, e) => LayoutCs2();
        }

        void EscolherPerfil(int n) { if (ocupado) return; perfil = n; for (int i = 0; i < perfis.Length; i++) perfis[i].Selecionado = i == n; }
        // o que já está ligado diz em que perfil o PC está; -1 = nada do app ligado ainda
        int PerfilAtual() { if (est == null) return -1; var rec = Catalogo.Recomendados(itens); int lig = rec.Count(i => est.Ativos.Contains(i.Id)); // uma opção solta não é um perfil
            return lig == 0 || lig * 2 < rec.Count ? -1 : est.Ativos.Contains("cs2res") ? 2 : est.Ativos.Contains("cs2leve") ? 1 : 0; }

        // cartões do CS2 também aqui (os mesmos de GPU & Jogos)
        void MontarCartoesCs2()
        {
            var p = paginas["cs2"]; foreach (var c in cartoesCs2) { p.Controls.Remove(c); c.Dispose(); } cartoesCs2.Clear();
            foreach (var id in CARTOES_CS2)
            {
                var it = itens.FirstOrDefault(i => i.Id == id); if (it == null) continue;
                var c = new CartaoOtim(it) { Icone = "\uE7FC", Testavel = Testavel(it) }; c.Testar += TestarCartao; c.Acionar += CartaoClicado;
                c.Ativo = est != null && est.Ativos.Contains(id); c.Fixar(); cartoesCs2.Add(c); p.Controls.Add(c);
            }
            if (perfil < 0) EscolherPerfil(PerfilAtual() >= 0 ? PerfilAtual() : an != null && an.Fraco ? 2 : 1);
            LayoutCs2();
        }

        void LayoutCs2()
        {
            var p = paginas["cs2"]; int x0 = p.Padding.Left, w = p.ClientSize.Width - p.Padding.Horizontal, oy = p.AutoScrollPosition.Y, y = p.Padding.Top + oy, gap = Tema.P(14);
            if (w < 100 || perfis == null) return;
            etapas.SetBounds(x0, y, w, Tema.P(52)); y += Tema.P(52) + Tema.P(18);
            // com resultado, os números vêm primeiro; sem ele, o perfil é o que interessa
            bool tem = fpsCs2.Dados != null && fpsCs2.Dados.TemAntes;
            fpsCs2.Visible = tem; btnDetalhes.Visible = tem; btnImagem.Visible = tem && fpsCs2.Dados.TemDepois;
            if (tem)
            {
                int h = Tema.P(214), wb = btnImagem.Width + gap; fpsCs2.SetBounds(x0, y, w - wb, h);
                btnImagem.Location = new Point(x0 + w - btnImagem.Width, y); btnDetalhes.Location = new Point(btnImagem.Left, btnImagem.Visible ? btnImagem.Bottom + Tema.P(8) : y);
                y += h + Tema.P(22);
            }
            lblPerfil.Location = new Point(x0, y); y += Tema.P(24);
            int cw = (w - 2 * gap) / 3, hp = perfis.Max(c => c.AlturaPara(cw));
            for (int i = 0; i < 3; i++) perfis[i].SetBounds(x0 + i * (cw + gap), y, cw, hp);
            y += hp + Tema.P(16);
            btnAplicarPerfil.Location = new Point(x0, y);
            int xi = btnAplicarPerfil.Right + Tema.P(16), wi = w - (xi - x0), hi = TextRenderer.MeasureText(lblPerfilInfo.Text, lblPerfilInfo.Font, new Size(Math.Max(50, wi - Tema.P(4)), 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
            lblPerfilInfo.SetBounds(xi, y + Math.Max(0, (btnAplicarPerfil.Height - hi) / 2), wi, hi);
            y += Math.Max(btnAplicarPerfil.Height, hi) + Tema.P(26);
            lblAjustesCs2.Visible = cartoesCs2.Count > 0; lblAjustesCs2.Location = new Point(x0, y); y += Tema.P(24);
            int cols = Math.Max(1, Math.Min(3, (w + gap) / (Tema.P(270) + gap))), lc = (w - gap * (cols - 1)) / cols;
            for (int l = 0; l < cartoesCs2.Count; l += cols)
            {
                var fila = cartoesCs2.Skip(l).Take(cols).ToList(); int alt = Math.Max(Tema.P(134), fila.Max(c => c.AlturaPara(lc)));
                for (int i = 0; i < fila.Count; i++) fila[i].SetBounds(x0 + i * (lc + gap), y, lc, alt);
                y += alt + gap;
            }
            p.AutoScrollMinSize = new Size(0, y - oy + p.Padding.Bottom - gap);
        }

        // Recomendado e o que o perfil pede; a imagem de um perfil mais leve sai quando a pessoa volta para um mais bonito
        void AplicarPerfil()
        {
            if (ocupado || an == null || est == null || perfil < 0) return;
            string exe = null; try { exe = Cs2Bench.Exe(); } catch { }
            if (exe != null && est.Fase != "aguardando_reboot") txtJogo.Text = exe; // com um ciclo aberto, o jogo do ANTES continua o mesmo
            var quer = IMAGEM_CS2.Take(perfil).ToList(); // 0 = nenhuma, 1 = imagem leve, 2 = imagem leve e resolução
            var lista = Catalogo.Recomendados(itens).Where(i => !IMAGEM_CS2.Contains(i.Id)).ToList();
            lista.AddRange(itens.Where(i => quer.Contains(i.Id) && i.Motivo == null && !Piora.Tem(i.Id))); // o que piorou neste PC só volta pelo cartão
            var tirar = itens.Where(i => IMAGEM_CS2.Contains(i.Id) && !quer.Contains(i.Id) && est.Ativos.Contains(i.Id)).ToList();
            perfilRodando = true;
            AtivarVarios(lista, "perfil " + perfis[perfil].Text, null, tirar);
            if (!ocupado) perfilRodando = false; // não chegou a começar
            AtualizarCs2();
        }

        // Imagem mais bonita dá menos FPS de propósito. Por isso ela volta ANTES do teste, e a comparação guardada sai:
        // senão o DEPOIS acusaria piora e o app procuraria um culpado que não existe. Devolve o que não voltou, em palavras
        string TirarImagem(List<Item> tirar)
        {
            string preso = "";
            foreach (var t in tirar) { if (fechando) return preso; Status("Desligando: " + t.Titulo, -1); Core.Log("> Desfazer: " + t.Titulo + " (mudou de perfil)"); if (!Otim.Desativar(t)) preso += " \"" + t.Titulo + "\" não voltou por inteiro. " + Porque(); }
            est.SistemaAntes = new Dictionary<string, double>(); est.JogoAntes = new Dictionary<string, double>(); est.SistemaDepois = new Dictionary<string, double>(); est.JogoDepois = new Dictionary<string, double>(); est.Data = est.AntesQuando = null;
            if (est.Fase == "aguardando_reboot") EncerrarCiclo(); est.Fase = "inicio"; Core.SalvarEstado(est);
            UI(MostrarResultados); return preso;
        }

        // ---------------------------------------------------------------- números
        DadosFps Dados()
        {
            if (est == null || est.JogoAntes == null || est.JogoAntes.Count == 0) return null;
            var a = est.JogoAntes; var d = est.JogoDepois ?? new Dictionary<string, double>(); Cs2Bench.MesmaCena(ref a, ref d);
            var r = new DadosFps { FpsA = Num(a, "avg_fps"), LowA = Num(a, "one_pct_low_fps"), Jogo = Cs2Bench.EhCs2(est.JogoTeste) ? "CS2" : Path.GetFileNameWithoutExtension(est.JogoTeste ?? "jogo"), Data = DataCurta(est.Data) };
            if (r.Data == "") r.Data = DataCurta(est.AntesQuando); if (d.Count == 0) return r;
            // medido de dois jeitos diferentes: mostrar um ganho seria inventar
            if (!Num(a, "auto_cs2").Equals(Num(d, "auto_cs2"))) { r.Nota = "ANTES e DEPOIS foram medidos de jeitos diferentes: não dá para comparar"; return r; }
            if (Bateria2()) { r.Nota = "Um teste foi na bateria e o outro na tomada: não dá para comparar"; return r; }
            r.FpsD = Num(d, "avg_fps"); r.LowD = Num(d, "one_pct_low_fps");
            r.GanhoFps = Ganho(r.FpsA, r.FpsD, true, Ruido(a, d, "avg_fps")); r.GanhoLow = Ganho(r.LowA, r.LowD, true, Ruido(a, d, "one_pct_low_fps"));
            r.Nota = Ressalvas().FirstOrDefault(); return r;
        }

        void AtualizarCs2()
        {
            if (est == null || perfis == null) return;
            var d = Dados(); bool cs2 = Cs2Bench.EhCs2(est.JogoTeste);
            fpsInicio.Dados = d; fpsInicio.Titulo = d == null ? "Seu resultado" : "Seu FPS " + d.No; fpsInicio.Invalidate();
            bool tinha = fpsCs2.Visible, tinhaD = btnImagem.Visible; fpsCs2.Dados = cs2 ? d : null; fpsCs2.Invalidate();
            if (!ocupado) perfilRodando = false;
            etapas.Passo = perfilRodando ? (antesOk ? 2 : 1) : est.Fase == "aguardando_reboot" ? (FaltaReiniciar() ? 3 : 4) : cs2 && est.JogoDepois.Count > 0 && est.JogoAntes.Count > 0 ? 5 : 0;
            int agora = PerfilAtual(); for (int i = 0; i < 3; i++) { string s = i == agora ? "EM USO" : agora < 0 && an != null && i == (an.Fraco ? 2 : 1) ? "SUGERIDO" : null; if (perfis[i].Selo != s) { perfis[i].Selo = s; perfis[i].Invalidate(); } }
            foreach (var b in new Control[] { btnAplicarPerfil, btnHeroi }) b.Enabled = !ocupado && an != null;
            btnJogar.Enabled = !ocupado;
            bool tem = cs2 && d != null && d.TemAntes; if (tinha != tem || tinhaD != (tem && d.TemDepois)) LayoutCs2();
        }

        // conferência (só --simular --captura --trocaperfil): passa pelos três perfis com medições de mentira, sem abrir o jogo
        void TestarPerfis(System.Text.StringBuilder rel)
        {
            int jogos = 0; Testes.Falso = q => { if (q == "jogo") { jogos++; return new Dictionary<string, double> { { "avg_fps", 100 }, { "one_pct_low_fps", 50 }, { "auto_cs2", 1 } }; } return new Dictionary<string, double> { { "l3_latency_ns", 10 } }; };
            foreach (int n in new[] { 2, 0, 0, 1 })
            {
                int antes = jogos; string passos = ""; bool foi = false;
                Invoke(new Action(() => { if (n == 0) { est.Fase = "aguardando_reboot"; est.JogoDepois = new Dictionary<string, double> { { "avg_fps", 150 } }; } EscolherPerfil(n); AplicarPerfil(); foi = ocupado; }));
                for (int i = 0; i < 1200 && ocupado; i++) { System.Threading.Thread.Sleep(100); string e = etapas.Passo.ToString(); if (!passos.EndsWith(e)) passos += e; }
                System.Threading.Thread.Sleep(400);
                Invoke(new Action(() => rel.AppendLine("perfil " + n + ": começou=" + foi + " leve=" + est.Ativos.Contains("cs2leve") + " res=" + est.Ativos.Contains("cs2res") + " emUso=" + PerfilAtual() + " ativos=" + est.Ativos.Count + " fase=" + est.Fase + " antes=" + est.JogoAntes.Count + " depois=" + est.JogoDepois.Count + " medições=" + (jogos - antes) + " etapas=" + passos + " | " + lblStatus.Text)));
            }
            Testes.Falso = null; File.WriteAllText(Path.Combine(captura, "perfis.txt"), rel.ToString(), System.Text.Encoding.UTF8);
        }

        // imagem pronta para colar no Discord, e uma cópia na Área de Trabalho
        void CopiarImagem()
        {
            var d = Dados(); if (d == null || !d.TemDepois) { Avisar("Ainda não há resultado para mostrar: falta o teste DEPOIS."); return; }
            string cpu = Regex.Replace(an.Cpu ?? "", @"\s+(\d+-Core\s+)?Processor\b|\(R\)|\(TM\)|\s+CPU\b", "").Replace("  ", " ").Trim();
            try
            {
                Image logo = null; try { using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) logo = new Bitmap(Image.FromStream(s)); } catch { }
                using (logo) using (var b = d.Imagem(string.Join("  ·  ", new[] { cpu, an.GpuNome, an.RamGB > 0 ? an.RamGB + " GB de RAM" : null }.Where(x => !string.IsNullOrEmpty(x) && x != "?")), logo, Versao))
                {
                    if (captura != null) { b.Save(Path.Combine(captura, "resultado.png")); return; }
                    string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OtimizadorGabriel_FPS.png"); bool copiou = true;
                    try { Clipboard.SetImage(b); } catch { copiou = false; } // outro programa pode estar segurando a área de transferência
                    b.Save(f, System.Drawing.Imaging.ImageFormat.Png);
                    Avisar((copiou ? "Imagem copiada: é só colar no Discord. " : "") + "Ela também está na Área de Trabalho, em OtimizadorGabriel_FPS.png.");
                }
            }
            catch (Exception e) { Core.Log("imagem do resultado: " + e.Message); Avisar("Não deu para criar a imagem: " + e.Message); }
        }
    }
}
