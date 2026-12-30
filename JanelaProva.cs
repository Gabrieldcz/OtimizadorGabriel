using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace REIOtimizador
{
    // "Testar neste PC" (uma opção) e "Ajuste fino deste PC" (todas as que dá): liga e desliga com o CS2 aberto, mede intercalado e fica só com o que ajudou aqui
    public partial class Janela
    {
        // só o que vale na hora, com o jogo aberto, e não troca arquivo dele. Do que tem mais chance de mexer no FPS para o que tem menos
        static readonly string[] TESTAVEIS = { "cs2nucleos", "freiofundo", "energia", "prioridade", "modoenergia", "medirjogo" };
        bool Testavel(Item it) { return TESTAVEIS.Contains(it.Id) && it.Motivo == null && !it.Reboot && temCs2; }
        bool temCs2;
        // o teste liga e desliga de verdade: por cima de um valor que a pessoa escolheu depois, ele se perderia
        static bool MudadaPelaPessoa(string id) { return Core.Backup.ToList().Any(m => m.DaPessoa && (m.Item == id || (m.Tambem != null && m.Tambem.Contains(id)))); }
        const double MIN_ITEM = 4.5, MIN_ABRIR = 3.5; // minutos por opção e por abertura do jogo

        void TestarCartao(CartaoOtim c)
        {
            if (ocupado || an == null || est == null) return; var it = c.It;
            if (MudadaPelaPessoa(it.Id)) { Avisar("Você mudou parte de \"" + it.Titulo + "\" fora do app. Para não perder a sua escolha, o app não testa essa opção. Se quiser testar, desligue e ligue de novo no cartão."); return; }
            if (Core.Simular) { Avisar("[simulação] testaria \"" + it.Titulo + "\" no CS2."); return; }
            var r = MessageBox.Show(this, "O app abre o CS2 sozinho num mapa com bots e mede a opção \"" + it.Titulo + "\" ligada e desligada, alternando 8 vezes.\n\nSim: teste completo, com o jogo aberto duas vezes (uns " + (int)Math.Ceiling(2 * (MIN_ITEM + MIN_ABRIR)) + " minutos). Só ele pode dizer \"ajuda\".\nNão: teste rápido, com o jogo aberto uma vez só (uns " + (int)Math.Ceiling(MIN_ITEM + MIN_ABRIR) + " minutos).\n\nNão use o PC enquanto isso. No fim, a opção fica do jeito que está agora. O app só desliga se ela atrapalhar no teste completo.",
                "Testar neste PC", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r != DialogResult.Cancel) Rodar("Testando \"" + it.Titulo + "\" neste PC…", () => Provar(new List<Item> { it }, r == DialogResult.Yes, false), false, true);
        }

        void AjusteFino()
        {
            if (ocupado || an == null || est == null) return; var l = TESTAVEIS.Select(id => itens.FirstOrDefault(i => i.Id == id)).Where(i => i != null && Testavel(i) && !Piora.Tem(i.Id) && !MudadaPelaPessoa(i.Id)).ToList();
            if (l.Count == 0) { Avisar(temCs2 ? "Nenhuma opção para testar neste PC." : "O ajuste fino usa o CS2, que não está neste PC."); return; }
            if (Core.Simular) { Avisar("[simulação] testaria no CS2: " + string.Join(", ", l.Select(i => i.Titulo)) + "."); return; }
            int completo = (int)Math.Ceiling(l.Count * MIN_ITEM + MIN_ABRIR + 2 * MIN_ITEM + MIN_ABRIR), rapido = (int)Math.Ceiling(Math.Min(2, l.Count) * MIN_ITEM + MIN_ABRIR);
            var r = MessageBox.Show(this, "O mesmo ajuste pode ajudar um PC e atrapalhar outro. Aqui o app abre o CS2 sozinho, liga e desliga " + (l.Count == 1 ? "1 opção" : l.Count + " opções, uma por vez,") + " e fica com o que ajudou neste PC:\n\n" + string.Join("\n", l.Select(i => "• " + i.Titulo)) + "\n\nSim: completo, uns " + completo + " minutos. O que ajudar ou atrapalhar é conferido de novo com o jogo reaberto, e só aí o app muda alguma coisa.\nNão: rápido, uns " + rapido + " minutos" + (l.Count > 2 ? ", só as duas primeiras" : "") + ". Mostra o resultado e não muda nada.\n\nNão use o PC enquanto isso.",
                "Ajuste fino deste PC", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return; bool todos = r == DialogResult.Yes;
            Rodar("Ajuste fino deste PC…", () => Provar(todos ? l : l.Take(2).ToList(), todos, true), false, true);
        }

        string NaoPodeProvar()
        {
            if (Process.GetProcessesByName("cs2").Length > 0) return "O CS2 está aberto. Feche o jogo e tente de novo.";
            if (Jogos.NaBateria()) return "Ligue o notebook na tomada: na bateria o teste sai errado.";
            if (Calma.TelaCheia()) return "Tem um jogo ou vídeo em tela cheia. Feche e tente de novo.";
            return null;
        }

        // mudar = liga o que ajudou e desliga o que atrapalhou (no cartão, só desliga). Só com o teste completo
        string Provar(List<Item> lista, bool completo, bool mudar)
        {
            string porque = NaoPodeProvar(); if (porque != null) return porque;
            UI(() => PodeCancelar(true));
            var era = lista.ToDictionary(i => i.Id, i => est.Ativos.Contains(i.Id)); Dictionary<string, Prova.Laudo> um, dois = null;
            try
            {
                um = ProvarNoCs2(lista, completo ? "primeira passada" : "teste rápido");
                if (completo && !Testes.Cancelado) { var de = lista.Where(i => um.ContainsKey(i.Id) && (um[i.Id].Resultado == Prova.R.Ajuda || um[i.Id].Resultado == Prova.R.Atrapalha)).ToList(); if (de.Count > 0) dois = ProvarNoCs2(de, "conferindo com o jogo reaberto"); }
            }
            finally { Aviso(""); Medindo(null); }
            abrirFim = um.Count > 0 ? "texto" : null; var frases = new List<string>(); var mudadas = new List<string>(); int ajudou = 0, mexeu = 0;
            // fora o que o resultado mandou mudar, tudo tem que estar como a pessoa deixou. Vale também para o teste cancelado
            Action conferir = () =>
            {
                var trocadas = lista.Where(i => !mudadas.Contains(i.Id) && est.Ativos.Contains(i.Id) != era[i.Id]).ToList(); if (trocadas.Count == 0) return;
                mexeu++; frases.Add("Atenção: " + string.Join(", ", trocadas.Select(i => "a opção \"" + i.Titulo + "\" ficou " + (era[i.Id] ? "desligada" : "ligada"))) + (trocadas.Count == 1 ? " e não voltou ao que era" : " e não voltaram ao que eram") + ". Mude no cartão."); Core.Log("prova: " + frases[frases.Count - 1]);
            };
            if (um.Count == 0)
            {
                conferir(); if (mexeu > 0) UI(AtualizarTela); string fora = mexeu > 0 ? frases[0] : "";
                return Testes.Cancelado ? "Teste cancelado. " + (fora == "" ? "As opções ficaram como estavam." : fora) : ("Não deu para testar no CS2. O motivo está em \"O que o app fez\". " + fora).Trim();
            }
            foreach (var it in lista.Where(i => um.ContainsKey(i.Id)))
            {
                var l = um[it.Id]; Prova.Laudo b; bool conf = dois != null && dois.TryGetValue(it.Id, out b); b = conf ? dois[it.Id] : null;
                var fim = l; if (conf) fim = Prova.Confirmar(l, b);
                string f = Prova.Frase("\"" + it.Titulo + "\"", fim, conf);
                if (completo && Testes.Cancelado && !conf && l.Resultado != Prova.R.Igual) f += " Cancelado antes de conferir: nada mudou.";
                if (conf && fim.Resultado == Prova.R.Atrapalha)
                {
                    Piora.Marcar(it.Id, fim.PorQueda == null ? "no teste do CS2 neste PC o FPS ficou " + Math.Abs(fim.Ganho).ToString("0.0") + "% menor" : "no teste do CS2 neste PC as quedas pioraram: " + fim.PorQueda + " " + Math.Abs(fim.Caiu).ToString("0.0") + "% menor"); mudadas.Add(it.Id);
                    if (era[it.Id]) { Core.Log("> Desligar: " + it.Titulo + " (atrapalha neste PC)"); f += Otim.Desativar(it) ? " Desliguei." : " Tentei desligar, mas parte não voltou."; mexeu++; }
                }
                else if (conf && fim.Resultado == Prova.R.Ajuda)
                {
                    ajudou++; if (est.Piorou != null && est.Piorou.Remove(it.Id)) Core.SalvarEstado(est);
                    if (!era[it.Id]) { if (!mudar) f += " Vale a pena ligar."; else { Core.Log("> Ativar: " + it.Titulo + " (ajuda neste PC)"); f += Otim.Ativar(it) ? " Liguei." : " Tentei ligar, mas não deu."; mexeu++; mudadas.Add(it.Id); } }
                }
                Core.Log("prova: " + f); frases.Add(f);
            }
            conferir();
            if (mexeu > 0) Desfez(); UI(AtualizarTela);
            return (lista.Count > 1 ? "Testei " + frases.Count + (completo ? " ajustes, " + ajudou + (ajudou == 1 ? " ajudou" : " ajudaram") + " neste PC.\n" : " ajustes, só uma vez cada um.\n") : "") + string.Join("\n", frases);
        }

        // o ajustador olha o jogo a cada poucos segundos: espera ele pegar a mudança antes de medir
        static bool Assentar() { for (int i = 0; i < 8 && !Testes.Cancelado; i++) System.Threading.Thread.Sleep(1000); return true; }
        // uma abertura do jogo: aquece, joga fora as duas primeiras medições e compara cada opção. No fim de cada uma, ela volta ao que era
        Dictionary<string, Prova.Laudo> ProvarNoCs2(List<Item> lista, string rotulo)
        {
            var r = new Dictionary<string, Prova.Laudo>(); Medindo("Testando no CS2", (int)Math.Ceiling(lista.Count * MIN_ITEM + MIN_ABRIR));
            Calma.Esperar(double.NaN, 180, true, e => Status(rotulo + " — " + e, -1), () => Testes.Cancelado); if (Testes.Cancelado) return r;
            var s = new Cs2Bench.Sessao(); Func<bool> parar = () => Testes.Cancelado || fechando || Process.GetProcessesByName("cs2").Length == 0;
            try
            {
                if (!s.Abrir(rotulo, "TESTE NO CS2 (" + rotulo + "). Não mexa no PC até o jogo fechar sozinho. Se a Steam perguntar sobre as opções de inicialização, confirme.", e => Status(e, -1), Aviso)) return r;
                Func<string, Prova.Medida> medir = nome =>
                {
                    var m = new Prova.Medida(); var fundo = new Prova.Fundo("cs2"); var d = s.Trecho("prova", 20); fundo.Fim(m);
                    if (d == null || parar()) { m.Valeu = false; return m; }
                    m.Fps = Core.D(d, "avg_fps"); m.Low = Core.D(d, "one_pct_low_fps"); m.Low01 = Core.D(d, "point_one_pct_low_fps");
                    Core.Log("prova: " + nome + " | " + m.Fps.ToString("F1") + " FPS, 1% low " + m.Low.ToString("F1") + ", outros programas " + m.Fundo.ToString("F0") + "% de um núcleo (" + m.Quem + ")"); return m;
                };
                Status(rotulo + " — aquecendo (duas medições que não contam)…", -1); s.Congelar(); medir("aquecendo"); medir("aquecendo");
                foreach (var x in lista)
                {
                    if (parar()) break; var it = x; bool era = est.Ativos.Contains(it.Id); string marca; if (est.Piorou == null || !est.Piorou.TryGetValue(it.Id, out marca)) marca = null; if (!Prova.Anotar(it.Id, era, marca)) { Core.Log("prova: não deu para anotar o que estou testando (disco cheio?), então não mexo em nada"); break; } Prova.Laudo l; // sem a anotação, o PC desligado no meio ficaria com a opção trocada
                    try
                    {
                        l = Prova.Medir(new Prova.Candidato { Id = it.Id, Nome = "\"" + it.Titulo + "\"", ComNoFim = era, Com = () => est.Ativos.Contains(it.Id) || Otim.Ativar(it) && Assentar(), Sem = () => !est.Ativos.Contains(it.Id) || Otim.Desativar(it) && Assentar() },
                            () => medir(it.Titulo + (est.Ativos.Contains(it.Id) ? ": ligada" : ": desligada")), parar, e => Status(rotulo + " — " + e, -1));
                    }
                    finally { if (marca != null) { est.Piorou[it.Id] = marca; Core.SalvarEstado(est); } if (est.Ativos.Contains(it.Id) == era) Prova.Limpar(); } // só o teste completo tira a marca de "não ajudou neste PC"
                    if (l == null) { Core.Log("prova: \"" + it.Titulo + "\" sem resultado (cancelado, jogo fechado ou opção que não trocou)"); continue; }
                    Core.Log("prova: " + Prova.Frase(it.Titulo, l, false) + " [" + l.Pares + " pares, erro " + l.Erro.ToString("0.0") + "%]"); r[it.Id] = l;
                }
            }
            catch (Exception e) { Core.Log("prova: " + e.Message); }
            finally { s.Dispose(); }
            return r;
        }
    }
}
