// Catálogo de otimizações: o que cada botão faz, em que categoria fica e quando não se aplica ao PC.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Catalogo
    {
        public const string ENE = "Energia & CPU", GPU = "GPU & Jogos", RED = "Rede", PER = "Periféricos", INT = "Interface", SIS = "Sistema", PRIV = "Privacidade", LIMP = "Limpeza";
        public static readonly string[] Ordem = { ENE, GPU, RED, PER, INT, SIS, PRIV, LIMP };

        static List<Item> lista;

        // anti-cheats que pedem a Integridade de Memória. O Vanguard pode estar no modo que só carrega junto com o jogo: a pasta dele também conta
        internal static bool AnticheatVbs() { return ServicoExiste("vgk") || ServicoExiste("FACEIT") || ServicoExiste("FACEITService") || System.IO.File.Exists(System.IO.Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files", @"Riot Vanguard\vgc.exe")); }
        const string HOME = " No Windows Home a Microsoft não garante que esta regra valha.";
        static bool WindowsHome() { return (Convert.ToString(Ler(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID")) ?? "").StartsWith("Core", StringComparison.OrdinalIgnoreCase); }
        static bool HelloProtegido()
        {
            foreach (var n in new[] { "SecureBiometrics", "WindowsHello" })
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\" + n)) if (k != null && Convert.ToString(k.GetValue("Enabled")) == "1") return true;
            return false;
        }
        static bool ServicoExiste(string nome) { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + nome)) return k != null; }
        static bool Insider() { try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\WindowsSelfHost\Applicability")) return k != null && !string.IsNullOrEmpty(k.GetValue("BranchName") as string); } catch { return false; } }
        // Intel 12ª geração em diante e Core Ultra (núcleos P e E)
        public static bool IntelHibrido(Analise an) { // i3-12100/13100/14100 e i5-12400/12500/12600 sem K só têm núcleos P
            if (System.Text.RegularExpressions.Regex.IsMatch(an.Cpu ?? "", @"(?i)i3-1[2-4][13]\d0|i5-12[4-6]\d0(?!H|K)")) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(an.Cpu ?? "", @"(?i)Intel.*(i[3579]-1[2-4]\d{2,3}|Core\(TM\) Ultra|Core Ultra|Core\(TM\) [3579] \d{3})"); }
        // a busca acha o cartão pelo nome do jogo, sem o cartão precisar listar todos
        public static readonly Dictionary<string, string> NaBusca = new Dictionary<string, string> { { "cs2res", "1280x960" },
            { "configjogos", "Path of Exile 1 e 2, Roblox, LoL, Fortnite (modo Desempenho), Apex, Dota 2, Rainbow Six, Rust, Assetto Corsa, BeamNG.drive, Farming Simulator 22 e 25, Project Zomboid, Assassin's Creed Odyssey e Valhalla, Skyrim SE, Fallout 4, MTA San Andreas, Valheim, Cyberpunk 2077, Minecraft, Rocket League, Red Dead 2, Euro Truck 2, American Truck, EA FC, Forza Horizon 6, War Thunder, Deadlock e Left 4 Dead 2" },
            { "fpslivre", "Roblox (60 → 240), Path of Exile 1 e 2, World of Warcraft (WoW), SA-MP (50 → 90), MTA, Rust, Assetto Corsa, BeamNG.drive, Farming Simulator, Project Zomboid, Assassin's Creed, Far Cry 5, Valheim, Cyberpunk 2077, Minecraft, LoL, CS2, Dota 2, Rainbow Six, Apex, GTA V, Deadlock, Rocket League (o limite de FPS dele se tira no menu Vídeo do jogo), Euro Truck, EA FC, Forza Horizon 6, War Thunder, Red Dead 2, The Witcher 3, Black Ops 3, Left 4 Dead 2, BlueStacks, Free Fire, Dead by Daylight, Black Flag Resynced" }
        };
        static void Add(string id, string titulo, string descricao, string origem, bool reboot, string motivo, Action<string> f, bool? marcado = null, string categoria = SIS)
        {
            lista.Add(new Item { Id = id, Titulo = titulo, Descricao = descricao, Origem = origem, Reboot = reboot, Motivo = motivo, Marcado = marcado, Categoria = categoria, Acao = categoria == LIMP, Aplicar = () => f(id) });
        }

        // o Edge novo (Chromium) não vem no Windows 10 LTSC 2019 e pode ter sido removido: sem ele, as políticas do Edge não fazem nada
        static string EdgeFalta()
        {
            foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramFiles") })
                if (!string.IsNullOrEmpty(pf) && System.IO.File.Exists(System.IO.Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"))) return null;
            return "o Edge não está instalado neste PC";
        }

        // número do build do Windows (22000 ou mais = Windows 11); 0 se não deu para ler
        public static int Build()
        {
            if (Core.Simular && Analisador.PcTeste == "fracowin10") return 19045; // autoteste do Windows 10 22H2
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) { int b; return k != null && int.TryParse(Convert.ToString(k.GetValue("CurrentBuildNumber")), out b) ? b : 0; } }
            catch { return 0; }
        }
        static object Ler(RegistryKey raiz, string path, string nome)
        {
            try { using (var k = raiz.OpenSubKey(path)) return k == null ? null : k.GetValue(nome); } catch { return null; }
        }

        public static List<Item> Montar(Analise an)
        {
            lista = new List<Item>();
            bool precisaHyper = an.Wsl || an.Docker || an.HyperV || an.Vmp || an.Sandbox || (an.Notebook && HelloProtegido()); // rosto e digital de notebook novo ficam dentro dessa virtualização
            int build = Build();
            string hpet = Core.BcdGet("useplatformclock");
            int aderencia; int.TryParse(Convert.ToString(Ler(Registry.CurrentUser, @"Control Panel\Accessibility\StickyKeys", "Flags")), out aderencia);
            object ultimoAcesso = Ler(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate");
            bool ultimoDesligado = ultimoAcesso is int && (((int)ultimoAcesso) & 1) == 1;

            // ---- Energia & CPU ----
            // o chipset vem antes do plano de energia: o instalador da AMD pode trocar o plano ativo
            Add("chipsetamd", "AMD: chipset mais novo", "Para processador Ryzen: baixa do site da AMD o Chipset Software mais novo (plano de energia e drivers do processador, inclusive o do 3D V-Cache dos X3D), confere a assinatura e instala sozinho.", "Claude", true,
                !System.Text.RegularExpressions.Regex.IsMatch(an.Cpu ?? "", @"(?i)Ryzen|Threadripper|Athlon (Silver|Gold|\d{3,4}G)") ? "só para processador AMD Ryzen (FX, A-series e Athlon antigos não usam este pacote)" : null, id => ChipsetAmd.Atualizar(id, an), null, ENE);
            Add("energia", "Plano de energia máximo", "Cria e ativa um plano próprio: processador no desempenho máximo, " +
                (an.Notebook ? "USB e Wi-Fi sem economia na tomada (na bateria, continuam economizando; os núcleos ficam com o Windows). " :
                 Otim.X3dDuplo(an.Cpu) ? "PCIe e USB sem economia (no X3D de dois CCDs, os núcleos ficam com o driver da AMD). " :
                 "núcleos sem estacionar, " + (System.Text.RegularExpressions.Regex.IsMatch(an.GpuNome ?? "", @"(?i)\bArc\b.*\b[AB]\d{3}") ? "USB sem economia (PCIe fica como a Intel pede para a Arc). " : "PCIe e USB sem economia. ")) +
                "Se outro programa trocar o plano por um mais lento, o do app volta durante o jogo. No CS2: +10% de FPS contra o Equilibrado; núcleos acordados deram +4%.", "Gemini+Claude", false, null, Otim.PlanoEnergia, null, ENE);
            Add("modoenergia", "Modo de energia: máximo", "Coloca o 'Modo de energia' do Windows em Melhor desempenho. No notebook é ele que libera o turbo do processador e da placa.", "Claude", false,
                !an.Notebook ? "no PC de mesa o plano de energia máximo já faz isso" : null, id => Jogos.ModoEnergia(id, an), null, ENE);
            Add("prioridade", "Prioridade para o app em foco", "Garante o modo 'Programas': o Windows dá mais tempo de CPU para o programa que está na frente (o jogo). É o normal do Windows; serve para quem teve isso trocado por outro programa.", "Gemini", false,
                System.Array.IndexOf(new[] { 2, 38 }, PcFraco.Dw(@"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 2)) >= 0 ? "já está assim (é o normal do Windows)" : null, // medido no FiveM com 4 núcleos: 2, 0x26, 0x2A e 0x16 dão o mesmo FPS
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", "DWord", "38", false), null, ENE);
            Add("timer", "Timer do sistema em 0,5 ms", "Permite ao Windows usar o timer mais preciso, o que reduz atraso de quadro.", "Gemini", true,
                build > 0 && build < 22000 ? "só tem efeito no Windows 11 (no 10 o timer é de cada programa)" : null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", "DWord", "1", true), Otim.CpuPequena(an) || an.Notebook ? false : (bool?)null, ENE); // até 4 threads: 2000 interrupções por segundo fazem falta ao jogo; notebook: gasta bateria o dia todo
            Add("timerestavel", "Timer estável", "Desliga o tick dinâmico do kernel. Opcional: não há ganho de FPS medido, e acordar os núcleos parados o tempo todo pode tirar um pouco do turbo do processador.", "Claude", true, an.Notebook ? "em notebook gasta bateria sem ganho que compense" : null, Otim.TimerEstavel, false, ENE);
            Add("memoria", "Kernel fixo na RAM", "Mantém o núcleo do Windows na memória e desliga a compressão de páginas.", "Gemini", true, PcFraco.PrecisaSysMain(an) ? "precisa de mais de 16 GB de RAM: até aí, a compressão de memória evita que o jogo precise ir ao disco" : null, Otim.Memoria, false, ENE);
            Add("throttling", "Sem Power Throttling", "O Windows para de segurar a CPU dos programas em segundo plano. Para jogar não ajuda: os jogos já ficam de fora desse freio (veja 'Jogos sem Power Throttling'), e o que está atrás passa a disputar com eles. Só para quem deixa trabalho pesado rodando minimizado.", "Gemini", true, an.Notebook ? "não indicado em notebook" : IntelHibrido(an) ? "Intel com núcleos P e E: o Windows usa o Power Throttling para mandar o que está em segundo plano para os núcleos E (use 'Jogos sem Power Throttling')" : an.Incerto.Contains("notebook") ? "não deu para confirmar se é notebook" : null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", "DWord", "1", true), false, ENE);
            Add("hpet", "Relógio do sistema no padrão", "Tira o HPET forçado (useplatformclock): o relógio rápido do processador volta a ser usado.", "Claude", true,
                hpet == null || System.Text.RegularExpressions.Regex.IsMatch(hpet, "^(No|N[ãa]o|Off|False|0)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "já está no padrão (HPET não forçado)" : null,
                id => Core.Comando(id, "bcdedit.exe", "/deletevalue {current} useplatformclock", "/set {current} useplatformclock yes", "HPET deixa de ser forçado"), null, ENE);
            Add("mmcss", "Prioridade de jogos (MMCSS)", "O Windows reserva menos CPU para tarefas de fundo enquanto roda áudio ou um jogo que usa o agendador de multimídia dele.", "Claude", false, null, id =>
            {
                string sp = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
                Core.SetReg(id, "HKLM", sp, "SystemResponsiveness", "DWord", "10", false);
                Core.SetReg(id, "HKLM", sp, "NetworkThrottlingIndex", "DWord", "10", false); // padrão: desligar o limite aumenta a latência de DPC da rede (medido por djdallmann)
                string t = sp + @"\Tasks\Games";
                Core.SetReg(id, "HKLM", t, "Scheduling Category", "String", "High", false);
            }, null, ENE);
            Add("despertar", "PC sem acordar de madrugada", "A manutenção automática do Windows para de acordar o PC do descanso (ventoinha ligando de madrugada, notebook esquentando na mochila). Ela continua rodando com o PC ligado e parado.", "Claude", false, null,
                id => Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Task Scheduler\Maintenance", "WakeUp", "DWord", "0", false), null, ENE);

            // ---- GPU & Jogos ----
            // o driver vem antes de tudo que mexe na placa: o resto é configurado em cima do driver novo
            Add("nvidiadriver", "NVIDIA: driver mais novo", "Confere no site da NVIDIA e, se houver driver Game Ready mais novo, baixa (uns 1 GB), confere a assinatura e instala sozinho, só driver, áudio HDMI e PhysX. As configurações do painel ficam.", "Claude", true,
                an.Nvidia ? null : "só para placas NVIDIA", id => NvidiaExtra.Driver(id, an), null, GPU);
            Add("amddriver", "AMD: driver mais novo", "Confere no site da AMD e, se houver um Adrenalin mais novo, baixa (uns " + (AmdExtra.RamoPolaris(an) ? "650 MB; a RX 400/500 e a Vega têm um pacote só delas" : "1,8 GB") + "), confere a assinatura e se o pacote é desta placa, e instala sozinho sem a telemetria. As configurações ficam.", "Claude", true,
                !an.Amd ? "só para placas AMD" : an.Notebook ? "em notebook a AMD recomenda o driver do fabricante do notebook" : AmdExtra.SemDriver(an) ? "a AMD não lança mais driver para esta placa; o que está instalado é o que vale" : null,
                id => AmdExtra.Driver(id, an), null, GPU);
            bool w11 = build == 0 || build >= 22000, hags = build == 0 || build >= 19041; // jogos em janela: só Windows 11; HAGS: Windows 10 2004+
            Add("graficos", AmdExtra.Antiga(an) ? (w11 ? "Modo de Jogo e jogos em janela" : "Modo de Jogo") : hags ? "HAGS e Modo de Jogo" : "Modo de Jogo",
                AmdExtra.Antiga(an) ? (w11 ? "Modo de Jogo ligado e menos atraso nos jogos em janela. " : "Modo de Jogo ligado. ") + "O agendamento por hardware (HAGS) não existe nesta placa, então não muda nada nela." :
                (hags ? "Agendamento de GPU por hardware, " : "") + (w11 ? "otimização de jogos em janela e " : "") + "Modo de Jogo" + (w11 ? "." : " (a otimização de jogos em janela só existe no Windows 11)."), "Gemini", true, null, Otim.Graficos, null, GPU);
            Add("gamedvr", "Sem gravação do Windows", "Desliga a captura de jogo do Windows (Game DVR), inclusive a da tecla Windows+G. Com a gravação em segundo plano ligada, ela grava o jogo o tempo todo e custa FPS (no CS2, cerca de 3%). OBS, Discord, NVIDIA e AMD continuam gravando.", "Gemini", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"System\GameConfigStore", "GameDVR_Enabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", "DWord", "0", false);
            }, null, GPU);
            Add("fullscreen", "Tela cheia otimizada", "Usa a tela cheia exclusiva de verdade quando o jogo pede. Ajuda jogos antigos (DX9/DX11) que ficam com atraso na tela cheia otimizada.", "Claude", false, null, Otim.FullscreenOtim, false, GPU);
            Add("focojogo", "Sem notificações do Windows", "Desliga todos os pop-ups de notificação, no jogo e fora dele: WhatsApp, e-mail e navegador param de avisar. O Windows já silencia sozinho com jogo em tela cheia, então só ligue se quiser silêncio o tempo todo.", "Claude", false, null, Otim.FocoJogo, false, GPU);
            Add("msi", "Placa de vídeo em modo MSI", "Interrupções da GPU por mensagem: menos latência de driver.", "Gemini", true, (an.Nvidia || an.Amd) && !an.GpuIntegrada ? null : an.GpuIntegrada || !(an.GpuNome ?? "").Contains("Arc") ? "sem placa de vídeo dedicada" : "só para placas NVIDIA ou AMD", Otim.Msi, null, GPU);
            Add("jogosgpu", "Jogos na placa de vídeo dedicada", "Marca como 'Alto desempenho' nas configurações de gráficos do Windows os jogos da Steam, Epic, Riot, Rockstar, GOG, Ubisoft, EA, Battle.net e Xbox, o FiveM, o Roblox, o Java do Minecraft e os emuladores (RetroArch, PCSX2, RPCS3, Dolphin, Ryujinx, Yuzu, Citra, Cemu, PPSSPP, DuckStation, BlueStacks, LDPlayer, MuMu, Nox, MEmu, GameLoop e outros): o Windows passa a indicar a placa de vídeo, e não o vídeo integrado do processador. Emulador que escolhe a placa no próprio menu segue o que estiver lá. Vale para PC de mesa e notebook. Com o 'Guardião' ligado, jogo ou emulador instalado depois (e o Roblox a cada atualização) entra sozinho no próximo logon.", "Claude", false,
                an.Gpus < 2 ? "o PC tem uma placa de vídeo só: os jogos já rodam nela" : null, id => Jogos.PlacaDedicada(id, an), null, GPU);
            Add("throttlingjogos", "Jogos sem Power Throttling", "O Windows não reduz a CPU dos jogos da Steam, Epic, Riot, Rockstar, GOG, Ubisoft, EA, Battle.net e Xbox, do FiveM, do Roblox, do Minecraft e dos emuladores, mesmo minimizados ou em segundo plano. O resto do PC continua economizando energia.", "Claude", false,
                null, id => Jogos.SemThrottlingNosJogos(id, an), null, GPU);
            Add("shadercache", "Cache de shaders preservado", "A limpeza automática do Windows para de apagar o cache de shaders do DirectX: sem engasgos de recompilação depois da limpeza.", "Claude", false, null,
                id => Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\D3D Shader Cache", "Autorun", "DWord", "0", false), null, GPU);
            Add("nvidiaperfil", "NVIDIA: painel e Profile Inspector", "Painel NVIDIA no máximo desempenho (baixa latência, cache ilimitado, filtragem de textura em desempenho, maior taxa de atualização, memória sem o estado P2) e o NVIDIA Profile Inspector instalado com esse perfil.", "Claude", false,
                an.Nvidia ? null : "só para placas NVIDIA", id => NvidiaExtra.PerfilDesempenho(id, an), null, GPU);
            Add("nvidiadlss", "NVIDIA: DLSS mais novo", "Todo jogo com DLSS passa a usar a versão mais nova que o driver tem e o modelo transformer: imagem bem mais nítida, mas mais pesada. No mesmo modo de DLSS, o FPS cai; para ganhar, baixe um degrau no jogo (ex.: Qualidade para Equilibrado). Fica fora da otimização automática.", "Claude", false,
                !an.Nvidia ? "só para placas NVIDIA" : !NvidiaExtra.Rtx(an) ? "só para placas RTX (as GTX não têm DLSS)" : null, id => NvidiaExtra.Dlss(id, an), null, GPU);
            Add("nvidia", "NVIDIA: baixa latência", "Só 1 quadro na fila e o modo de baixa latência Ultra nos drivers que têm essa opção: menos atraso em jogos sem Reflex. Cache de shaders sem limite e otimização encadeada no automático (forçada ligada, piorou os mínimos no CS2). Se você já usa G-SYNC com o V-Sync ligado no painel, o driver segura o FPS um pouco abaixo dos Hz do monitor.", "Gemini", false, an.Nvidia ? null : "só para placas NVIDIA", Otim.Nvidia, null, GPU);
            Add("nvidiamax", "NVIDIA: desempenho máximo", "Gerenciamento de energia da placa em 'Preferir desempenho máximo'. Opcional: no teste do CS2 não subiu o FPS e deixou os piores quadros (0,1% low) uns 9% mais baixos.", "Claude", false, !an.Nvidia ? "só para placas NVIDIA" : an.Notebook ? "em notebook deixa a placa sempre em clock alto e acaba com a bateria" : null, Otim.NvidiaMax, false, GPU);
            string motivoAb = Afterburner.Motivo(an);
            Add("afterburner", "MSI Afterburner configurado", "Instala o Afterburner se faltar, abre com o Windows minimizado e sobe o limite de energia até onde a placa aceita (menos nas 4090/5090).", "Gabriel", false,
                motivoAb, id => Afterburner.Configurar(id, an), null, GPU);
            var oc = Afterburner.Perfil(an);
            Add("afterburneroc", "Overclock automático da placa", oc == null ? "Overclock no Afterburner com valores seguros para o modelo da placa de vídeo." :
                (oc.Porcento ? "Valores da " + oc.Serie + ": " + (oc.Nucleo > 0 ? "núcleo +" + oc.Nucleo + "% e " : "") + "memória +" + oc.Memoria + "% sobre o clock de fábrica (onde a Radeon ganha de verdade)." : oc.Tensao > 0 ? "Undervolt com overclock da " + oc.Serie + ": núcleo +" + oc.Nucleo + " MHz sem passar de " + oc.Tensao + " mV e memória +" + oc.Memoria + " MHz. Fica mais rápida e mais fria que de fábrica." :
                "Valores da " + oc.Serie + ": núcleo +" + oc.Nucleo + " MHz e memória +" + oc.Memoria + " MHz, uns 70% do que essa placa costuma aguentar.") + " Quem já fez o próprio undervolt no Afterburner fica com ele." + " O app confere na placa se entrou, testa por 30 segundos e, se a placa errar ou o driver cair num jogo, baixa sozinho.", "Gabriel", false,
                Afterburner.MotivoOc(an), id => Afterburner.Overclock(id, an), null, GPU);
            Add("hzmax", "Monitor na taxa máxima", "Coloca cada monitor na maior frequência que ele aceita (ex.: 144 Hz que estava em 60 Hz). É o maior ganho de fluidez que existe. O app pergunta se a imagem apareceu; sem resposta em 20 segundos, volta sozinho.", "Claude", false,
                Tela.TemGanho() ? null : "os monitores já estão na taxa máxima", Tela.TaxaMaxima, null, GPU);
            var gs = an.Nvidia ? NvidiaExtra.VrrLigado() : null;
            Add("gsync", "NVIDIA: G-SYNC no ponto certo", "Com o G-SYNC ligado, põe o V-Sync no driver e limita o FPS um pouco abaixo da taxa do monitor (141 FPS em 144 Hz, 234 FPS em 240 Hz; com a baixa latência Ultra ligada, o próprio driver pode parar um pouco antes): imagem sem rasgos e sem o atraso do V-Sync (método medido com câmera pelo Blur Busters). Não aumenta o FPS: limita de propósito, por isso fica fora da otimização automática. O Guardião acompanha a taxa do monitor e, se o G-SYNC for desligado, devolve o V-Sync e o limite ao que eram.", "Claude", false,
                !an.Nvidia ? "só para placas NVIDIA" : gs == null ? "não deu para confirmar se o G-SYNC está ligado" : gs == false ? "o G-SYNC não está ligado neste monitor (sem ele, o V-Sync forçado só atrasa)" : null,
                NvidiaExtra.GSync, false, GPU);
            Add("gamebar", "Sem Game Bar", "Win+G e o botão Xbox do controle não abrem mais a Game Bar: menos coisa rodando no jogo.", "Claude", true,
                Otim.X3dDuplo(an.Cpu) ? "Ryzen X3D de dois CCDs usa a Game Bar para mandar o jogo para os núcleos com cache" : null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\GameBar", "ShowStartupPanel", "DWord", "0", false);
                string atalhos = Convert.ToString(Ler(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisabledHotkeys") ?? "");
                if (atalhos.IndexOf('G') < 0) atalhos += "G";
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisabledHotkeys", "String", atalhos, true);
            }, null, GPU);
            Add("nvtelemetria", "NVIDIA sem telemetria", "Desliga o serviço e as tarefas de telemetria do driver NVIDIA (o que o driver não tiver é pulado).", "Claude", false, an.Nvidia ? null : "só para placas NVIDIA", Otim.NvidiaTelemetria, null, GPU);
            Add("amdtelemetria", "AMD sem telemetria", "Desliga o AMD User Experience Program (serviço e tarefas que mandam dados de uso). FreeSync e o Adrenalin continuam iguais.", "Claude", false,
                !an.Amd ? "só para placas AMD" : null, Otim.AmdTelemetria, null, GPU);
            Add("radeonperfil", "Radeon: perfil de FPS", "Pelo próprio driver da AMD, desliga o que prende ou pesa no FPS: Radeon Chill, limite de FPS, V-Sync, Enhanced Sync e suavização forçados. Fora de PC fraco, liga também o Radeon Anti-Lag (menos atraso entre o mouse e a tela, como a baixa latência da NVIDIA; em alguns jogos custa uns FPS, por isso em PC fraco ele fica como você deixou). Em PC fraco, segura a tesselação em 8x (menos detalhe de relevo que quase não se vê). Cada opção é relida do driver e volta ao que era quando você desliga.", "Claude", false,
                Radeon.Motivo(an), id => Radeon.Perfil(id, an), null, GPU);
            Add("amdulps", "AMD sem ULPS", "Tira a economia profunda da placa AMD, que pode dar tela preta ou travadinha ao sair do descanso. Não é um ajuste de FPS.", "Claude", true,
                !an.Amd ? "só para placas AMD" : an.Notebook ? "em notebook deixa a placa de vídeo sempre ligada" : Otim.ChavesUlps().Count == 0 ? "o driver AMD deste PC não usa ULPS" : null, Otim.AmdUlps, null, GPU);
            Add("jogosconhecidos", "Jogos conhecidos turbinados", "CS2, GTA V, Valorant, Fortnite, LoL, Apex, Roblox, Call of Duty e outros (105 jogos, com FiveM) e 20 emuladores (RetroArch, PCSX2, RPCS3, Yuzu, Ryujinx, BlueStacks, LDPlayer, MuMu, GameLoop...): prioridade alta e, nos competitivos, QoS de rede." + (Otim.Prioridade("cs2.exe", an) == "2" ? " O CS2 fica em prioridade normal neste processador: com 4 núcleos, a alta deu mais quedas nos nossos testes." : ""), "Claude", false, null, Otim.JogosConhecidos, null, GPU);
            Add("configjogos", "Configs leves nos jogos", "Tira dos jogos o que mais pesa e quase não se vê: sombras pesadas, desfoque, V-Sync. LoL, Fortnite, Apex, Rainbow Six, Minecraft, Rust e vários outros (busque pelo nome do jogo). Em alguns dá para notar: o Fortnite vai para o modo Desempenho, o Apex fica sem sombras, o Minecraft fica sem luz suave e com a distância em no máximo 12, e o Cyberpunk fica sem Ray Tracing. O original fica guardado.", "Claude", false, null,
                id => ConfigJogos.Aplicar(id, an), null, GPU);
            Add("gtafivem", "GTA V e FiveM: perfil de FPS", "Ajusta os gráficos do GTA V Legacy, do Enhanced e do FiveM conforme este PC. Em todos tira o que pesa e quase não se vê (MSAA, distância estendida, V-Sync); em PC fraco o Legacy e o FiveM vão ao mínimo, com sombra desligada, textura lisa e render curto, e o Enhanced fica leve. No Legacy, ligue junto \"GTA V: sem a travada do som\", porque com mais FPS ela aparece mais. Só diminui, nunca aumenta nada, e o original fica guardado.", "Claude", false,
                ConfigJogos.SemGta(), id => ConfigJogos.GtaFiveM(id, an), null, GPU);
            Add("gtasom", "GTA V: sem a travada do som", "No GTA V Legacy, acima de uns 150 FPS o motor de som faz o jogo esperar por ele e a tela para por um instante, de novo e de novo. No modo história, sem o BattlEye, o app tira essa espera com o jogo aberto, como o FiveM já faz de fábrica: numa RTX 5070, a pior travada caiu de 235 para menos de 25 ms e a média subiu de 155 para perto de 167 FPS. Com o BattlEye ligado (GTA Online) ele não encosta no jogo: em placa NVIDIA, segura só o GTA em 170 FPS enquanto ele está aberto. A média vai de 155 para 150 FPS, e a pior travada, de 235 para 20 ms. Se você já usa um limite, vale o seu.", "Claude", false,
                PcFraco.SemGtaSom(), PcFraco.GtaSom, null, GPU);
            Add("fivemleve", "FiveM: citizen massinha", "Para PC fraco: luz chapada e imagem limpa, quase sem grama e entulho, sem chuva caindo, brilho, reflexo na água nem neblina volumétrica, sombra só de perto, mapa até 1,5 km, carros e pessoas simples mais cedo, sirenes sem sombra. Jogadores e carros continuam aparecendo até a mesma distância (só os cartões de visão abaixo mudam isso). A imagem muda bastante. Combine com o perfil de FPS acima. Servidor com modo puro ignora a citizen e roda como sempre. Desligar devolve a sua.", "Claude", false,
                FiveM.Motivo(), FiveM.CitizenLeve, false, GPU);
            foreach (var v in new[] { new[] { "240", "400", "4 a 6%" }, new[] { "180", "300", "9%" } })
                Add("fivemvisao" + v[0], "FiveM: ver jogadores até " + v[0] + " m", "Só para PC fraco e por cima da citizen massinha, que precisa estar ligada antes. O normal é ver gente até 300 m; com este, quem está a mais de " + v[0] + " m não aparece, nem carro a mais de " + v[1] + " m, e prédios e objetos ao longe ficam mais simples. Num PC fraco simulado, dentro do FiveM: " + v[2] + " a mais de FPS em cima da citizen. Não use se você joga de sniper ou troca tiro de longe. Vale uma distância por vez. Servidor com modo puro ignora.", "Claude", false,
                    FiveM.Motivo() ?? (an.Fraco ? null : "só para PC fraco; neste a distância fica a normal"), id => FiveM.Visao(id, int.Parse(v[0])), false, GPU);
            Add("cs2nucleos", "CS2: uma thread por núcleo", "O jogo prefere uma thread de cada núcleo" + (Otim.Est != null && Otim.Est.GpuIrqCpu >= 0 ? " e deixa livre o núcleo que atende a placa de vídeo" : "") + ". Num Ryzen 7 5700X deu quase 4% de FPS em três sessões, com o 1% low 3% maior, contra a divisão que o app usava antes. Também tira o empurrão de prioridade que o Windows dá às threads: mesmo FPS, com o 99% dos quadros 6% mais rápido numa partida gravada. Em outro processador pode não ajudar: use \"Testar neste PC\".", "Claude", false, Otim.MotivoNucleos(an), Otim.Cs2Nucleos, false, GPU);
            Add("cs2cfg", "CS2: config competitiva", "Soma o autoexec competitivo do Gabriel ao seu: o que você já definiu no seu arquivo continua valendo, e desligar (com o jogo fechado) devolve também o que o CS2 tinha guardado.", "Gabriel", false, Otim.TemCS2() ? null : "o CS2 não está instalado", Otim.ConfigCS2, null, GPU);
            Add("fpslivre", "FPS destravado nos jogos", "Muito jogo vem preso em 60 FPS ou com V-Sync. Tira essa trava do Roblox, Minecraft, LoL, CS2, GTA V, Rust, dos jogos em Unreal e de vários outros (busque pelo nome do jogo). A qualidade da imagem não muda. Se notar a imagem cortando, é só desligar.", "Claude", false, null,
                id => ConfigJogos.FpsLivre(id, an), null, GPU);
            Add("unrealleve", "Jogos Unreal mais leves", "Nos jogos em Unreal Engine que você já abriu neste PC, baixa sombras, iluminação global, reflexos, efeitos e folhagem" + (an.Fraco ? " para o mínimo" : "") + ". Textura e resolução ficam. PUBG, Marvel Rivals e Valorant ficam de fora: não aceitam programa mexendo no arquivo.", "Claude", false,
                ConfigJogos.SemUnreal(), id => ConfigJogos.UnrealLeve(id, an), false, GPU); // sem FPS medido ainda: fica para a pessoa escolher
            Add("mcturbo", "Minecraft turbinado", "Cria no launcher oficial um perfil a mais, com o Fabric e os mods de desempenho mais usados (Sodium, Lithium, FerriteCore, EntityCulling). Os mundos e as opções são os mesmos, e o perfil normal continua lá. Medido com 4 núcleos na 1.21.11: +77% de FPS com o processador no limite e +33% com a placa no limite. Baixa do Modrinth e do Fabric e confere cada arquivo.", "Claude", false,
                Minecraft.Motivo(), id => Minecraft.Turbinar(id, an), null, GPU);
            Add("cs2leve", "CS2: imagem leve", "Sombras, texturas e efeitos no baixo e o suavizador CMAA2 no lugar do MSAA. Numa placa fraca simulada em 1080p: cerca de +40% de FPS e +30% de 1% low contra o médio. Não muda resolução nem tela cheia, e a sua imagem de antes fica guardada.", "Claude", false, Otim.TemCS2() ? null : "o CS2 não está instalado", id => ConfigJogos.Cs2Leve(id, an), an.Fraco, GPU);
            Add("cs2res", "CS2: resolução 1280×960", "A resolução 4:3 que muito profissional usa. Numa placa fraca simulada: +28% de FPS e +21% de 1% low contra 1080p. A imagem muda: fica menos nítida e, pela escala da placa de vídeo, esticada ou com barras dos lados. Só em tela cheia.", "Claude", false, Otim.TemCS2() ? null : "o CS2 não está instalado", id => ConfigJogos.Cs2Resolucao(id, an), false, GPU);
            Add("cs2hz", "CS2: taxa máxima do monitor", "Em tela cheia o CS2 usa a taxa que ficou gravada nele, e não a do Windows: depois de trocar de monitor ou de resolução ele pode ficar preso em 60 Hz. A 60 Hz cada quadro espera até 16,7 ms para aparecer; a 144 Hz, 6,9 ms. Se o jogo estiver abaixo do máximo que o monitor aceita naquela resolução, o app põe o máximo. Em janela, já no máximo ou com dois monitores de taxas diferentes, nada muda.", "Claude", false, Otim.TemCS2() ? null : "o CS2 não está instalado", id => ConfigJogos.Cs2TaxaMaxima(id, an), null, GPU);
            Add("cs2hud", "CS2: placar leve", "No topo da tela, mostra quantos jogadores estão vivos em cada time no lugar das fotos de cada um, e tira o desfoque atrás do radar. Medido numa partida gravada, num Ryzen 7 5700X: 3,5% mais FPS e 8% menos atraso. O radar, a mira e os nomes continuam iguais. Para voltar às fotos, desligue aqui ou mude nas opções do jogo.", "Claude", false, Otim.TemCS2() ? null : "o CS2 não está instalado", id => ConfigJogos.Cs2PlacarLeve(id, an), false, GPU); // muda o visual: entra no Máximo, não no Recomendado
            Add("cs2reflex", "CS2: FPS acima da latência", "Desliga o NVIDIA Reflex do CS2. Numa placa fraca simulada: 1% low de 11 a 18% maior e até 17% mais FPS. Em troca, o mouse responde com um pouco mais de atraso quando a placa de vídeo está no limite. Teste: se a mira ficar pesada, é só desligar.", "Claude", false, !an.Nvidia ? "só para placas NVIDIA" : Otim.TemCS2() ? null : "o CS2 não está instalado", id => ConfigJogos.Cs2SemReflex(id, an), false, GPU);
            Add("jogo", "Otimizar um jogo específico", "Escolha o .exe (jogo ou emulador): prioridade alta (no CS2 em processador pequeno, normal), QoS de rede, placa de vídeo dedicada quando o PC tem duas e, em jogo sem anti-cheat conhecido, " + (Otim.PodeAfinidade(an) ? "fora do núcleo da GPU e " : "") + "com pausa do HWiNFO.", "Claude", false, null, Otim.Jogo, null, GPU);

            // ---- Rede ----
            Add("rede", "Placa de rede sem economia", Otim.CpuPequena(an) ? "Rede com fio sem economia de energia e TCP enxuto. Neste processador a placa continua juntando pacotes, para não gastar a CPU do jogo." : "Rede com fio sem moderação de interrupção nem economia de energia; TCP enxuto.", "Gemini", true, an.EthernetAtiva ? null : "sem cabo de rede conectado", Otim.Rede, null, RED);
            Add("wifijogo", "Wi-Fi sem picos no jogo", "Enquanto o jogo está na tela, o Wi-Fi para de procurar outras redes e usa o modo de baixa latência do driver. É essa busca que costuma dar o pico de ping de tempos em tempos. Fechou o jogo, volta ao normal.", "Claude", false,
                an.WifiTem ? null : an.Incerto.Contains("wifi") ? "não deu para confirmar se este PC tem Wi-Fi" : "este PC não tem Wi-Fi", PcFraco.WifiJogo, null, RED);
            Add("entregaotim", "Update sem usar sua internet", "O Windows para de enviar atualizações a outros PCs pela sua internet (upload no jogo).", "Claude", false, null,
                id => Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", "DWord", "0", false), null, RED);
            Add("ndu", "Sem monitor de uso de dados", "Desliga o serviço que conta os dados de cada app (conhecido por vazar memória). A tela de uso de dados para de contar, e servidor que faz vistoria no PC (telagem) pode exigir que ele fique ligado.", "Claude", true, null,
                id => Core.SetServico(id, "Ndu", 4), false, RED);
            Add("dnsseguro", "DNS só pela rede certa", "O Windows para de mandar cada consulta de DNS por todas as conexões ao mesmo tempo e de perguntar nomes para a rede local (LLMNR), uma porta conhecida para roubo de senha em Wi-Fi público.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "DisableSmartNameResolution", "DWord", "1", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", "DWord", "0", false);
            }, false, RED);
            Add("nagle", "Rede anti-lag (Nagle)", "Envia e confirma cada pacote TCP na hora em vez de juntar vários. Ajuda jogos que usam TCP (muitos MMOs); jogos de tiro, LoL e FiveM usam UDP e não mudam. Custa um pouco de processador, por isso não vem marcado em PC com até 4 threads.", "Claude", true, null, Otim.RedeNagle, Otim.CpuPequena(an) ? false : (bool?)null, RED);

            // ---- Periféricos ----
            Add("mouse", "Mouse 1:1", "Tira a aceleração do ponteiro do Windows: a mira responde igual sempre.", "Gemini", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Control Panel\Mouse", "MouseSpeed", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Mouse", "MouseThreshold1", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Mouse", "MouseThreshold2", "String", "0", false);
            }, null, PER);
            Add("teclado", "Teclado de resposta rápida", "Repetição de tecla no mais rápido e sem espera para começar a repetir.", "Claude", false, null, Otim.Teclado, null, PER);
            Add("audiomic", "Áudio sem abaixar sozinho", "O Windows para de abaixar o som do jogo quando chega voz ou chamada.", "Claude", false, null, Otim.AudioMic, null, PER);
            Add("usb", "USB sempre acordado", "Hubs e aparelhos USB não entram em economia de energia, nem pelo Gerenciador de Dispositivos. Evita fone, controle ou mouse que desconecta ou demora a acordar; em aparelho que já funciona bem, nada muda.", "Claude", true, an.Notebook ? "em notebook gasta bateria sem dar FPS" : null, Otim.UsbSempreAcordado, null, PER);
            Add("acessibilidade", "Sem atalhos de acessibilidade", "Apertar Shift 5 vezes (ou segurar) no jogo não abre mais o aviso de Teclas de Aderência e de Filtro.", "Claude", false,
                (aderencia & 1) == 1 ? "as Teclas de Aderência estão em uso neste PC" : null, id =>
            {
                Core.SetReg(id, "HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "String", "506", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Accessibility\Keyboard Response", "Flags", "String", "122", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Accessibility\ToggleKeys", "Flags", "String", "58", false);
            }, null, PER);
            Add("idioma", "Sem trocar de teclado no jogo", "Alt+Shift e Ctrl+Shift (comuns no jogo) não trocam mais o idioma do teclado sem querer. Para trocar, use Windows+Espaço. Vale depois de sair e entrar na conta.", "Claude", true,
                Extras.Teclados() < 2 ? "só há um teclado instalado neste PC" : Extras.AtalhoIdiomaDesligado() ? "os atalhos já estão desligados" : null, id =>
            {
                foreach (var n in new[] { "Hotkey", "Language Hotkey", "Layout Hotkey" })
                    Core.SetReg(id, "HKCU", @"Keyboard Layout\Toggle", n, "String", "3", true);
            }, null, PER);
            Add("autoplay", "Sem janela ao ligar pen drive", "Ligar pen drive, celular ou cartão não abre mais a janela de Reprodução Automática por cima do jogo (e um pen drive não roda nada sozinho).", "Claude", false, null,
                id => Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay", "DWord", "1", false), false, PER);
            Add("freiofundo", "Jogo na frente, resto devagar", "Enquanto o jogo está na tela, navegador, nuvem e papel de parede animado cedem a vez na placa de vídeo, no processador, no disco e na memória; os launchers, no processador, no disco e na memória. Fechou, tudo volta. Discord e OBS ficam de fora, e quem estiver com o microfone aberto (chamada) só cede a placa de vídeo. Com a placa no limite e um vídeo no navegador, o Minecraft foi de 506 para 541 FPS. Vídeo ao lado pode travar durante o jogo; se não voltar, recarregue a página.", "Claude", false, null, PcFraco.FreioFundo, an.Fraco, GPU);
            Add("telaroblox", "Roblox em resolução menor", "Com o Roblox em tela cheia, o monitor desce para perto de 720p e volta sozinho quando você sai do jogo. A placa de vídeo trabalha bem menos, mas a imagem fica menos nítida e janelas abertas podem mudar de lugar. O ganho ainda não foi medido dentro do Roblox.", "Claude", false, null, PcFraco.TelaRoblox, false, GPU);
            Add("monitorjogo", "HWiNFO fora do jogo", "O HWiNFO lê sensores sem parar, e cada leitura pode custar um quadro. Com ele aberto, o CS2 perdeu cerca de 7% no 0,1% low; no GTA V não fez diferença. Com um jogo na frente, ele fecha; quando o jogo fecha, ele abre de novo.", "Claude", false,
                string.IsNullOrEmpty(an.HwinfoExe) ? "só com o HWiNFO instalado em Arquivos de Programas" : null, PcFraco.MonitorJogo, null, GPU);
            Add("medirjogo", "O que segura o seu FPS", "Enquanto você joga, mede quanto da placa de vídeo foi do jogo e quanto foi de cada programa aberto, mais o processador e a memória. Depois, o Início diz o que limitou a partida e o que fazer. Só lê; nada sai do seu PC.", "Claude", false, null, PcFraco.MedirJogo, null, GPU);
            Add("horadojogo", "Atalho 'Hora do jogo'", "Um atalho na Área de Trabalho: clique antes de jogar, e navegador, nuvem e torrent são fechados normalmente, sem forçar; quando terminar, ele reabre tudo com as abas (antes ele avisa: janela anônima, texto não enviado e download no meio não voltam). Num teste de CS2 com 4 núcleos, programas pesados abertos custaram 22% do FPS.", "Claude", false, null, PcFraco.HoraDoJogo, null, PER);
            var launchers = Inicializacao.Launchers();
            Add("semlaunchers", "Launchers só quando você abrir", "Epic, EA, Ubisoft, Battle.net, Riot, Spotify e Teams param de abrir junto com o Windows e abrem normalmente quando você clicar. Nada é desinstalado. A Steam continua abrindo, para atualizar os jogos; se não quiser, desligue na página Inicialização." + (launchers.Count > 0 ? " Neste PC: " + string.Join(", ", launchers.Select(a => a.Nome).Distinct()) + "." : ""), "Claude", false,
                launchers.Count == 0 ? "nenhum launcher conhecido abre com o Windows neste PC" : null, Inicializacao.SemLaunchers, an.Fraco, PER);
            Add("discord", "Discord leve", Otim.CpuPequena(an) ? "Sem aceleração de hardware e com prioridade baixa: sobra placa de vídeo para o jogo. Em processador de até 4 threads não vem marcado, porque vídeo e tela compartilhada do Discord passam para o processador." : "Sem aceleração de hardware, prioridade baixa" + (Otim.PodeAfinidade(an) ? " e longe do núcleo da GPU." : "."), "Gemini+Claude", false, an.Discord ? null : "o Discord não está instalado", Otim.Discord, Otim.CpuPequena(an) ? false : (bool?)null, PER);

            // ---- Interface ----
            Add("visual", "Sem transparência e animações", "Desliga a transparência e as animações da barra de tarefas e das janelas.", "Gemini", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", "DWord", "0", false);
            }, null, INT);
            Add("menurapido", "Menus mais rápidos", an.Fraco ? "Sem atraso artificial para abrir menus." : "Sem atraso artificial para abrir menus e para iniciar os programas do boot.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop", "MenuShowDelay", "String", "0", false);
                if (!an.Fraco) Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", "DWord", "0", false);
                if (!an.Fraco && build >= 22000) Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "WaitForIdleState", "DWord", "0", false); // Windows 11: também espera o PC sossegar
            }, null, INT);
            Add("barralimpa", "Barra de tarefas limpa", "A busca vira só o ícone, e somem os botões de Visão de Tarefas e " + (build > 0 && build < 22000 ? "Cortana." : "Chat.") + "", "Claude", true, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", "DWord", "1", true);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", "DWord", "0", true);
                if (build >= 22000) Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", "DWord", "0", true);
                else Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCortanaButton", "DWord", "0", true);
            }, false, INT);
            Add("explorador", "Explorador prático", "Mostra a extensão dos arquivos (evita abrir \"foto.jpg.exe\") e abre direto em Este Computador.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", "DWord", "1", false);
            }, false, INT);
            Add("menuclassico", "Menu do botão direito completo", "Traz de volta o menu clássico do clique direito, sem precisar de \"Mostrar mais opções\".", "Claude", true,
                build > 0 && build < 22000 ? "só no Windows 11 (o Windows 10 já usa o menu completo)" : null, Otim.MenuClassico, false, INT);
            Add("alttab", "Alt+Tab só com janelas", "O Alt+Tab mostra só as janelas abertas, sem as abas do Edge no meio: voltar para o jogo é um toque só.", "Claude", false,
                build > 0 && build < 19042 ? "o Alt+Tab deste Windows já mostra só janelas" : null,
                id => Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MultiTaskingAltTabFilter", "DWord", "3", false), false, INT);
            Add("visualperf", "Efeitos visuais em desempenho", "Tira sombras, animações e arrasto com conteúdo. Ideal para PC fraco.", "Claude", true, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", "DWord", "2", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop", "UserPreferencesMask", "Binary", Convert.ToBase64String(new byte[] { 0x90, 0x12, 0x03, 0x80, 0x10, 0x00, 0x00, 0x00 }), false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop", "DragFullWindows", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\DWM", "EnableAeroPeek", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", "DWord", "0", false);
            }, an.Fraco, INT);

            // ---- Sistema ----
            bool anticheatVbs = AnticheatVbs();
            // na dúvida se a virtualização está em uso, ela fica. Com tudo já desligado só falta anotar a escolha: sem bcdedit e sem reiniciar
            // com o item já ativo, ou desfeito e ainda sem reiniciar, "desligado agora" não garante o próximo boot: aí vale o caminho completo
            bool recusada = Otim.HvciRecusada(), tudoFora = an.Vbs == 0 && !an.Hypervisor && !(Otim.Est != null && ((Otim.Est.ReinicioPendente && !recusada) || (Otim.Est.Ativos.Contains("vbs") && Core.Backup.Any(m => m.Item == "vbs" && m.Reboot)))), soHvci = precisaHyper || an.Incerto.Contains("vmp") || tudoFora;
            Add("vbs", "Sem VBS/HVCI", (tudoFora ? "Já está desligado neste PC. O Windows Update passou a ligar a Integridade de Memória sozinho em quem nunca escolheu, e ela custa FPS: aqui a sua escolha fica anotada."
                : soHvci ? "Desliga só a Integridade de Memória, que confere cada driver e custa FPS. " + (Core.Backup.Any(m => m.Item == "vbs" && m.Tipo == "bcd") ? "Neste PC o app desligou também a virtualização: se o emulador de Android ou o WSL2 não abrir, desligue este cartão, reinicie e ligue de novo. O" : "O resto da virtualização fica, porque WSL2, Docker, Hyper-V ou emulador de Android podem precisar dela. O") + " Windows Update passou a ligar isso sozinho em quem nunca escolheu: aqui a sua escolha fica anotada."
                : "Desliga a virtualização de segurança e o hipervisor: maior ganho de CPU e RAM. O Windows Update passou a ligar isso sozinho em quem nunca escolheu: aqui a sua escolha fica anotada.") + " Se um jogo com anti-cheat pedir a Integridade de Memória para abrir (Valorant, FACEIT, ranqueada alta do Rainbow Six), desligue este cartão e reinicie.", "Gemini", !tudoFora,
                anticheatVbs ? "Valorant/LoL (Vanguard) e FACEIT podem se recusar a abrir com a Integridade de Memória desligada" : recusada && tudoFora ? "já está desligado" : recusada && soHvci && an.Hvci == 0 ? "a Integridade de Memória, a parte que custa FPS, já está desligada; o resto da virtualização fica" : null, soHvci ? (Action<string>)Otim.SoHvci : Otim.Vbs, null, SIS);
            Add("fastboot", "Sem Inicialização Rápida", "Cada vez que liga, o Windows começa do zero, sem reaproveitar os drivers do desligamento anterior. Use se algum aparelho falhar depois de desligar e ligar. O PC demora mais para ligar e o FPS não muda, por isso fica fora da otimização automática.", "Gemini", false, null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", "DWord", "0", false), false, SIS); // até a 6.2 entrava no 1 clique em PC com SSD: a Microsoft diz que ligar do zero é mais lento, e nunca houve ganho de FPS medido
            Add("servicos", "Serviços inúteis desligados", "Mapas, relatório de erros, modo de demonstração de loja e registro remoto.", "Gemini+Claude", true, null, Otim.Servicos, null, SIS);
            Add("servicos2", "Mais serviços sem uso", "Fax e Windows Insider.", "Claude", true, Insider() ? "este PC está no Windows Insider, que usa esses serviços" : null, id =>
            {
                Core.SetServico(id, "Fax", 4);
                Core.SetServico(id, "wisvc", 4);
            }, null, SIS);
            Add("telemetria2", "Menu Iniciar sem sugestões", "Desliga as sugestões, os apps que o Windows instala sozinho e a busca na web do Menu Iniciar.", "Claude", false, null, id =>
            {
                string cd = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                foreach (var n in new[] { "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-310093Enabled", "SubscribedContent-338393Enabled", "SilentInstalledAppsEnabled", "SystemPaneSuggestionsEnabled", "SoftLandingEnabled" })
                    Core.SetReg(id, "HKCU", cd, n, "DWord", "0", false);
                // GlobalUserDisabled (todos os apps em segundo plano) ficou de fora: com ele a busca do Iniciar do Windows 10 para de achar programa instalado, e parece que sumiram do PC
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", "DWord", "1", false); // Windows 11
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana", "DWord", "0", false);
            }, null, SIS);
            Add("tarefastelem", "Tarefas de telemetria desligadas", "Desliga as tarefas agendadas que coletam e enviam dados de uso. O Backup do Windows pode deixar de guardar a lista de programas instalados.", "Claude", false, null, Otim.TarefasTelemetria, null, SIS);
            Add("servicosjuntos", "Serviços do Windows agrupados", "Cada serviço do Windows roda num processo só dele. Agrupados, gastam menos memória: é como o próprio Windows faz em PC com até 3,5 GB. Vale ao reiniciar.", "Claude", true,
                an.RamGB > 12 ? "com mais de 12 GB de RAM não faz falta" : an.RamGB <= 0 ? "não deu para ver quanta RAM este PC tem" : null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", "DWord", ((an.RamGB + 2) * 1048576L).ToString(), true), an.RamGB <= 8, SIS);
            Add("sysmain", "Sem SysMain (Superfetch)", "Em SSD o pré-carregamento rende pouco, mas desligar também não dá FPS que se veja, e o Windows para de aprender a abrir mais rápido os programas novos. Servidor de FiveM ou Minecraft que faz vistoria no PC (telagem) costuma exigir este serviço ligado: por isso fica fora da otimização automática.", "Claude", true, PcFraco.PrecisaSysMain(an) ? "com até 16 GB de RAM ele fica: é o SysMain que liga a compressão de memória, e sem ela o jogo engasga no disco" : an.Incerto.Contains("discoSsd") ? "não deu para confirmar se o disco é SSD" : an.DiscoSsd ? null : "em HD o SysMain ajuda", Otim.SysMain, false, SIS);
            Add("indexacao", "Sem indexação de busca", "Só para quem não usa a busca do Windows: sem ela, o Iniciar demora mais e pode não achar programas e arquivos. Não muda o FPS: durante o jogo, 'Jogo na frente, resto devagar' já freia a indexação.", "Claude", true, null,
                id => Core.SetServico(id, "WSearch", 4), false, SIS);
            Add("defender", "Defender leve nas varreduras", "A varredura agendada do Windows Defender passa a rodar com o processador em prioridade baixa: se ela começar no meio do jogo, o jogo vem primeiro. A proteção em tempo real não muda.", "Claude", false, null,
                Extras.DefenderLeve, null, SIS);
            int wsearch; int.TryParse(Convert.ToString(Ler(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\WSearch", "Start")), out wsearch);
            Add("indexeducada", "Sem indexar na bateria", "Para quem deixa a busca do Windows ligada: na bateria, a indexação de arquivos para e só volta na tomada. É a política oficial do Windows.", "Claude", false,
                !an.Notebook ? "só para notebook" : wsearch == 4 ? "a indexação está desligada neste PC" : null,
                id => Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "PreventIndexOnBattery", "DWord", "1", false), null, SIS);
            Add("hibernacao", "Sem hibernação", "Apaga o hiberfil.sys e libera vários GB de disco. A Inicialização Rápida do Windows sai junto, porque depende dele: o PC demora mais para ligar. Vale para quem está com o disco cheio.", "Claude", false, an.Notebook ? "notebook usa hibernação" : an.Incerto.Contains("notebook") ? "não deu para confirmar se é notebook" : null, Otim.Hibernacao, false, SIS); // sem hiberfil.sys não existe Inicialização Rápida
            Add("reabrirapps", "Sem reabrir apps ao ligar", "O Windows para de reabrir sozinho os programas que estavam abertos antes de reiniciar: o boot fica mais leve. Se você gosta que eles voltem abertos, deixe desligado.", "Claude", false, null,
                id => Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon", "RestartApps", "DWord", "0", false), false, SIS);
            var lentos = Extras.FthJogos();
            Add("fth","Sem Fault Tolerant Heap", "Quando um jogo fecha com erro algumas vezes, o Windows passa a usar com ele uma memória mais lenta e tolerante. Esta opção desliga isso e limpa a lista: o jogo volta à velocidade normal, mas pode voltar a fechar sozinho. " + (lentos.Count > 0 ? "Marcado neste PC: " + string.Join(", ", lentos.Take(4)) + "." : "Nenhum jogo está marcado neste PC, então aqui não muda nada.") + " Vale depois de reiniciar.", "Claude", true, null, Otim.SemFth, lentos.Count > 0 ? (bool?)null : false, SIS);
            Add("paginacao", "Memória virtual ligada", "Com a memória virtual desligada (dica antiga de \"otimização\"), jogos grandes fecham sozinhos quando a RAM enche. Ela volta ao tamanho automático do Windows.", "Claude", true,
                !Extras.PaginacaoDesligada() ? "a memória virtual já está ligada neste PC" : null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "PagingFiles", "MultiString", @"?:\pagefile.sys", true), null, SIS);
            object trim = Ler(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "DisableDeleteNotification");
            Add("compactarjogos", "Jogos menores no disco", "Para jogo em HD ou em SSD quase cheio. Usa a compactação transparente do Windows só nos arquivos que encolhem: sobra espaço e o disco lê menos para carregar. Num jogo de 16 GB liberou 3,4 GB; alguns jogos já vêm compactados e não ganham nada. Pode levar vários minutos por jogo em HD.", "Claude", false,
                Compactar.Motivo(an), id => Compactar.Aplicar(id, an), false);
            Add("trim", "SSD com TRIM ligado", "Liga de novo o TRIM, se ele foi desligado: sem ele, o SSD fica mais lento com o tempo e se desgasta mais.", "Claude", false,
                !an.DiscoSsd ? "sem SSD neste PC" : !(trim is int && (int)trim != 0) ? "o TRIM já está ligado" : null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "DisableDeleteNotification", "DWord", "0", false), null, SIS);
            var freios = PcFraco.Freios(an);
            Add("freios", "Soltar o freio do PC", "Desfaz ajustes que outros otimizadores e dicas da internet deixaram e que seguram o PC." + (freios.Count > 0 ? " Achado aqui: " + string.Join("; ", freios) + "." : ""), "Claude", true,
                freios.Count == 0 ? "nenhum ajuste ruim de outro otimizador neste PC (núcleos e RAM limitados no boot, compressão de memória, Prefetch, desfragmentação)" : null, id => PcFraco.Soltar(id, an), null, SIS);
            Add("ultimoacesso", "Sem registrar último acesso", "O disco para de gravar a data de cada arquivo lido: menos escrita, mais rápido em HD.", "Claude", true,
                ultimoDesligado ? "já está desligado neste PC" : null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate", "DWord", "2147483649", true), null, SIS);
            Add("updatesemreiniciar", "Update sem reiniciar sozinho", "Das 8h às 2h o Windows Update avisa e espera em vez de reiniciar no meio do jogo. Fora desse horário ele ainda pode reiniciar." + (WindowsHome() ? HOME : ""), "Claude", false, null,
                id =>
            {
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "SetActiveHours", "DWord", "1", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ActiveHoursStart", "DWord", "8", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ActiveHoursEnd", "DWord", "2", false);
            }, null, SIS);
            Add("updatedrivers", "Update sem trocar drivers", "O Windows Update para de instalar drivers por cima dos seus. " + (RadeonDeMesa(an) ? "Em placa AMD ele costuma trocar o driver novo por um antigo, e o painel da AMD para de abrir. " : "") + "Aparelho novo que você ligar pode precisar do driver do site do fabricante." + (WindowsHome() ? HOME : ""), "Claude", false, null,
                id => Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", "DWord", "1", false), RadeonDeMesa(an) && an.SemDriver.Count == 0 ? (bool?)null : false, SIS);
            Add("reservado", "Sem armazenamento reservado", "Libera os ~7 GB que o Windows guarda para atualizações. Só em SSD pequeno: não muda o FPS, e com o disco cheio a atualização do Windows pode falhar.", "Claude", false,
                build > 0 && build < 18362 ? "precisa do Windows 10 1903 ou mais novo" : null, Otim.ArmazenamentoReservado, false, SIS);
            Add("xbox", "Serviços Xbox desligados", "Login e nuvem do Xbox. Não dá FPS e impede de entrar no Game Pass, no Forza e em outros jogos da Microsoft: só para quem não joga nenhum. Fica fora da otimização automática.", "Claude", false, null, id =>
            {
                Core.SetServico(id, "XblAuthManager", 4); Core.SetServico(id, "XblGameSave", 4); Core.SetServico(id, "XboxNetApiSvc", 4);
                Core.Log("   XboxGipSvc mantido (controles de Xbox precisam dele)");
            }, false, SIS);
            Add("residentes", build > 0 && build < 22000 ? "Guardião residente" : Otim.CpuPequena(an) || an.Notebook ? "Guardião residente" : "Guardião e timer residente", build > 0 && build < 22000 ? "Depois que o Windows ou o driver de vídeo se atualiza, põe de volta o que a atualização desfez (registro, plano de energia, monitor e driver). O que você mudar nas Configurações fica como você deixou." : "Depois que o Windows ou o driver de vídeo se atualiza, põe de volta o que a atualização desfez (registro, plano de energia, monitor e driver); o que você mudar nas Configurações fica como você deixou." + (Otim.CpuPequena(an) || an.Notebook ? "" : " Também mantém o timer em 0,5 ms (vale nos jogos junto com 'Timer do sistema em 0,5 ms')."), "Claude", false, null, Otim.Residentes, null, SIS);

            // ---- Privacidade & Debloat (só registro e políticas: vale no Windows 10 e no 11; o que é de um só, o outro ignora) ----
            const string POL = @"SOFTWARE\Policies\Microsoft\Windows";
            Add("telemetria", "Telemetria no mínimo", "Diagnóstico no nível mínimo que a sua edição do Windows permite, sem pedidos de feedback nem envio de logs extras.", "Claude", false, Insider() ? "o Windows Insider precisa da telemetria completa" : null, id =>
            {
                Core.SetReg(id, "HKLM", POL + @"\DataCollection", "AllowTelemetry", "DWord", Otim.Win10 ? "1" : "0", false); // 1 = só o obrigatório: com 0 o Windows 10 pode esconder as atualizações de segurança estendidas
                Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", "DWord", Otim.Win10 ? "1" : "0", false);
                Core.SetReg(id, "HKLM", POL + @"\DataCollection", "DoNotShowFeedbackNotifications", "DWord", "1", false);
                Core.SetReg(id, "HKLM", POL + @"\DataCollection", "LimitDiagnosticLogCollection", "DWord", "1", false);
                Core.SetReg(id, "HKLM", POL + @"\DataCollection", "LimitDumpCollection", "DWord", "1", false);
                if (!Otim.Win10) Core.SetReg(id, "HKLM", POL + @"\DataCollection", "DisableOneSettingsDownloads", "DWord", "1", false); // no Windows 10 fica: é por aí que chega a configuração das atualizações estendidas
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", "DWord", "0", false);
            }, null, PRIV);
            Add("anuncioid", "Sem ID de anúncios", "Apps não recebem mais um ID para anúncios e o Windows não usa seus dados em \"dicas\".", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\AdvertisingInfo", "DisabledByGroupPolicy", "DWord", "1", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Policies\Microsoft\Windows\CloudContent", "DisableTailoredExperiencesWithDiagnosticData", "DWord", "1", false);
                Core.SetReg(id, "HKCU", @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", "DWord", "1", false);
            }, null, PRIV);
            Add("atividades", "Sem histórico de atividades", "O Windows para de registrar e enviar quais programas e arquivos você abre.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKLM", POL + @"\System", "EnableActivityFeed", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\System", "PublishUserActivities", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\System", "UploadUserActivities", "DWord", "0", false);
            }, null, PRIV);
            Add("digitacao", "Sem coleta de digitação", "O Windows para de enviar o que você digita e escreve à mão para \"melhorar o reconhecimento\".", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", "DWord", "1", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", "DWord", "1", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Input\TIPC", "Enabled", "DWord", "0", false);
            }, null, PRIV);
            Add("widgets", "Sem Widgets e Notícias", "Tira os Widgets (Win 11) e Notícias e Interesses (Win 10), que rodam o tempo todo e gastam RAM.", "Claude", false,
                build >= 22000 && PcFraco.Dw(@"SYSTEM\CurrentControlSet\Services\UCPD", "Start", 4) <= 1 ? "este Windows não deixa programa nenhum mudar isto. Tire em Configurações > Personalização > Barra de tarefas, ou remova 'Widgets' em Remover bloatware" : null, id =>
            {
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\Windows Feeds", "EnableFeeds", "DWord", "0", false);
                if (Core.Negados > 0) Core.Log("   neste Windows só você pode tirar os Widgets: Configurações > Personalização > Barra de tarefas > Widgets");
            }, null, PRIV);
            Add("copilot", "Sem Recall e Copilot antigo", "Desliga as capturas de tela do Recall e o Copilot embutido das versões antigas do Windows. O Copilot de hoje é um app: tire em Remover bloatware.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", "DWord", "1", false);
                Core.SetReg(id, "HKLM", POL + @"\WindowsCopilot", "TurnOffWindowsCopilot", "DWord", "1", false);
                Core.SetReg(id, "HKLM", POL + @"\WindowsAI", "DisableAIDataAnalysis", "DWord", "1", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", "DWord", "0", false);
            }, null, PRIV);
            Add("semapps", "Sem apps instalados sozinhos", "Bloqueia Candy Crush, TikTok e afins instalados sozinhos e o aviso de \"concluir a configuração\".", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKLM", POL + @"\CloudContent", "DisableWindowsConsumerFeatures", "DWord", "1", false);
                Core.SetReg(id, "HKLM", POL + @"\CloudContent", "DisableCloudOptimizedContent", "DWord", "1", false);
                string cd = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                foreach (var n in new[] { "OemPreInstalledAppsEnabled", "PreInstalledAppsEnabled", "PreInstalledAppsEverEnabled", "SilentInstalledAppsEnabled", "SubscribedContent-338387Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled" })
                    Core.SetReg(id, "HKCU", cd, n, "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", "DWord", "0", false);
            }, null, PRIV);
            Add("inventario", "Sem inventário de apps", "Interrompe a coleta da lista de programas instalados e o Programa de Experiência do Usuário.", "Claude", false, null, id =>
            {
                if (!Otim.Win10) // no Windows 10 as atualizações estendidas conferem o PC por aqui
                {
                    Core.SetReg(id, "HKLM", POL + @"\AppCompat", "AITEnable", "DWord", "0", false);
                    Core.SetReg(id, "HKLM", POL + @"\AppCompat", "DisableInventory", "DWord", "1", false);
                }
                Core.SetReg(id, "HKLM", POL + @"\AppCompat", "DisableUAR", "DWord", "1", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\SQMClient\Windows", "CEIPEnable", "DWord", "0", false);
            }, null, PRIV);
            Add("vozonline", "Sem voz online", "Sua voz não é mais enviada para a Microsoft (o ditado online para; o comando de voz local continua).", "Claude", false, null,
                id => Core.SetReg(id, "HKCU", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", "DWord", "0", false), null, PRIV);
            Add("buscanuvem", "Busca sem nuvem e destaques", "A busca do Windows fica sem os destaques do dia e sem arquivos da conta online (OneDrive). Os resultados da internet saem no cartão 'Menu Iniciar sem sugestões'.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsMSACloudSearchEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsAADCloudSearchEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\Windows Search", "AllowCloudSearch", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\Windows Search", "EnableDynamicContentInWSB", "DWord", "0", false);
            }, null, PRIV);
            Add("assistremota", "Sem Assistência Remota", "Ninguém consegue pedir para controlar este PC pela Assistência Remota do Windows.", "Claude", false, null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", "DWord", "0", false), null, PRIV);
            Add("sincronizacao", "Sem sincronizar na nuvem", "Tema, senhas do Windows e área de transferência deixam de ir para a conta Microsoft.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKLM", POL + @"\SettingSync", "DisableSettingSync", "DWord", "2", false);
                Core.SetReg(id, "HKLM", POL + @"\SettingSync", "DisableSettingSyncUserOverride", "DWord", "1", false);
                Core.SetReg(id, "HKLM", POL + @"\System", "AllowCrossDeviceClipboard", "DWord", "0", false);
            }, false, PRIV);
            Add("localizacao", "Sem localização", "Desliga a localização do PC. Clima, mapas e \"Localizar meu dispositivo\" deixam de saber onde você está.", "Claude", false, null,
                id => Core.SetReg(id, "HKLM", POL + @"\LocationAndSensors", "DisableLocation", "DWord", "1", false), false, PRIV);
            Add("edgefundo", "Edge sem rodar escondido", "O Edge para de abrir junto com o Windows e de continuar rodando depois de fechado.", "Claude", false, EdgeFalta(), id =>
            {
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", "DWord", "0", false);
            }, null, PRIV);
            Add("recentes", "Sem arquivos recentes", "O Explorador e o Iniciar param de guardar e mostrar os arquivos abertos por último, e o Explorador para de buscar arquivos do Office.com na internet a cada vez que abre.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowCloudFilesInQuickAccess", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs", "DWord", "0", false);
            }, false, PRIV);
            Add("dicasloja", "Sem dicas online nem Loja", "As Configurações param de baixar dicas da internet, e o \"Abrir com\" não oferece mais procurar um app na Microsoft Store.", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "AllowOnlineTips", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\Explorer", "NoUseStoreOpenWith", "DWord", "1", false);
            }, null, PRIV);
            Add("mapas", "Mapas sem baixar sozinhos", "O Windows para de baixar e atualizar mapas offline em segundo plano (internet e disco usados sem você pedir).", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKLM", POL + @"\Maps", "AutoDownloadAndUpdateMapData", "DWord", "0", false);
                Core.SetReg(id, "HKLM", POL + @"\Maps", "AllowUntriggeredNetworkTrafficOnSettingsPage", "DWord", "0", false);
            }, null, PRIV);
            Add("office", "Office sem telemetria", "Word, Excel e os outros param de mandar dados de uso para a Microsoft e de pedir avaliação e pesquisa. Os recursos online (salvar no OneDrive, corretor) continuam.", "Claude", false,
                !Extras.TemOffice() ? "o Office não está instalado" : null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Policies\Microsoft\office\common\clienttelemetry", "sendtelemetry", "DWord", "3", false);
                Core.SetReg(id, "HKCU", @"Software\Policies\Microsoft\office\16.0\common\feedback", "enabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Policies\Microsoft\office\16.0\common\feedback", "surveyenabled", "DWord", "0", false);
            }, null, PRIV);
            Add("edgeleve", "Edge sem barra e propaganda", "Tira a barra lateral (com o Copilot), o assistente de compras e as recomendações e avisos promocionais do Edge. Se você entrou no Edge com conta Microsoft, parte disso pode não valer.", "Claude", false, EdgeFalta(), id =>
            {
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "Microsoft365CopilotChatIconEnabled", "DWord", "0", false); // Edge 141 em diante: o botão do Copilot saiu da barra lateral
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "EdgeShoppingAssistantEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "ShowRecommendationsEnabled", "DWord", "0", false);
            }, null, PRIV);
            bool chrome = Extras.TemChrome(), brave = Extras.TemBrave();
            Add("navegadoresfundo", "Chrome e Brave fecham de vez", "Como no ajuste do Edge, o navegador fecha de verdade quando você fecha a janela, em vez de ficar gastando memória e CPU durante o jogo. O navegador passa a mostrar \"gerenciado pela organização\".", "Claude", false,
                !chrome && !brave ? "nem Chrome nem Brave estão instalados" : null, id =>
            {
                if (chrome) Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", "DWord", "0", false);
                if (brave) Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\BraveSoftware\Brave", "BackgroundModeEnabled", "DWord", "0", false);
            }, null, PRIV);
            Add("navegadorleve", "Navegador devolve a memória", "As abas que você não está olhando dormem e devolvem a memória para o jogo. Quando você clica nelas, elas carregam de novo. Vale para Chrome, Brave e Edge; aba tocando som não dorme. O navegador passa a mostrar \"gerenciado pela organização\".", "Claude", false, null, id => PcFraco.NavegadorLeve(id, an), PcFraco.PrecisaSysMain(an), PRIV);

            // ---- Limpeza (apaga de verdade; não tem desfazer) ----
            Add("limptemp", "Arquivos temporários", "Apaga o conteúdo das pastas TEMP do usuário e do Windows.", "Claude", false, null, Otim.LimparTemp, null, LIMP);
            Add("limpupdate", "Cache do Windows Update", "Apaga os arquivos de atualização que o Windows já baixou. Se alguma ainda não foi instalada, ele baixa de novo.", "Claude", false, null, Otim.LimparUpdate, null, LIMP);
            Add("limplixeira", "Lixeira e miniaturas", "Esvazia a lixeira e o cache de miniaturas do Explorador.", "Claude", false, null, Otim.LimparLixeiraThumbs, null, LIMP);
            Add("limpprefetch", "Cache de DNS", "Zera o cache de DNS (resolve site que não abre depois de trocar de rede). O prefetch fica: apagar deixa o PC mais lento.", "Claude", false, null, Otim.LimparPrefetchDns, null, LIMP);
            Add("limpentrega", "Atualizações compartilhadas", "Apaga as atualizações que o Windows guarda para repassar a outros PCs (Otimização de Entrega). Pode passar de alguns GB.", "Claude", false, null, Extras.LimparEntrega, null, LIMP);
            Add("limpdumps", "Despejos de memória e erros", "Apaga os arquivos que o Windows grava quando um programa ou o PC trava (MEMORY.DMP sozinho pode ter o tamanho da RAM).", "Claude", false, null, Extras.LimparDumps, null, LIMP);
            Add("limpdrivers", "Instaladores de driver antigos", "Apaga as pastas C:\\NVIDIA e C:\\AMD, onde os instaladores de driver se extraem e ficam esquecidos (1 a 2 GB cada). O driver instalado não é tocado.", "Claude", false, null, Extras.LimparDrivers, null, LIMP);
            Add("limpcomponentes", "Arquivos antigos do Windows", "Remove as versões de arquivos do Windows que as atualizações já substituíram (pasta WinSxS). Quem faz é o próprio Windows. Leva de 5 a 30 minutos.", "Claude", false, null, Extras.LimparComponentes, false, LIMP);
            Add("arrumardiscos", "Desfragmentar e otimizar discos", "Em HD, junta os arquivos espalhados: jogos e Windows carregam mais rápido. Em SSD, manda só o TRIM. O Windows escolhe o certo para cada disco. Em HD pode passar de uma hora.", "Claude", false, null, Extras.ArrumarDiscos, false, LIMP);
            Add("limpfivem", "Cache de servidores do FiveM", "Apaga os mapas, carros e roupas guardados de cada servidor que você visitou (pode passar de 20 GB). Também resolve textura sumindo e erro ao entrar. O próximo acesso a cada servidor baixa tudo de novo.", "Claude", false, FiveM.Motivo(), FiveM.LimparCache, false, LIMP);
            Add("limplaunchers", "Cache da Steam, Epic e Discord", "Apaga as imagens de loja e conversa que esses programas guardam e baixam de novo sozinhos (1 GB no PC de teste). Login, conversas e jogos ficam. Feche os programas antes.", "Claude", false, null, Extras.LimparLaunchers, null, LIMP);
            Add("limplogs", "Logs antigos do Windows", "Apaga os registros de manutenção e do Windows Update com mais de 7 dias (em alguns PCs passam de 1 GB). Os da última semana ficam.", "Claude", false, null, Extras.LimparLogs, null, LIMP);

            // o que já está ligado sempre pode ser desligado, mesmo que o motivo de "não se aplica" tenha surgido depois de aplicar
            // (ex.: monitor que já está na taxa máxima porque o app colocou)
            if (Otim.Est != null && Otim.Est.Ativos != null)
                foreach (var it in lista.Where(i => i.Motivo != null && Otim.Est.Ativos.Contains(i.Id))) it.Motivo = null;
            return lista;
        }

        // o que a otimização completa liga: tudo que se aplica ao PC e vem marcado por padrão (limpeza fica de fora)
        static bool RadeonDeMesa(Analise an) { return an.Amd && !an.Notebook && !an.GpuIntegrada && !AmdExtra.SemDriver(an); }
        public static List<Item> Recomendados(List<Item> todos)
        {
            return todos.Where(i => i.Motivo == null && !i.Acao && i.Id != "jogo" && !Arriscado(i.Id) && (i.Marcado ?? true)).ToList();
        }

        // os quatro botões de intensidade, cada um com tudo do anterior: 0 = poucas (só energia e placa de vídeo, sem driver nem overclock),
        // 1 = médias (mais rede, mouse, som e USB), 2 = recomendadas (tudo que faz sentido para o PC), 3 = todas (e o que muda a aparência do Windows)
        public static List<Item> DoNivel(List<Item> todos, int n)
        {
            if (n >= 3) return todos.Where(i => i.Motivo == null && UmClique(i)).ToList(); var r = Recomendados(todos); if (n == 2) return r;
            return r.Where(i => i.Id == "residentes" || i.Categoria == ENE || i.Categoria == GPU || (n == 1 && (i.Categoria == RED || i.Categoria == PER))).Where(i => n > 0 || (!EhDriver(i.Id) && !i.Id.StartsWith("afterburner"))).ToList();
        }

        // nunca entram num botão de 1 clique (Recomendado, Só jogos, Máximo), só ligando um por um:
        // nvidiamax: no CS2 deixou o 0,1% low 9% pior; gsync: limita o FPS 3 abaixo da taxa do monitor de propósito;
        // nvidiadlss: o modelo transformer é mais pesado que o antigo, então no mesmo modo de DLSS o FPS cai;
        // xbox: sem o serviço de login, Game Pass e Forza não abrem, e o FPS não muda; timerestavel: sem ganho medido, e núcleo que não descansa tira turbo dos outros;
        // fullscreen: troca o modo de tela de todos os jogos sem ganho medido; memoria: tira a compressão de memória sem ganho medido
        // Máximo e Só jogos: estes dependem do PC (disco, PC fraco) e só entram onde já vêm marcados
        static readonly HashSet<string> DEPENDE = new HashSet<string> { "fastboot", "hibernacao", "cs2leve", "unrealleve", "freiofundo", "semlaunchers", "discord", "nagle", "timer", "reabrirapps", "indexacao",
            "dnsseguro", "localizacao", "sincronizacao", "recentes", "updatedrivers", "focojogo", "throttling", "ndu", "sysmain", "autoplay", "barralimpa", "explorador", "menuclassico", "alttab", "reservado", "fth" }; // estes não dão FPS e mudam o uso do PC: só quem escolher
        public static bool UmClique(Item i) { return !i.Acao && i.Id != "jogo" && !Arriscado(i.Id) && (i.Marcado != false || !DEPENDE.Contains(i.Id)); }
        static readonly HashSet<string> ARRISCADOS = new HashSet<string> { "xbox", "timerestavel", "nvidiamax", "gsync", "nvidiadlss", "fullscreen", "memoria", "telaroblox", "cs2res", "cs2reflex", "cs2nucleos", "fivemleve", "fivemvisao240", "fivemvisao180", "compactarjogos" };
        // valem para cada jogo instalado: aplicar de novo pega jogo instalado depois e jogo que o app passou a conhecer
        static readonly HashSet<string> POR_JOGO = new HashSet<string> { "configjogos", "fpslivre", "gtafivem", "unrealleve", "jogosconhecidos", "jogosgpu", "throttlingjogos", "cs2cfg",
            "amddriver", "nvidiadriver", "chipsetamd" }; // e o driver: ligado não quer dizer que continua o mais novo
        public static bool DriverDeVideo(string id) { return id == "amddriver" || id == "nvidiadriver"; }
        public static bool EhDriver(string id) { return id == "amddriver" || id == "nvidiadriver" || id == "chipsetamd"; }
        public static bool PorJogo(string id) { return POR_JOGO.Contains(id); }
        public static bool Arriscado(string id) { return ARRISCADOS.Contains(id) || Piora.Tem(id); } // o que piorou neste PC também só entra pelo próprio cartão
    }
}
