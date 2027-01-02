// O teste sem interferência: fecha os programas, trava o mouse e o teclado, reinicia sozinho e reabre tudo no fim. E as dicas que passam na tela enquanto isso.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace REIOtimizador
{
    public partial class Janela
    {
        bool derrubaChamada; // a pessoa aceitou fechar o programa que está com o microfone aberto

        // só no teste que começa pelo botão "Começar": quem liga um interruptor solto nas Opções avançadas não espera ver os programas fecharem
        bool Isolado(bool antes) { return !Core.Simular && captura == null && (antes ? noCiclo : Fundo.Limpo(est.SistemaAntes)); }

        // false = a pessoa desistiu
        bool PerguntarChamada()
        {
            derrubaChamada = false; if (Core.Simular || captura != null) return true;
            var l = Fundo.Abertos().Where(p => p.EmChamada && p.SoChamada).ToList(); if (l.Count == 0) return true;
            var q = MessageBox.Show(this, Fundo.Nomes(l) + (l.Count == 1 ? " está" : " estão") + " com o microfone aberto agora.\n\nSim: fecha e segue. Se for uma chamada, ela cai.\n\nNão: deixa aberto. O teste pode variar um pouco mais.\n\nCancelar: não começa agora.", "Você está em chamada?", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            derrubaChamada = q == DialogResult.Yes; return q != DialogResult.Cancel;
        }

        void FecharTudo(bool antes)
        {
            Medindo(antes ? "Preparando o PC" : "Preparando o segundo teste", 1); Status("Vendo o que está aberto…", -1); Fundo.ManterChamada = !(antes && derrubaChamada);
            var l = Fundo.Abertos(); var some = l.Where(p => p.Visivel && !p.Fica).ToList(); Func<bool> para = () => Testes.Cancelado || fechando;
            if (!antes && some.Count > 0) UI(NaFrente);
            // voltou do reinício: a pessoa pode já ter aberto algo e começado a usar
            if (!antes) for (int s = 15; s > 0 && some.Count > 0 && !para(); s--) { Status("Salve o que estiver fazendo: " + Fundo.Nomes(some) + (some.Count == 1 ? " fecha" : " fecham") + " em " + s + " s…", -1); Thread.Sleep(1000); }
            if (para()) return;
            var r = Fundo.Fechar(l, antes ? 60 : 20, t => Status(t, -1), para); if (para()) return;
            Feito(r.Fechados.Count == 0 ? "Nenhum programa atrapalhando" : Fundo.Nomes(r.Fechados) + (r.Fechados.Count == 1 ? " fechado" : " fechados"));
            // o que o app não fecha sozinho (terminal, máquina virtual, jogo, download): a pessoa tem um tempo para fechar
            for (int s = 20; antes && s > 0 && !para(); s--) { var a = r.Ficaram.Where(Fundo.Aberto).ToList(); if (a.Count == 0) break; Status((a.Count == 1 ? "Continua aberto: " : "Continuam abertos: ") + Fundo.Nomes(a) + ". Se puder, feche agora. O teste começa em " + s + " s…", -1); Thread.Sleep(1000); }
            if (!para()) Status("Esperando o PC ficar quieto…", -1);
        }

        // traz o app para a frente: a pessoa pode estar em outro programa quando algo importante vai acontecer
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h, bool inverte);
        void NaFrente() { if (Core.Simular || captura != null) return; if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; TopMost = true; TopMost = false; Activate(); FlashWindow(Handle, true); System.Media.SystemSounds.Exclamation.Play(); }

        // do clique até o resultado o app ocupa a tela inteira, e só sai da frente enquanto o jogo está voando: a pessoa não vê janela abrindo e fechando
        void Palco()
        {
            if (Core.Simular || captura != null || fechando || avancado) return; if (WindowState != FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
            // o Windows só dá a frente a quem já está nela: emprestando a vez da janela da frente, o app volta mesmo que outro programa tenha passado
            uint x, dela = GetWindowThreadProcessId(GetForegroundWindow(), out x), eu = GetCurrentThreadId(); bool junto = dela != 0 && dela != eu && AttachThreadInput(eu, dela, true);
            TopMost = true; TopMost = false; SetForegroundWindow(Handle); Activate(); if (junto) AttachThreadInput(eu, dela, false);
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool junta);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        void Travar()
        {
            var ch = Fundo.Abertos().Where(p => p.EmChamada).ToList(); if (ch.Count > 0) { Feito("Mouse e teclado livres por causa da chamada em " + Fundo.Nomes(ch)); return; } // travado, não daria para ficar no mudo nem desligar
            Trava.Ligar(() => UI(Cancelar), falta => UI(() => { nova.Segurar(falta); if (falta > 0) nova.Texto("rodaAvisoTexto", "Continue segurando Esc para cancelar: " + falta + "…"); else Aviso1(); }));
            avisoTrava = true; UI(Aviso1);
        }
        bool avisoTrava; void Aviso1() { if (!avisoTrava) return; nova.Texto("rodaAvisoTexto", "Mouse e teclado travados até o teste acabar. Para cancelar, segure Esc por 3 segundos."); nova.Segurar(0); nova.Ver("rodaAviso", true); nova.Ver("btnCancelarNovo", false); }
        void Destravar() { Trava.Soltar(); if (!avisoTrava) return; avisoTrava = false; UI(() => { nova.Ver("rodaAviso", false); MostrarCancelar(); }); }

        // uma linha com ✓ na tela de trabalho, a cada parte que termina
        void Feito(string t, bool certo = true) { UI(() => nova.Feito(t, certo)); }
        // a tela para de se mexer enquanto o app mede o processador e a placa, e mostra quantos segundos faltam
        bool calado; DateTime caladoEm; double silencio = 39;
        void Quieto(bool sim) { if (sim == calado) return; calado = sim; caladoEm = DateTime.Now; UI(() => { nova.Animacoes(mede: sim); MostrarTempo(); }); if (sim) Thread.Sleep(700); }

        void ReabrirProgramas()
        {
            if (Core.Simular || captura != null || !Fundo.TemParaReabrir) return;
            Status("Reabrindo os seus programas…", -1); var l = Fundo.Reabrir(); if (l.Count > 0) Feito(Fundo.Juntar(l, 4) + (l.Count == 1 ? " aberto" : " abertos") + " de novo");
        }

        // ------------------------------------------------------------ reinício sozinho
        const int ESPERA_REINICIO = 30; System.Windows.Forms.Timer contagem; int faltam;
        void ContarReinicio()
        {
            faltam = ESPERA_REINICIO; Conta(); if (Core.Simular || captura != null) return; NaFrente(); if (NaoReiniciaSozinho()) return;
            if (contagem == null) { contagem = new System.Windows.Forms.Timer { Interval = 1000 }; contagem.Tick += (s, e) => { if (nova.Pagina != "reiniciar" || avancado) { contagem.Stop(); return; } faltam--; Conta(); if (faltam <= 0) { contagem.Stop(); if (!NaoReiniciaSozinho()) Reiniciar(false); } }; }
            contagem.Stop(); contagem.Start();
        }
        // reiniciar encerra sem perguntar o que o app não fecha sozinho (terminal, máquina virtual, render, jogo, download, chamada): aí quem decide a hora é a pessoa
        bool NaoReiniciaSozinho()
        {
            var l = Fundo.Abertos().Where(p => (p.Fica && p.Visivel) || p.EmChamada).ToList(); if (l.Count == 0) return false;
            Core.Log("reinício: esperando a pessoa por causa de " + Fundo.Nomes(l)); nova.Texto("reiniciaConta", Fundo.Nomes(l) + (l.Count == 1 ? " continua aberto" : " continuam abertos") + ". Termine lá e clique em Reiniciar agora."); nova.Texto("reiniciaNumero", "–"); nova.Texto("reiniciaUnidade", "esperando você"); nova.Arco2(0); return true;
        }
        void Conta() { nova.Texto("reiniciaConta", faltam > 0 ? "O PC reinicia sozinho quando a contagem acabar." : "Reiniciando…"); nova.Texto("reiniciaNumero", Math.Max(0, faltam).ToString()); nova.Texto("reiniciaUnidade", faltam == 1 ? "segundo" : "segundos"); nova.Arco2((double)faltam / ESPERA_REINICIO); }
        void Adiar()
        {
            if (contagem != null) contagem.Stop(); nova.Ir("inicio"); AtualizarVisual();
            Avisar("Certo. Reinicie quando puder: o app abre sozinho e faz o segundo teste."); new Thread(() => { try { Fundo.Reabrir(); } catch (Exception e) { Core.Log("reabrir: " + e.Message); } }) { IsBackground = true }.Start();
        }

        // ------------------------------------------------------------ dicas
        // regras do jogo conferidas em 12/2026 (bomba 40 s, desarme 10 s ou 5 s com kit, telemetria no menu Jogo)
        static readonly string[][] DICAS_CS2 =
        {
            new[] { "Dica de CS2", "Andando para um lado, aperte a tecla do lado oposto antes de atirar. Você para na hora, e o tiro sai reto." },
            new[] { "Dica de CS2", "Sem kit, desarmar leva 10 segundos. Com kit, 5. A bomba explode 40 segundos depois do plante." },
            new[] { "Dica de CS2", "Mantenha a mira na altura da cabeça enquanto anda. Quando alguém aparecer, é só ajustar para o lado." },
            new[] { "Dica de CS2", "Segurando Shift, seus passos não fazem barulho." },
            new[] { "Dica de CS2", "A AK-47 mata com um tiro na cabeça mesmo com capacete. A M4 precisa de mais um." },
            new[] { "Dica de CS2", "Smoke apaga molotov. Vale guardar uma para sair de um canto pegando fogo." },
            new[] { "Dica de CS2", "Granada explosiva abre um buraco na smoke por um instante. Dá tempo de ver quem está do outro lado." },
            new[] { "Dica de CS2", "Comprou errado? No tempo de compra dá para devolver a arma no mesmo menu." },
            new[] { "Dica de CS2", "Quer ver o FPS dentro do jogo? Configurações, Jogo, Telemetria." },
            new[] { "Dica de CS2", "Teclado com Snap Tap ou SOCD? Desligue: os servidores da Valve podem tirar você da partida." },
            new[] { "Dica de CS2", "Vai levar uma flash? Vire de costas: a cegueira passa bem mais rápido." },
        };
        static readonly string[][] DICAS_FPS =
        {
            new[] { "Sobre o seu FPS", "O 1% low mostra as piores quedas. Quando ele sobe, o jogo fica mais liso, mesmo com o FPS médio igual." },
            new[] { "Sobre o seu FPS", "A 144 FPS, cada quadro fica 6,9 milésimos de segundo na tela. A 60, são 16,7." },
            // medido em 02/01/2027, Ryzen 7 5700X, mouse simulado: 1000 Hz 606 FPS, 2000 Hz 596, 8000 Hz 559
            new[] { "Sobre o seu FPS", "Mouse a 8000 Hz dá trabalho ao processador: num Ryzen 7 5700X, o CS2 perdeu 8% de FPS contra 1000 Hz." },
            new[] { "Sobre o teste", "O caminho é o mesmo antes e depois. Assim a diferença vem dos ajustes, e não da partida." },
            new[] { "Sobre o teste", "Os programas fecham para os dois testes serem iguais. No fim, o app abre de novo o que fechou." },
            new[] { "Sobre os ajustes", "Antes de mudar qualquer valor, o app guarda o original. Um clique em Voltar ao original devolve tudo." },
            new[] { "Sobre os ajustes", "Se o segundo teste sair pior, o app procura qual ajuste causou isso e desliga só ele." },
        };
        string[][] Dicas() { if (!temCs2) return DICAS_FPS; var l = new List<string[]>(); for (int i = 0; i < DICAS_CS2.Length; i++) { l.Add(DICAS_CS2[i]); if (i < DICAS_FPS.Length) l.Add(DICAS_FPS[i]); } return l.ToArray(); }
    }
}
