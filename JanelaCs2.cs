// O que é próprio do CS2: abrir o jogo, juntar a intensidade com a imagem escolhida, os números de antes e depois e a imagem do resultado.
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

        // pela Steam e pelo Explorer: o jogo abre sem administrador, com as opções de inicialização da pessoa
        void JogarCs2()
        {
            if (ocupado) { Avisar("Ainda não: o app está no meio de uma tarefa. Espere terminar para jogar."); return; }
            if (Core.Simular) { Avisar("[simulação] abriria o CS2 pela Steam."); return; }
            try { Process.Start("explorer.exe", "\"steam://rungameid/730\""); Status("Abrindo o CS2 pela Steam…", -2); WindowState = FormWindowState.Minimized; }
            catch (Exception e) { Core.Log("abrir o CS2: " + e.Message); Avisar("Não deu para abrir o CS2. Abra pela Steam: as otimizações valem do mesmo jeito."); }
        }

        // a intensidade escolhida e a imagem do CS2. O que é da escolha anterior e não faz parte da nova sai, com a pessoa sabendo
        void AplicarNivel(int n, int imagem, string f10)
        {
            if (!pronto || ocupado) return; int era = NivelAtual();
            var quer = IMAGEM_CS2.Take(imagem).ToList(); // 0 = nenhuma, 1 = imagem leve, 2 = imagem leve e resolução
            var lista = Catalogo.DoNivel(itens, n).Where(i => !IMAGEM_CS2.Contains(i.Id)).ToList();
            lista.AddRange(itens.Where(i => quer.Contains(i.Id) && i.Motivo == null && !Piora.Tem(i.Id))); // o que piorou neste PC só volta pelo cartão
            if (f10 != null) { var j = itens.FirstOrDefault(i => i.Id == "jogo" && i.Motivo == null); if (j != null) lista.Add(j); }
            var tirar = itens.Where(i => IMAGEM_CS2.Contains(i.Id) && !quer.Contains(i.Id) && est.Ativos.Contains(i.Id)).ToList();
            var sobra = era > n ? Catalogo.DoNivel(itens, 3).Where(i => est.Ativos.Contains(i.Id) && !IMAGEM_CS2.Contains(i.Id) && !lista.Contains(i)).ToList() : new List<Item>();
            if (sobra.Count > 0)
            {
                var q = MessageBox.Show(this, (sobra.Count == 1 ? "1 ajuste que está ligado não faz parte de \"" : sobra.Count + " ajustes que estão ligados não fazem parte de \"") + NIVEIS[n] + "\".\n\nSim: " + (sobra.Count == 1 ? "desliga esse ajuste, volta ao valor original" : "desliga esses " + sobra.Count + ", volta cada um ao original") + " e mede de novo depois de reiniciar.\n\nNão: tudo o que já está ligado continua.\n\nCancelar: não muda nada.", "Desligar o que fica de fora?", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (q == DialogResult.Cancel) return; if (q == DialogResult.Yes) tirar.AddRange(sobra);
            }
            if (tirar.Count > 0 && f10 == null && !TemPrimeiro()) txtJogo.Text = modoTeste == "cs2" && temCs2 ? Cs2Bench.Exe() ?? "" : ""; // o ciclo recomeça do zero, com a escolha de agora
            noCiclo = true; AtivarVarios(lista, NIVEIS[n], f10, tirar); if (!ocupado) noCiclo = false; // não chegou a começar
        }

        // Imagem mais bonita ou menos ajustes dão menos FPS de propósito. Por isso saem ANTES do teste, e a comparação guardada também:
        // senão o DEPOIS acusaria piora e o app procuraria um culpado que não existe. Devolve o que não voltou, em palavras
        // Existindo o teste de quando nada do app estava ligado, é com ele que a escolha nova se compara
        bool TemPrimeiro()
        {
            DateTime q; return (est.SistemaPrimeiro.Count > 0 || est.JogoPrimeiro.Count > 0) && (est.PrimeiroPc == null || est.PrimeiroPc == PcAgora()) && DateTime.TryParse(est.PrimeiroData, out q) && (DateTime.Now - q).TotalDays <= 14 && (est.JogoPrimeiro.Count == 0 || (est.PrimeiroJogo != null && File.Exists(est.PrimeiroJogo)));
        }
        string Tirar(List<Item> tirar)
        {
            string preso = ""; bool volta = !Core.Simular && TemPrimeiro();
            est.SistemaDepois = new Dictionary<string, double>(); est.JogoDepois = new Dictionary<string, double>();
            est.SistemaAntes = volta ? est.SistemaPrimeiro : new Dictionary<string, double>(); est.JogoAntes = volta ? est.JogoPrimeiro : new Dictionary<string, double>(); est.Data = est.AntesQuando = volta ? est.PrimeiroData : null; if (volta) { est.JogoTeste = est.PrimeiroJogo; est.AntesPc = est.PrimeiroPc; }
            if (est.Fase == "aguardando_reboot") EncerrarCiclo(); est.Fase = "inicio"; Core.SalvarEstado(est); if (volta) { antesOk = true; Mudou(); }
            if (!Core.Simular && tirar.Any(t => t.Reboot)) MarcarReinicio();
            foreach (var t in tirar) { if (fechando) return preso; Status("Desligando: " + t.Titulo, -1); Core.Log("> Desfazer: " + t.Titulo + " (fora da escolha nova)"); if (!Otim.Desativar(t)) preso += " \"" + t.Titulo + "\" não voltou por inteiro. " + Porque(); }
            if (tirar.Any(t => t.Id.StartsWith("afterburner"))) Afterburner.Concluir();
            UI(MostrarResultados); return preso;
        }

        // ---------------------------------------------------------------- números
        DadosFps Dados()
        {
            if (est == null || est.JogoAntes == null || est.JogoAntes.Count == 0) return null;
            var a = est.JogoAntes; var d = est.JogoDepois ?? new Dictionary<string, double>(); Cs2Bench.MesmaCena(ref a, ref d);
            var r = new DadosFps { FpsA = Num(a, "avg_fps"), LowA = Num(a, "one_pct_low_fps"), Low01A = Num(a, "point_one_pct_low_fps"), LentoA = Num(a, "p99_frametime_ms"), VooA = Cs2Bench.Voo(a), Jogo = Cs2Bench.EhCs2(est.JogoTeste) ? "CS2" : Path.GetFileNameWithoutExtension(est.JogoTeste ?? "jogo"), Data = DataCurta(est.Data) };
            if (r.Data == "") r.Data = DataCurta(est.AntesQuando); if (d.Count == 0) return r;
            // medido de dois jeitos diferentes: mostrar um ganho seria inventar
            if (!Num(a, "auto_cs2").Equals(Num(d, "auto_cs2"))) { r.Nota = "ANTES e DEPOIS foram medidos de jeitos diferentes: não dá para comparar"; return r; }
            if (Bateria2()) { r.Nota = "Um teste foi na bateria e o outro na tomada: não dá para comparar"; return r; }
            r.FpsD = Num(d, "avg_fps"); r.LowD = Num(d, "one_pct_low_fps"); r.Low01D = Num(d, "point_one_pct_low_fps"); r.LentoD = Num(d, "p99_frametime_ms"); r.VooD = Cs2Bench.Voo(d);
            r.GanhoFps = Ganho(r.FpsA, r.FpsD, true, Ruido(a, d, "avg_fps")); r.GanhoLow = Ganho(r.LowA, r.LowD, true, Ruido(a, d, "one_pct_low_fps")); r.GanhoLow01 = Ganho(r.Low01A, r.Low01D, true, Ruido(a, d, "point_one_pct_low_fps")); r.GanhoLento = Ganho(r.LentoA, r.LentoD, false, Ruido(a, d, "p99_frametime_ms"));
            r.Nota = Ressalvas().FirstOrDefault(); return r;
        }

        // conferência (só --simular --captura --trocaperfil): passa por intensidades e imagens com medições de mentira, sem abrir o jogo
        void TestarNiveis(System.Text.StringBuilder rel)
        {
            int jogos = 0; Testes.Falso = q => { System.Threading.Thread.Sleep(300); if (q == "jogo") { jogos++; return new Dictionary<string, double> { { "avg_fps", 100 }, { "one_pct_low_fps", 50 }, { "auto_cs2", 1 } }; } return new Dictionary<string, double> { { "l3_latency_ns", 10 } }; };
            foreach (var t in new[] { new[] { 2, 2 }, new[] { 2, 0 }, new[] { 0, 0 }, new[] { 3, 1 }, new[] { 1, 1 } })
            {
                int antes = jogos; string passos = ""; bool foi = false;
                Invoke(new Action(() =>
                {
                    if (t[1] == 0) { est.Fase = "aguardando_reboot"; est.JogoDepois = new Dictionary<string, double> { { "avg_fps", 150 } }; }
                    Comando("nivel"); Comando("nivel:" + t[0]); Comando("continuar"); Comando("imagem:" + t[1]); Comando("continuar"); Comando("comecar"); foi = ocupado;
                }));
                for (int i = 0; i < 1200 && ocupado; i++) { System.Threading.Thread.Sleep(60); string e = ""; Invoke(new Action(() => e = nova.Pagina + " " + nova.Achar<System.Windows.Controls.TextBlock>("contaPassos").Text + " " + nova.Achar<System.Windows.Controls.TextBlock>("rodaTitulo").Text)); if (!passos.EndsWith(e)) passos += "\r\n      " + e; }
                System.Threading.Thread.Sleep(500);
                Invoke(new Action(() => rel.AppendLine("nível " + t[0] + " imagem " + t[1] + ": começou=" + foi + " leve=" + est.Ativos.Contains("cs2leve") + " res=" + est.Ativos.Contains("cs2res") + " emUso=" + NivelAtual() + "/" + ImagemAtual() + " ativos=" + est.Ativos.Count + " fase=" + est.Fase + " antes=" + est.JogoAntes.Count + " depois=" + est.JogoDepois.Count + " medições=" + (jogos - antes) + " página=" + nova.Pagina + " | " + lblStatus.Text + passos)));
            }
            Testes.Falso = null; File.WriteAllText(Path.Combine(captura, "perfis.txt"), rel.ToString(), System.Text.Encoding.UTF8);
        }

        // imagem pronta para colar no Discord, e uma cópia na Área de Trabalho
        void CopiarImagem()
        {
            var d = Dados(); if (d == null || !d.TemDepois) { Avisar("Ainda não há resultado para mostrar: falta o teste DEPOIS."); return; }
            try
            {
                var png = nova.Cartao(d, string.Join("  ·  ", new[] { CpuCurta(an.Cpu), an.GpuNome, an.RamGB > 0 ? an.RamGB + " GB de RAM" : null }.Where(x => !string.IsNullOrEmpty(x) && x != "?")), Versao);
                if (captura != null) { File.WriteAllBytes(Path.Combine(captura, "resultado.png"), png); return; }
                string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OtimizadorGabriel_FPS.png"); bool copiou = true;
                using (var m = new MemoryStream(png)) using (var b = Image.FromStream(m)) try { Clipboard.SetImage(b); } catch { copiou = false; } // outro programa pode estar segurando a área de transferência
                File.WriteAllBytes(f, png);
                Avisar((copiou ? "Imagem copiada: é só colar no Discord. Ela também está" : "A imagem está") + " na Área de Trabalho, em OtimizadorGabriel_FPS.png.");
            }
            catch (Exception e) { Core.Log("imagem do resultado: " + e.Message); Avisar("Não deu para criar a imagem: " + e.Message); }
        }
    }
}
