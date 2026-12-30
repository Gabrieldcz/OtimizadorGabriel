# Otimizador Gabriel

Programa para Windows 10/11 (64 bits) que analisa o PC, aplica otimizações para jogos e mede antes e depois para mostrar o ganho real. Não instala nada.

## Versão 8.0

![Início](docs/inicio.jpg)

**App refeito por fora, com imagem do CS2 em todas as telas**
- **As opções soltas saíram da frente.** Você responde a duas perguntas e o app faz o resto:
  1. **Quantas otimizações você quer?** Poucas, Médias, Recomendadas ou Todas. Cada cartão diz quantas servem para aquele PC.
  2. **Como você quer a imagem do CS2?** Equilibrado, Competitivo ou FPS máximo.
- **Um clique em "Começar" faz o ciclo inteiro**: o app fecha os programas abertos, abre o CS2, mede o seu FPS, aplica, reinicia o PC, mede de novo e compara os dois. No fim, abre de novo o que tinha fechado.
- **O resultado do primeiro teste ocupa a tela, e nada muda no PC antes de você clicar em Continuar.** Aparecem o FPS médio, o 1% e o 0,1% mais baixos, os quadros lentos e a curva do FPS durante o voo. Quem parar por ali tem 2 horas para voltar sem medir de novo.
- **No fim, uma foto do CS2 dividida ao meio**: ANTES de um lado, em cinza, e DEPOIS do outro, em cores. Puxe a alça do meio para os lados: cada lado cresce com os seus números, e a curva mostra o FPS dos dois testes naquele ponto do voo. Também funciona com as setas do teclado. "Copiar imagem" leva a mesma comparação para o Discord.
- **O teste é o mapa de benchmark que a comunidade do CS2 usa.** É o [CS2 FPS BENCHMARK DUST2](https://steamcommunity.com/sharedfiles/filedetails/?id=3240880604), da FPSHEAVEN: a câmera voa sozinha pela Dust 2, com smoke, molotov, tiro e bomba, sempre pelo mesmo caminho. O app baixa o mapa pela Steam na primeira vez (27 MB), roda os voos e lê o resultado que o próprio jogo mostra no fim. Se o mapa não carregar, ele fecha o jogo e não aceita o número. Se outra janela passar na frente do jogo, repete o voo.
- **Os dois testes nas mesmas condições.** Os mesmos programas fechados, o mesmo caminho no mapa. Se algo ficou aberto em um e não no outro, o app avisa no resultado.
- **Mouse e teclado ficam travados durante o teste**, para nada mudar o número. Segurar Esc por 3 segundos cancela. Se o app fechar, a trava sai junto.
- **O PC reinicia sozinho 30 segundos depois de aplicar.** Dá para adiar com um clique.
- **Tela de trabalho nova**, com anel de progresso, as etapas do teste, cada ajuste aplicado aparecendo na lista e dicas de CS2. Ela continua lisa mesmo com o app ocupado aplicando.
- **Botões, cartões e trocas de página refeitos**, com luz que acompanha o mouse. As animações param com o app minimizado, atrás de outra janela ou com o jogo aberto. No teste do processador e da placa (uns 40 segundos) a tela também para, e mostra uma contagem: animada, ela mudava o resultado.
- **Config dos pros**: escolha um entre 31 jogadores, como FalleN, donk, ZywOo, KSCERATO, m0NESY e s1mple, e arraste a mira, o radar, o HUD, o viewmodel ou a sensibilidade dele para a sua configuração. Dá para misturar: a mira de um, o radar de outro.
  - Cada parte tem prévia antes de aplicar, e a sensibilidade é convertida para o DPI do seu mouse.
  - Até 5 perfis com nome, para trocar de um para o outro.
  - **Atualizar no jogo**: com o CS2 aberto, aplique no app e aperte a tecla escolhida (F8 de fábrica) para valer na hora. O app não pega tecla que você ou o jogo já usam.
  - O seu original fica guardado e volta com um clique.
- **Ranking** dos times (o oficial da Valve, mundo e Américas) e dos jogadores (Top 20 da HLTV), que se atualiza sozinho, com o escudo de cada time.
- **Notícias** da HLTV, da Dust2 Brasil e das atualizações do jogo.
- **Replay** (opcional, vem desligado): aconteceu algo que valia guardar, apertou **Ctrl+Shift+F10**, e os últimos minutos viram um vídeo MP4.
  - Guarda 30 segundos, 1, 2, 4, 8, 10, 15 ou 20 minutos, só dos jogos ou da tela toda.
  - Você escolhe a qualidade (720p, 1080p ou 1440p, a 60 quadros), o som (só do jogo, do PC todo ou nenhum), a tecla e a pasta. Os vídeos aparecem no app, prontos para assistir.
  - Quem grava é o gravador da própria placa de vídeo, em um programa separado e sem administrador. Nada é injetado no jogo e nada sai do PC. Tempo longo não ocupa a memória: fica num arquivo em roda no disco, de tamanho fixo, que some ao desligar. O app mostra o tamanho antes (2 minutos na qualidade normal: 371 MB).
  - Medido no PC de teste (Ryzen 7 5700X, RTX 5070, Windows 11), na qualidade alta em 1440p: 74 MB de memória, 3% de um núcleo do processador e 0,4 segundo para salvar.
  - Gravar custa um pouco de FPS em qualquer programa. No mesmo PC, em 1440p, com uma cena pesada e a placa no limite: de 274 para 264 FPS de média (-3,6%) e de 247 para 227 no 1% mais baixo (-8%). No Windows 10 deve custar mais, porque lá a imagem é copiada da tela inteira (a mesma cena perdeu 12% desse jeito). No CS2, onde o processador é o limite, quase não custou: 632 FPS gravando e 635 sem gravar no mapa de benchmark, dentro da variação do teste. Desligado, não custa nada: nem o programa fica aberto. Durante os testes de FPS, o replay para sozinho.
  - Precisa de placa com gravador próprio (NVIDIA, AMD ou Intel). Sem ele, o app avisa e não liga. No Windows 10 o som é sempre o do PC todo e, com o jogo em janela, o Windows desenha uma borda amarela em volta.
- **Continua em segundo plano**: ao fechar a janela, fica só um ícone perto do relógio, um programa separado que usa 3 MB de memória.
  - **A voz não trava.** Com um jogo na frente, o GABCORD, o Discord, o TeamSpeak e o Mumble passam na frente do próprio jogo na fila do processador. Medido com 2 núcleos cheios: a voz atrasava mais de 20 ms em 34% das vezes, e com a troca não atrasou nenhuma.
  - **O jogo fica com o PC.** Os programas de fundo cedem processador, placa e disco. 8 segundos depois de sair do jogo, tudo volta ao que era.
  - **Memória quase cheia** (mais de 85%): tira dela o que os programas parados estão segurando. Não mexe no jogo, na voz, no que está na sua frente nem no que é do Windows.
  - O ícone tem um menu: abrir o app, liberar memória agora, salvar o replay e sair. Para não usar, desligue em Ajustes > Continuar em segundo plano. **Voltar ao original** também tira.
- **Remover bloatware conhece mais apps e sabe o que você não usa.** São mais de 130 apps na lista, com Paint 3D, Edge Game Assist e as sobras do Copilot. Teams, Outlook, To Do, Vincular ao Celular, Spotify e outros agora entram nos sugeridos, mas só se nunca foram abertos ou estão sem uso há mais de 60 dias. O que você abriu há pouco sai da sugestão.
  - **OneDrive**: sem conta ligada, entra nos sugeridos e sai sem perguntar mais nada. Com conta, fica fora da sugestão. Se a Área de Trabalho ou os Documentos estão dentro dele, o app não oferece e explica o que fazer.
- **App bem mais leve**: fica pronto para usar em uns 2,5 segundos no PC de teste. A leitura das peças, que levava 7 segundos, agora leva menos de 1. Minimizado, usa 0% do processador e uns 10 MB de memória. O visual é o mesmo.
- **Trocar para uma intensidade menor** pergunta se você quer desligar o que ficou de fora. Cada ajuste volta ao valor original.
- **Queda de FPS**, **Ajuste fino**, **Limpeza**, **Resultados** e **Voltar ao original** têm uma tela cada, com um botão principal e um quadro que mostra o que ela faz.
- **Textos revisados no app inteiro**: concordância, plural e nomes iguais em todas as telas.
- Dá para desligar as animações em Ajustes.
- Tudo cresce e encolhe com a janela, sem cortar texto em tela pequena.
- Quem gosta de escolher um por um acha tudo em **Ajustes > Opções avançadas**: os interruptores, a busca e os testes manuais são os mesmos.

![Antes e depois](docs/comparacao.jpg)

A foto acima é um ciclo de verdade no PC de teste (Ryzen 7 5700X, RTX 5070, Windows 11), em 30/12/2026: de 595 para 635 FPS de média (+6,8%), com o 1% e o 0,1% mais baixos iguais. O undervolt estava ligado nos dois testes, então a diferença é só dos outros ajustes, e o PC não foi reiniciado entre eles. Em outro PC, o ganho pode ser maior, menor ou nenhum.

![Intensidade](docs/intensidade.jpg)

![Config dos pros](docs/pros.jpg)

![Replay](docs/clipes.jpg)

As otimizações são as mesmas da 6.3, então o FPS não muda só por atualizar. A exceção é o undervolt da RTX 5070 da Gigabyte: para esse modelo exato, o app agora monta a curva no MSI Afterburner. Medido nela, com a placa no limite: 27 W a menos e 4 graus mais fria que de fábrica, com 10% mais FPS. Quem já fez o próprio undervolt no Afterburner fica com ele. O app foi de 4 para 9 MB por causa das imagens, da fonte e dos programas do replay e do segundo plano.

As imagens do Counter-Strike 2 são © Valve Corporation, da página do jogo na Steam. Escudos e mapas são lidos do CS2 instalado no seu PC. As fotos dos jogadores vêm do Wikimedia Commons, com autor e licença em [`fotos/CREDITOS.txt`](fotos/CREDITOS.txt). Este app é independente: não tem ligação com a Valve, com a HLTV, com os times nem com os jogadores. Fonte Inter (licença OFL) e ícones Phosphor (licença MIT), com as licenças na pasta `fontes`.

## Versão 7.0

**App novo por fora, com o CS2 na frente**
- **"FPS no CS2"**: você escolhe um perfil, e o app mede o seu FPS, aplica, pede para reiniciar e mede de novo sozinho. No fim, os dois números ficam lado a lado.
  - **Equilibrado**: a imagem do CS2 fica como você deixou. Entram só os ajustes do Windows, da placa de vídeo e do jogo.
  - **Competitivo**: o Equilibrado e mais a imagem leve (sombras, texturas e efeitos no baixo). A resolução fica a sua.
  - **FPS máximo**: o Competitivo em 1280×960.
- Trocar para um perfil de imagem mais bonita devolve a imagem antes do teste. Assim o app não confunde a imagem melhor com piora de FPS.
- Os ajustes do CS2 também aparecem juntos nessa página, um interruptor para cada um.
- **"Jogar CS2"** no menu abre o jogo pela Steam, sem administrador. Abrir direto pela Steam dá no mesmo: os ajustes valem dos dois jeitos.
- **"Copiar imagem"** monta uma imagem com o seu FPS antes e depois, para colar no Discord. Só mostra o que foi medido no seu PC, e diferença dentro da variação normal aparece como "igual".
- Início com o seu resultado em destaque, menu separado em grupos e tema mais escuro.
- Quem não tem o CS2 não vê nada disso: o Início fala de todos os jogos. Recomendado, Só jogos, Máximo e Completa continuam iguais.

Esta versão muda a cara e o caminho do app. As otimizações são as mesmas da 6.3, então o FPS não muda só por atualizar.

## Versão 6.3

**Se o teste mostrar o jogo pior, o app desfaz**
- Se o teste DEPOIS mostrar o jogo pior, o app repete o teste. Confirmou, ele desliga um grupo de opções por vez até achar o que causou, liga de novo para ter certeza, deixa só isso desligado e diz o que foi. Não achou, volta tudo ao que era. No CS2 a procura começa sozinha; em outro jogo, clique em "Achar o que piorou". Antes, ele terminava com "Concluído!" mesmo com perda.
- FPS médio maior com quedas piores também conta como piora.
- O que piorou fica marcado e não volta sozinho: nem no 1 clique, nem pelo Guardião. Só no cartão. Trocou placa, processador ou driver, pode testar de novo.
- Quem já tem um DEPOIS pior guardado, de versão antiga, recebe a oferta de "Achar o que piorou" ao abrir.
- O 1 clique oferece medir o FPS no CS2, para quem tem o jogo. Sem teste de jogo, o app não tem como saber se o FPS piorou.
- **Overclock:** se o teste do app mostrar que a placa não ficou mais rápida que de fábrica, ele sai. Antes ficava. Sem como testar, sai na Radeon; na NVIDIA fica, e o app vigia se o driver cair. Quem já tinha ligado numa Radeon é conferido de novo; numa NVIDIA, desligue e ligue o cartão para conferir.
- Clicar em otimizar de novo depois de um resultado ruim não apaga mais a prova: o app oferece achar o culpado primeiro e guarda o ANTES de quando o jogo estava melhor.
- O teste DEPOIS começou 3 vezes e não terminou: o app pergunta se o PC travou e oferece desfazer tudo. Se o jogo não rodar no ANTES, ele avisa em vez de seguir calado.
- (Até a 7.0; na 8.0 o teste é o mapa de benchmark.) O teste do CS2 mede o FPS médio também com os bots parados. Com eles lutando, o número mudava quase 6% de uma abertura do jogo para outra sem nada ter mudado no PC, e o app podia dizer que piorou à toa. Com eles parados, mudou 1,4%. As quedas continuam medidas com eles lutando.
- O DEPOIS do CS2 dura mais, para ver a placa quente. Esquentou e a velocidade caiu: o overclock e o limite de energia voltam ao de fábrica naquele PC.
- **Processador de até 4 threads: o CS2 passa a rodar em prioridade normal.** A prioridade alta, que o app punha, piorava o jogo ali. Num Ryzen 7 5700X limitado a 4 núcleos, com programas no fundo e o ajustador do app desligado, a normal deu 2% mais FPS em duas sessões. No mesmo processador, com a placa também limitada, as opções que valem sem reiniciar tiravam 0,6% de FPS; agora, em duas sessões, FPS e quedas empatam com o Windows de fábrica. Não foi testado num processador de 4 threads de verdade. Com 6 e 8 núcleos não fez diferença. Quem já usa o app é corrigido ao abrir. GTA V, FiveM e os outros continuam na alta.
- O primeiro ANTES do PC fica guardado. Clicar em Máximo com tudo já ligado apagava essa comparação.

**"Meu FPS cai do nada" (página Teste)**
- Você liga, joga, e o app anota a cada segundo o FPS, a placa, a memória, o disco e os outros programas. Na volta ele diz a hora de cada queda e o que aconteceu junto: calor, falta de memória, outro programa, driver que caiu ou processador no limite. Se foi coisa que o app ligou, ele desliga. Só lê, não mexe no jogo e não envia nada. Num Ryzen 7 5700X, gravar não mudou o FPS.

**O app testa no seu PC**
- **"Testar neste PC"**, no cartão das opções de energia, prioridade, núcleos e programas de fundo, e **"Ajuste fino deste PC"**, na página Teste: ligam e desligam a opção com o CS2 aberto, alternando 8 vezes, e dizem se ela ajuda, atrapalha ou não faz diferença ali. Precisa do CS2 instalado.
- Novo cartão **"CS2: uma thread por núcleo"**, para processador com 8 núcleos ou mais e duas threads em cada um. Num Ryzen 7 5700X deu quase 4% de FPS em três sessões, com o 1% low 3% maior, contra a divisão de núcleos que o app usava antes. O jogo só prefere esses núcleos: se precisar, o Windows ainda usa os outros. Como pode não ajudar em outro processador, fica fora do 1 clique.
- No 1 clique, depois de cada grupo o app confere se internet, som, tela e serviços continuam bons. Quebrou, ele desfaz só o que causou.
- No fim, o app diz o que mais achou no PC, só quando há o que fazer: programa que gasta processador com o PC parado, driver que trava o processador por instantes e rede que perde pacote até o seu roteador.
- O resultado mostra se o PC passou a ligar mais rápido ou mais devagar, com o tempo que o próprio Windows registra.
- **"Conferir o que está valendo"** relê as opções ligadas. **"Copiar resultado"** monta um texto com peças, opções e números, sem nome, e-mail, pasta pessoal nem endereço de rede.

**Saiu do 1 clique**
- "Sem Inicialização Rápida" e "Sem hibernação": não há motivo para mudarem o FPS, e o PC demora mais para ligar. Quem já usa continua com elas; para voltar, desligue no cartão.

**Corrigido**
- O ajustador rodava com prioridade menor que a do jogo. Em processador de 4 threads, podia deixar programas soltos na placa de vídeo na hora da briga.
- Desligar uma regra de núcleos com o jogo aberto não devolvia os núcleos até o jogo fechar.
- PC desligado no meio do teste do CS2 podia deixar o seu limite de FPS trocado. Agora ele volta quando o app abrir.
- A página Inicialização mostrava medição de até 6 meses atrás como se fosse de agora.
- Arquivo de jogo preso por um instante pelo antivírus fazia o ligar ou o desfazer falhar. Agora o app insiste.
- O resultado do teste sumia da tela em 5 segundos. Agora ele fica aberto até você fechar.
- O PC não dorme nem apaga a tela enquanto o app mede ou aplica.
- Em tela pequena, botões da página Teste ficavam fora da janela.
- O zip leva o "Confiar no Otimizador Gabriel" corrigido, que avisa quando o Windows recusa o certificado.

**Não foi testado:** PC com placa Radeon, notebook de verdade, processador de 4 threads de verdade, a regra nova do overclock numa placa real e o reinício no meio do ciclo (simulado).

## Versão 6.2

**CS2 e atraso do mouse**
- Novo no Recomendado: **"CS2: taxa máxima do monitor"**. Em tela cheia, o CS2 usa a taxa gravada nele, e não a do Windows. Depois de trocar de monitor ou de resolução, ele pode ficar preso em 60 Hz. A 60 Hz cada quadro espera até 16,7 ms para aparecer; a 144 Hz, 6,9 ms. Se o jogo estiver abaixo do máximo que o monitor aceita naquela resolução, o app põe o máximo. Com dois monitores de taxas diferentes, fica como está (não dá para saber em qual o jogo abre).
- "CS2: resolução 1280×960" não troca mais a resolução quando o monitor não aceita 1280×960 na taxa atual (o jogo cairia para 60 Hz).
- O ajustador que fica rodando no jogo não solta e prende os programas de fundo a cada Alt+Tab rápido: só solta depois de 8 s fora do jogo.
- Ele também não briga mais, a cada 2 s, com a afinidade ou a prioridade escolhida por outro programa (Process Lasso, por exemplo). Trocar as threads de núcleo o tempo todo dá engasgadas. Se o valor voltar ao padrão do Windows, como o CS2 faz uns 10 s depois de abrir, o ajustador põe de novo.

**Bugs corrigidos**
- Overclock NVIDIA: se o Afterburner tivesse gravado uma curva de clock (Aplicar ou Salvar nele), uma queda do driver não baixava o overclock de verdade. Agora a curva sai junto.
- Driver novo da NVIDIA ou da AMD podia deixar o monitor em 60 Hz quando o Windows trocava a numeração das saídas. Na AMD, também quando a instalação falhava.
- Uma queda do vídeo integrado da Intel baixava o overclock da placa dedicada.
- Desligar o perfil da NVIDIA gravava um valor fixo onde antes estava o padrão do driver.
- Quadro RTX 4000/5000 (antigas) recebiam o ajuste de DLSS das RTX 40/50, que pesa nelas.
- Driver AMD: placa nova podia baixar primeiro o pacote das Polaris/Vega, para só depois ser recusado.
- Teste do CS2: o jogo era fechado à força 5 s depois do "quit", e as configs dele podiam ser cortadas. Agora espera até 60 s.
- Desligar o FPS destravado com o FiveM aberto podia perder o fivem.cfg original.
- Uma biblioteca da Steam com erro escondia os jogos das outras.
- "Jogos menores no disco": jogo com anticheat aberto não era visto como aberto. Agora o app só pede o nome do processo, sem tentar ler a memória do jogo.
- Desligar o último item do ajustador o fechava à força, e os programas de fundo ficavam freados.
- Reaplicar um item já ligado que falhava apagava as regras dele (o "Discord leve" ficava sem efeito).
- Ao desligar um item da NVIDIA, o ajustador podia repor o perfil logo depois.
- O plano de energia "original" podia ser o próprio plano do app, e desligar não voltava ao Equilibrado.
- Um app velho esquecido em Downloads rebaixava o guardião e as ferramentas. O guardião da versão anterior não roda mais depois de atualizar.
- O backup e o estado que sumiam numa gravação cortada pelo antivírus voltam da cópia de segurança.
- PC com 64 threads: o último núcleo ficava fora do jogo. Acima de 64, a afinidade não é usada.
- Ferramenta da NVIDIA travada (driver se instalando) ficava pendurada e parava o ajustador.

## Versão 6.1

**Teste antes e depois, agora obrigatório**
- Clicou em qualquer opção de otimizar (1 clique, "Ativar todas", um interruptor, jogos novos ou remover bloatware), o app faz o **teste ANTES** primeiro. Cancelou o teste, nada é aplicado. Com um ANTES já feito para aquelas mudanças, as próximas entram na hora.
- Depois que o PC reinicia, o app **abre sozinho** e faz o **teste DEPOIS**. Ele espera o Windows terminar de carregar (no mínimo 2 minutos desde a entrada, com processador e disco quietos) para o resultado ser justo, e espera também se houver jogo em tela cheia.
- O teste mede 3 vezes a latência do processador e da memória, o timer do Windows, a placa de vídeo e as interrupções dos drivers. **FPS de jogo** só entra quando há jogo escolhido: o CS2 mede sozinho, e nos outros use "Completa com FPS" (pede F10 dentro do jogo).
- O que tira a força da comparação aparece junto do resultado: PC ocupado, um teste na bateria e outro na tomada, ANTES feito com reinício pendente.
- Limpezas, desfazer, desinstalar programas e a página Inicialização não fazem teste.
- "Desligar" com a Inicialização rápida do Windows não reinicia de verdade. O app percebe e pede para usar Reiniciar.

**Bugs corrigidos**
- O gráfico da placa de vídeo ao vivo dizia sempre "o Windows não informa este dado" (desde a 6.0).
- O app decidia se o PC tinha reiniciado pelo relógio. Em placa-mãe com a bateria gasta ele errava.
- Overclock que a placa recusou na hora ficava gravado **sem nunca passar pelo teste de estabilidade**. Agora o guardião testa quando o valor entra, e desce se a placa errar.
- Trocar uma NVIDIA por outra deixava o overclock "ligado" sem valer, reabrindo o Afterburner a cada vez que o PC ligava. Agora o cartão avisa e recalcula.
- Instalação do driver NVIDIA que falhava deixava o Afterburner fechado e, às vezes, o monitor em 60 Hz.
- "Soltar o freio do PC" não religava a compressão de memória quando o SysMain estava desligado.
- Desligar "HAGS e Modo de Jogo" ou "Jogos na placa dedicada" apagava o HDR Automático que você ligou depois. Desligar o perfil da Radeon passava por cima do que você mudou no Radeon Software.
- PC com **duas contas**: desfazer na conta errada perdia o valor original. Agora cada ajuste sabe de quem é.
- "Discord leve" derrubava a chamada em que você estava. Agora pede para sair dela antes.
- Otimização que entra só em parte mostra o motivo no cartão. Antes ia só para o registro. Config de jogo e do CS2 que não gravou não aparece mais como ligada.
- Dois monitores: se o Windows trocar a numeração das saídas, o app acha o monitor certo pelo modelo. Placa de rede renomeada também volta ao original.
- Clicar no Recomendado de novo, com tudo já ligado, não pede mais reinício à toa.
- Windows 10: mais uma tarefa e uma política que as atualizações estendidas (ESU) podem usar ficam de fora.

## Versão 6.0.1

Correções em cima da 6.0, com o que mudou nos jogos em 2026 conferido arquivo por arquivo.

**PC fraco que vem da 5.9.9 ou antes**
- "Discord leve" ficava ligado em processador de até 4 threads, mesmo já tendo saído do Recomendado: vídeo e tela compartilhada do Discord caíam no processador que o jogo precisa. Agora ele volta a usar a placa de vídeo sozinho, e o app espera se você estiver em chamada.
- O serviço que conta o uso de dados (Ndu) também volta: desligá-lo não dava FPS e parava a tela de uso de dados do Windows.
- O app avisa quando a versão nova devolve ajustes antigos e o PC precisa reiniciar.

**FPS destravado**
- **GTA V Enhanced**, **Forza Horizon 6**, **Deadlock**, **Euro Truck 2**, **American Truck** e **Minecraft Bedrock** têm um limite de FPS próprio além do V-Sync, e ele continuava ligado. Agora sai também.

**Configs leves que não estavam pegando**
- **Dota 2** e **Deadlock** mudaram a pasta da configuração, e o Dota passou a gravar liga/desliga de outro jeito. O app acompanha os dois.
- **Rainbow Six** e **Apex** mudaram o nome de várias opções. **Roblox** guarda a qualidade em dois lugares, e o app só baixava um.
- **GTA V e FiveM**: a escala de quadro de 1,25x e de 2,5x (desenha o jogo maior que a tela) agora também sai.
- **GTA V Enhanced**: quem usava essa escala ficava com metade da resolução depois da 6.0. Conserta sozinho ao abrir.
- **Project Zomboid** em PC fraco fica sem poças.
- Quem já usa "Configs leves", "FPS destravado" ou "GTA V e FiveM" recebe essas correções ao abrir a 6.0.1, com o jogo fechado. O que você mudou no jogo depois continua como você deixou.

## Versão 6.0

Versão de correções: o app inteiro foi revisado, arquivo por arquivo, e cada otimização também.

**Steam**
- **A Steam não some mais da inicialização.** Três opções causavam isso: "Launchers só quando você abrir" tirava a Steam de abrir com o Windows, "Desligar mais rápido" dava só 2 segundos para ela fechar, e o reinício pelo app fechava os programas à força, às vezes no meio de uma atualização. O app não apaga a Steam, mas o resultado parecia isso.
- **O Iniciar volta a achar a Steam e os outros programas.** O app desligava os apps em segundo plano e, em PC fraco, a indexação: sem eles a busca do Windows pode não mostrar programa instalado. Os dois saíram do Recomendado e voltam ao original sozinhos. "Sem indexação de busca" continua no app, só para quem quiser.
- "Desligar mais rápido" e "Steam leve" **saíram do app**. Quem usava não precisa fazer nada: ao abrir a 6.0, esses ajustes voltam ao original sozinhos, e a Steam volta a abrir com o Windows.
- Se o `steam.exe` sumir do disco de verdade (antivírus), o Início avisa, e diz qual detecção do Defender mexeu nele quando houver registro.

**Servidor de FiveM com telagem**
- Servidor que faz vistoria no PC costuma exigir certos serviços do Windows ligados, e pode punir quem está com eles desligados. O app desligava três: PcaSvc, DiagTrack e, em PC com bastante memória, o SysMain. **Não desliga mais, e eles voltam sozinhos em quem já usou** (reinicie o PC depois de abrir a 6.0). Não davam FPS.
- O Início avisa se algum desses serviços estiver desligado por outro programa.

**Driver da AMD**
- A placa é achada pelo código dela, não pelo nome. RX 580, 570, 480 e parecidas recebem o pacote certo (Polaris/Vega), e o Windows 10 também.
- O download continua de onde parou se a internet cair, confere a assinatura da AMD e o espaço em disco antes.
- Se o instalador da AMD falhar ou travar, o app instala o driver pelo próprio Windows, e confere a versão que ficou. Conferido com o pacote real da AMD; a instalação em si ainda não foi testada num PC com Radeon.
- Se o driver entrar e o painel da AMD (Adrenalin) não, o cartão avisa e o app tenta de novo depois do reinício, no máximo duas vezes por versão.
- "AMD sem telemetria" desligava uma tarefa que o próprio instalador da AMD usa, e isso podia deixar a instalação seguinte sem o painel. Corrigido, e a tarefa volta em quem já tinha usado.
- Depois do driver novo, o app espera o reinício e então termina sozinho o overclock e o perfil da Radeon. Se faltar o painel, ele fica por último: você não espera um segundo reinício para ter o ganho.

**Overclock**
- Travou no teste ou deu tela azul de vídeo? Ele baixa um degrau antes de aplicar de novo e guarda o que a sua placa aguentou.
- Só aprova o que o driver aceitou de verdade. Troca de placa zera o aprendizado.

**FPS**
- "Discord leve" em processador de 12 threads ou mais prendia o Discord justamente no núcleo que atende a placa de vídeo. Agora ele fica em todos os outros.
- Configs dos jogos só diminuem: nenhuma opção sobe um gráfico que você já tinha baixado. GTA V Enhanced e Minecraft 1.21.11 entram.
- "Jogo na frente, resto devagar" freia também o Windows Update, reconhece mais jogos e emuladores, devolve tudo depois de uma queda de luz e desiste de jogos em que o anti-cheat não deixa mexer. Quem está com o microfone aberto (chamada no navegador, na Steam, no WhatsApp) continua com o processador livre (só cede a placa de vídeo), então a voz não picota. O navegador que o próprio jogo abre também não.
- Prioridade Alta do jogo medida no FiveM em PC fraco simulado (4 núcleos, com outros programas abertos): 60,3 FPS contra 56,6 na prioridade normal (+6,5%).
- "Monitor na taxa máxima" agora pergunta se a imagem apareceu e volta sozinho em 20 segundos se ninguém responder (cabo ou adaptador fraco deixava a tela preta).
- O Wallpaper Engine não é mais tratado como jogo: ele disputava a placa de vídeo com o jogo de verdade.
- "Minecraft turbinado" usa a versão e a pasta de mundos que você joga. Quem joga por último com mods próprios (Forge, Fabric...) ou em versão antiga, como a 1.8.9, fica de fora: abrir um mundo desses no perfil novo estragaria o mundo.
- Processador de até 4 threads que já usava a 5.9.9: o timer de 0,5 ms, o Nagle desligado e os pacotes de rede um a um voltam ao original sozinhos, porque gastavam o processador que o jogo precisa. Em notebook, só o timer.
- "Update sem trocar drivers" entra no Recomendado em PC de mesa com Radeon: o Windows Update costuma trocar o driver novo da AMD por um antigo.
- "Sem SysMain" saiu do 1 clique em todo PC, e fica indisponível até 16 GB de memória: é ele que liga a compressão que evita o jogo ir ao disco.
- "Placa de rede sem economia" só aumenta os buffers da placa de rede, nunca diminui. E não desliga mais a divisão de pacotes feita pela própria placa (LSO), que a Microsoft recomenda deixar ligada.
- "Plano de energia máximo": em Intel com núcleos P e E, os núcleos P também param de estacionar. Antes só os outros.
- "Configs leves nos jogos": no Rocket League os raios de luz não desligavam, porque o nome estava errado. O cartão agora diz em quais jogos a mudança aparece.
- Vários cartões prometiam mais do que o Windows entrega (Copilot, busca, USB, Windows Home). Os textos foram corrigidos com a documentação da Microsoft.
- "Sem Power Throttling" saiu do 1 clique: ele soltava os programas de trás para disputar o processador com o jogo. Os jogos continuam livres desse freio por "Jogos sem Power Throttling".
- Em Intel com núcleos P e E e em Ryzen X3D de dois blocos, o app não prende mais o jogo em núcleos escolhidos: o Windows faz isso melhor.
- "CS2: config competitiva" não passa mais por cima do que você já definiu no seu autoexec, e desligar devolve também o que o CS2 tinha guardado em cada conta (`rate`, `fps_max`, avatares...). Saiu a linha que fazia o corpo do inimigo cair mais tarde. Em processador de até 4 threads, som com a folga normal, para não estalar. Cinco linhas que só repetiam o padrão do jogo saíram: elas desfaziam o que você escolhia no menu.
- "Sem Fault Tolerant Heap" só entra no 1 clique quando o Windows marcou mesmo algum jogo seu, e diz qual.
- Fortnite: o app não força mais o DirectX 11, que saiu do jogo em abril de 2026. O modo Desempenho continua ligado e o jogo escolhe o DirectX.
- G-SYNC: com ele desligado, o limite e o V-Sync que você escolher no painel da NVIDIA ficam como estão.
- "GTA V: sem a travada do som" passa a valer no modo história também em placa AMD, Intel ou em NVIDIA que já tinha limite próprio. Depois de uma queda de luz com o GTA Online aberto, o limite temporário sai sozinho.
- Processadores Intel novos com núcleos intercalados: os programas de trás vão para os núcleos econômicos que o Windows aponta, e não mais pela posição.
- Aviso para Ryzen em Windows 11 antigo, sem a atualização que acelera o processador em jogos.

**Guardião**
- Depois de uma atualização do Windows ou do driver, refaz tudo e tenta de novo no próximo logon o que falhou. Fora isso, o que você mudar nas Configurações, no painel da NVIDIA ou no Radeon Software fica como você deixou, inclusive a taxa do monitor. Monitor trocado não recebe a taxa do antigo.

**App**
- Quando algo falha, o cartão diz o motivo. O 1 clique completa o que ficou pela metade.
- Saíram do 1 clique, porque não dão FPS ou incomodavam: "Sem notificações do Windows" (calava WhatsApp e e-mail), barra de tarefas, Explorador, menu clássico, Alt+Tab, AutoPlay, espaço reservado e uso de rede por app. Continuam no app para quem quiser.
- As notificações do Windows e a foto da tela de bloqueio voltam sozinhas em quem tinha usado o 1 clique.
- "Serviços opcionais" não desliga mais o controle dos pais.
- Windows 10: a telemetria mínima fica ligada, porque as atualizações de segurança estendidas dependem dela.
- Aparelho sem driver no PC aparece na verificação, com o que fazer.
- Fechar no meio termina o passo atual antes de sair, em vez de deixar pela metade.
- O plano de energia não muda mais quando o PC dorme ou apaga a tela.
- O monitor de CPU, RAM e GPU do Início ficou bem mais leve e, com duas placas, mostra a mais usada em vez de somar.
- Notebook sem bateria (ou com ela morta) é reconhecido como notebook: não recebe mais plano de energia nem overclock de PC de mesa.
- Teste de FPS esquecido aberto não deixa mais a gravação de eventos do Windows ligada, o que pesava em cada quadro. O teste do CS2 só começa se souber devolver o seu limite de FPS.
- "Hora do jogo" avisa antes de fechar o navegador (texto não enviado se perde) e não abre navegador que só rodava escondido.
- "Discord leve": desligar devolve só a opção que o app mudou e reabre o Discord.
- "Serviços inúteis desligados" não mexe mais no serviço de impressão, e ele volta em quem tinha perdido: sem ele o Windows não instala uma impressora comprada depois.
- "Sem VBS/HVCI" em notebook com rosto ou digital protegidos pelo Windows desliga só a Integridade de Memória.
- Política do navegador ou do Windows que você apagar não volta mais sozinha no logon.
- Em tela pequena ou com dois monitores, a janela abre inteira e centralizada.
- FiveM que mudou de pasta: a citizen massinha vai junto, e desligar devolve os arquivos originais.
- A config de um jogo não fica mais cortada se faltar luz bem na hora de gravar.
- "Filmes e TV" não é mais sugerido para remoção no Windows 10, onde é ele que abre os vídeos.
- A página Inicialização agora mostra também os apps da Microsoft Store que abrem com o Windows (WhatsApp, Teams, Spotify da Loja), e "Launchers só quando você abrir" cuida do Teams e do Spotify da Loja.
- Instalou o Valorant ou o FACEIT depois de ligar "Sem VBS/HVCI"? O Início avisa qual cartão desligar se o jogo não abrir.
- Fechar o app no meio de um download cancela o download.
- Limpeza de temporários não apaga pasta com arquivo mexido hoje.
- O teste de FPS mede o jogo certo quando o launcher usa o mesmo programa (TLauncher), e conta travada de mais de 2 segundos.
- "Sem VBS/HVCI" não desliga a virtualização de quem usa emulador de Android.
- Notebook: o app não faz mais overclock nem instala o Afterburner (calor e limite de energia comem o ganho); USB e timer ficam como o Windows usa, para não gastar bateria. Ryzen X3D de notebook com dois blocos de núcleos é reconhecido.
- O teste mede a placa dos jogos em PC com duas placas, e não apaga a medição antiga se o antivírus tiver removido as ferramentas.
- Desfazer devolve também tarefas do Windows que já existiam e ajustes de rede com o adaptador desligado.

## Versão 5.9.9

- **FiveM: citizen massinha** mais leve, sem mexer na distância em que jogadores e carros aparecem (conferido de dia e de noite, até 250 m): o mapa não é mais desenhado de novo para o reflexo, a sombra fica só de perto e o mapa vai até 1,5 km. Medido dentro do FiveM em PC fraco simulado (4 núcleos a 1,7 GHz), contra a 5.9.8:

  | | 5.9.8 | Agora |
  |---|---|---|
  | Dirigindo na cidade | 73,5 FPS | 76,7 FPS (+4%) |
  | Rua com 110 pessoas e 110 carros | 67,7 FPS | 69,8 FPS (+3%) |

  Já usava? Desligue e ligue de novo o cartão. Servidor com modo puro ignora a citizen.
- **FiveM: ver jogadores até 240 m** e **até 180 m** (novos, opcionais, só em PC fraco, desligados de fábrica e fora dos botões de 1 clique): o normal do jogo é desenhar gente até 300 m. Encurtar isso alivia o processador, mas quem está mais longe não aparece, então não servem para sniper nem tiro de longe. Vão por cima da citizen massinha, uma distância por vez, e desligar volta aos 300 m. Medido no mesmo PC fraco simulado:

  | | Citizen massinha | Até 240 m | Até 180 m |
  |---|---|---|---|
  | Dirigindo na cidade | 76,7 FPS | 79,9 FPS (+4%) | 83,3 FPS (+9%) |
  | Rua com 110 pessoas e 110 carros | 69,0 FPS | 73,3 FPS (+6%) | 75,4 FPS (+9%) |

  Conferido na tela: com 240 m a pessoa aparece a 200 m e não aparece a 250 m; com 180 m, aparece a 175 m e não aparece a 200 m. Carro aparece a 250 m nos três casos; com 180 m, não aparece mais a 300 m. Prédios e objetos ao longe também ficam mais simples. Não medido numa RX 580 nem dentro de servidor.
- **Correção**: a lista do que o app pôs na citizen agora é gravada de uma vez só. Se o PC cair no meio, a citizen que a pessoa tinha continua guardada.

## Versão 5.9.8

- **GTA V: sem a travada do som** (novo): no GTA V Legacy, acima de uns 150 FPS, o motor de som para a tela por instantes. Medido no benchmark do próprio jogo (RTX 5070, Ryzen 7 5700X, 1440p, perfil forte do app; 6 rodadas com o conserto e 2 de cada um dos outros):

  | | FPS médio | 0,1% low | Pior quadro |
  |---|---|---|---|
  | Sem o conserto | 155 | 8 a 12 | 235 ms |
  | Modo história, com o conserto | 164 a 168 | 69 a 83 | 14 a 24 ms |
  | BattlEye ligado (GTA Online), placa NVIDIA | 150 | 71 a 76 | 15 a 20 ms |

  No modo história, sem o BattlEye, o app tira a espera do som com o jogo aberto, como o FiveM já faz de fábrica. Com o BattlEye ligado ele não encosta no jogo: o driver da NVIDIA segura só o GTA em 170 FPS enquanto ele está aberto. Os números do Online vêm do mesmo benchmark com esse limite; dentro de uma partida ainda não foi medido. Placa AMD com o BattlEye ligado fica de fora.
- **Perfil da NVIDIA vigiado**: se outro programa apagar o perfil do driver, ele volta em segundos. Mudar uma opção no painel da NVIDIA não é desfeito durante o uso; quando o Windows liga, o guardião confere tudo de novo, como sempre.
- **HWiNFO fora do jogo** (novo): com o HWiNFO instalado, ele fecha quando qualquer jogo está na frente e reabre depois. Com ele aberto, o CS2 perdeu cerca de 7% no 0,1% low; no GTA V não fez diferença.
- **FiveM**: "FPS destravado" tira também o teto de 188 FPS do motor de som, pela opção do próprio FiveM. Ainda sem medição dentro dele.
- **Correções**: o HWiNFO não abre mais junto com o Windows para quem usava a otimização do jogo; "Desfazer tudo" fecha o ajustador antes de mexer no driver.

## Versão 5.9.7

- **Jogo na frente, resto devagar**: os programas de fundo ganham um instante na placa a cada 2 segundos (eram 6). O FPS do jogo ficou igual nos testes, e um vídeo aberto ao lado passa bem menos tempo parado. Num dos testes da 5.9.6, com a placa no limite, o vídeo do navegador não voltou sozinho depois do jogo; se acontecer, recarregue a página.
- **Ganho medido no uso comum**: Minecraft com um vídeo 1080p no navegador ao lado e a placa no limite (RTX 5070 presa em 600 MHz), de 506 para 541 FPS (+7%) e 1% low de 273 para 330 (+21%). No CS2, com a placa no limite e um programa desenhando atrás: +3,7% de FPS e +12% no 1% low. Com a placa folgada não houve diferença provada.
- **Correções**: "Sem VBS/HVCI" que só anotou a escolha continua sem pedir reinício depois de reabrir o app; o aviso de reinício pendente não some com um acerto do relógio; jogo aberto por um launcher que ficou freado é solto também.

## Versão 5.9.6

A placa de vídeo fica para o jogo:
- **Jogo na frente, resto devagar**: os programas de fundo agora cedem também a placa de vídeo, não só o processador. No pior caso medido (RTX 5070 presa em 600 MHz, um programa desenhando atrás), o Minecraft foi de 226 para 524 FPS e o 1% low de 82 para cerca de 130. Com a placa folgada, não houve diferença provada no CS2. Entra sozinho no Recomendado de PC fraco; nos outros, é só ligar. Discord, OBS e a sobreposição da Steam ficam de fora.
- **Minecraft Java, WoW e jogos da Microsoft Store** passam a ser reconhecidos como jogo na tela, mesmo em janela.
- **O que segura o seu FPS** (novo, opcional): mede enquanto você joga quanto da placa foi do jogo e quanto foi de cada programa aberto, e o Início diz o que limitou. Só lê, e nada sai do PC.
- **Roblox em resolução menor** (novo, opcional): com o Roblox em tela cheia, o monitor desce para perto de 720p sem perder Hz e volta sozinho. Testado a troca da tela; o ganho dentro do Roblox ainda não foi medido.
- **Path of Exile 1 e 2 e World of Warcraft** em "FPS destravado"; Path of Exile e Roblox (PC fraco) em "Configs leves". Ainda sem medição de FPS dentro deles.
- **Minecraft com Java 25**: o perfil turbinado usa cabeçalhos compactos, com 18% menos memória em uso e o mesmo FPS. Ajuda quem tem 8 GB.
- **Jogos na placa dedicada**: jogos da Microsoft Store entram pela identidade do pacote, que não muda quando o jogo atualiza.
- **Sem VBS/HVCI**: com WSL2, Docker ou Hyper-V desliga só a Integridade de Memória e deixa o resto funcionando. Se já está tudo desligado, anota a sua escolha, sem reiniciar, para o Windows Update não ligar sozinho.
- **Avisos novos**: Roblox ou WSL/Docker segurando memória escondidos, e atualização do Windows 11 para PC de 8 GB.
- **Desfazer** algo que depende de reinício agora avisa que falta reiniciar. Se o ajustador for fechado à força no meio do jogo, os programas de fundo voltam ao normal depois da partida seguinte.

## Versão 5.9.5

Funcionar igual no Windows 10 (21H2/22H2 e LTSC), não só no 11:
- **Driver mais novo (NVIDIA e AMD)**: o extrator do Windows 10 não abre o pacote do driver; agora o app usa o 7-Zip do PC ou baixa o 7zr.exe oficial do GitHub do 7-Zip, conferido pelo SHA-256.
- **HAGS e Modo de Jogo**: no Windows 10 só grava o que existe nele (HAGS a partir da 2004; jogos em janela é só do 11), e o texto diz isso.
- **Modo de energia**: confere se o Windows aceitou; se não aceitou, o item não fica ligado.
- **Textos do Windows 10**: guardião residente (o timer de 0,5 ms só chega nos jogos no 11) e barra de tarefas (no 10 some a Cortana).
- **Edge** não instalado (LTSC 2019): os itens dele mostram o motivo em vez de aplicar sem efeito.
- **Remover bloatware sem Microsoft Store**: avisa que o app não volta e não mostra Reinstalar.

## Versão 5.9.4

Rodada de caça de bugs (só correções):
- **Nunca limitar FPS**: Minecraft Bedrock vai para ilimitado (antes 250) e Rust para -1 (sem limite na Unity; antes 0, valor inválido).
- **Guardião**: não desliga de novo o VBS que a pessoa religou; não apaga o Auto HDR da página de Gráficos; no G-SYNC (opcional) acompanha a taxa do monitor e devolve V-Sync e limite se o G-SYNC sair.
- **Desfazer**: SysMain volta ao tipo de início exato; regra de rede do jogo específico é apagada; Minecraft turbinado em outra versão não deixa pasta; "Desfazer todas" avisa quando alguma não voltou; jogos Unreal abertos (Tekken 8, Lies of P) não têm a config regravada por cima.
- **Jogos na placa dedicada**: a varredura não perde o jogo quando uma subpasta dá erro (Game Pass); Crash Bandicoot e Dispatch não são mais filtrados; Epic e Riot com ProgramData fora do C:.
- **Análise**: APU Ryzen (680M, 780M, 8060S) e Arc do Core Ultra não viram "a placa"; aviso de RAM no mesmo canal certo nos Intel 12ª-14ª; sem XMP em notebook; chipset AMD só para Ryzen; Afterburner e MSI fora do vídeo integrado.
- **Ferramentas**: Profile Inspector confere o SHA-256 publicado; GameTuner só reabre o HWiNFO que ele fechou; Hora do jogo não abre o navegador duas vezes; cancelar teste fecha a gravação de eventos.

## Versão 5.9.3

- Depois do aviso de espera pelo guardião, a janela abre na frente das outras.
- **Radeon**: depois de instalar o driver novo numa placa que não tinha a interface do perfil (ex.: RX 580 com driver antigo), o app lembra de reiniciar e ligar "Radeon: perfil de FPS"; se o driver ainda não responde (instalado e sem reiniciar), a mensagem diz que é só reiniciar, e nada é mudado.

## Versão 5.9.2

- **Guardião**: só reaplica as otimizações com o app fechado; o que a pessoa desfez no app não volta sozinho por cima. Com o app aberto no logon, espera ele fechar (até 10 min) em vez de pular; isso vale também para o overclock seguro, que baixa o degrau quando o driver de vídeo caiu. Os jogos novos continuam entrando na placa dedicada no logon.
- **Aviso de espera**: quem abre o app enquanto o guardião confere o PC vê um aviso pequeno, e a janela abre sozinha quando ele termina.
- **Radeon com driver antigo** (como a RX 580 com driver de 2022): o cartão do perfil de FPS indica ativar "AMD: driver mais novo", reiniciar e abrir o app de novo.

## Versão 5.9

- **Aviso de BIOS (só recomenda)**: PC de mesa com o vídeo do processador ligado à toa, com o monitor já na placa de vídeo (como um i5-3330S com RX 580): o app explica como deixar 'Init Display First' em PEG e desligar o 'Internal Graphics', o que libera a RAM reservada para ele e tira dele qualquer programa. Não aparece se houver um segundo monitor no vídeo integrado.
- **Guardião**: jogo ou emulador instalado depois de ligar "Jogos na placa de vídeo dedicada" ou "Jogos sem Power Throttling" entra sozinho no próximo logon (o Roblox, que muda de pasta a cada atualização, perdia a placa dedicada). Ele só percorre as pastas de jogo que ainda não viu, em modo de fundo, para não pesar no HD; download pela metade é visto de novo depois, e com o app aberto fica para o próximo logon.
- **Jogos na placa de vídeo dedicada** e **Jogos sem Power Throttling** agora pegam também os jogos de GOG, Ubisoft Connect, EA app, Battle.net e Xbox (Game Pass) e os emuladores (RetroArch, PCSX2, RPCS3, Dolphin, Ryujinx, Yuzu, Citra, Cemu, PPSSPP, DuckStation, BlueStacks, LDPlayer, MuMu, Nox, MEmu, GameLoop e outros), achados pela lista de programas instalados e pelos atalhos, mesmo os portáteis. Vale para PC de mesa e notebook com duas placas (vídeo do processador + placa de vídeo) e entra no Recomendado.
- **Otimizar um jogo específico**: o .exe escolhido (jogo ou emulador) também vai para a placa dedicada quando o PC tem duas.
- **Plano de energia**: o vídeo Intel fica em "Máximo desempenho" (vinha em Equilibrado; no notebook com placa dedicada fica como está), e no notebook AMD híbrido a opção "Switchable Dynamic Graphics" fica em "Maximizar desempenho". Só quando o driver tem a opção.
- **Radeon: perfil de FPS** desliga o Enhanced Sync, que é um tipo de V-Sync (e confere de novo o V-Sync, que o driver religa quando ele sai), e fora de PC fraco liga o Radeon Anti-Lag (menos atraso entre o mouse e a tela, como a baixa latência da NVIDIA; em PC fraco ele tiraria FPS). Já usava esse cartão? Desligue e ligue de novo.
- **Jogos conhecidos turbinados**: 20 emuladores ganham a mesma prioridade alta dos jogos (no Android, a janela e a máquina virtual).
- **Avisos novos**: emulador de Android com a virtualização desligada na BIOS (roda bem mais lento), e o aviso do cabo na placa-mãe agora indica a placa dedicada até trocar o cabo.

## Versão 5.8.1

- **FiveM: citizen massinha** (opcional, para PC fraco; era "citizen leve"): luz chapada e imagem limpa, noite um pouco mais clara, quase sem grama e entulho, sem chuva caindo, brilho nem reflexo na água, render mais curto, carros e pessoas simples mais cedo. Os valores ficam dentro do que o próprio jogo usa em algum clima ou interior.
- **GTA V Legacy e FiveM em PC fraco**: o perfil de FPS agora vai ao mínimo, com sombra desligada, textura lisa, menos carros e pessoas e distância curta. O Enhanced e os PCs médios e fortes continuam como antes.
- Já tinha ligado na 5.8? Desligue e ligue de novo os dois cartões. O FPS destas mudanças ainda não foi medido.

## Versão 5.8

- **Remover bloatware** (antes "Apps do Windows"): o app conhecia 39 itens da Loja e agora conhece mais de 120, incluindo apps da HP, Dell, Lenovo, Acer, ASUS, MSI e Samsung. Também mostra componentes antigos do Windows (Gravador de Passos, WordPad, Fax...) e programas que vêm de fábrica ou entram com outros instaladores (McAfee, Norton, WildTangent, Web Companion...). Só aparece o que está no PC.
- **O que foi removido não fica mais guardado**: a cópia que o Windows mantém para contas novas e atualizações grandes sai junto.
- **Botão Reinstalar**: apps voltam pela Microsoft Store e componentes pelo Windows Update. Programas comuns abrem o próprio desinstalador.
- **Obter Ajuda** saiu dos sugeridos: os solucionadores de problemas do Windows 11 abrem por ele.
- **Opções cruzadas entre si**: todas foram comparadas duas a duas, em PC forte, PC fraco e notebook. "Serviços Xbox desligados" saiu do botão Máximo (não dá FPS e impedia de entrar no Game Pass e no Forza) e "Timer estável" saiu do Recomendado e do Máximo (sem ganho medido). Quem já tinha ligado continua com elas até desligar no cartão.
- **Config do CS2** soma ao seu autoexec em vez de trocar o arquivo, e desligar tira só a parte do app.
- **Otimizar um jogo específico** não mexe mais no processo de jogos conhecidos com anti-cheat: usa só a prioridade do Windows e a rede.

## Versão 5.7.1

- **Desfazer mais firme**: no Far Cry 5, ajuste novo no fim da linha também volta; em jogos com arquivo por seções, a mesma chave em duas seções não se mistura, e seção renomeada pelo jogo também volta.

## Versão 5.7

- **Farming Simulator 22 e 25** em "Configs leves" e "FPS destravado", com as escalas do menu do próprio jogo: grama, luzes com sombra e, no PC fraco, distância e retrovisores. O limite de FPS sobe até 240 no 22 e até 120 no 25.
- **Aviso de disco com erro** agora diz qual é o disco e ignora pen drive, HD externo e disco virtual que já foram tirados. Antes eles geravam alarme falso.

## Versão 5.6

- **Jogos novos com 1 clique**: instalou um jogo depois, ou o app passou a conhecer mais jogos? Uma faixa no topo mostra quais estão sem os ajustes que você já ligou, e o botão aplica só neles. O que você mudou nos outros fica, e "Agora não" dispensa o aviso.
- **BeamNG.drive** entrou em "Configs leves" e "FPS destravado": reflexos, desfoque e sombras mais leves, com os nomes e valores da tabela do próprio jogo. No PC fraco também saem o reflexo dinâmico e os retrovisores, que fazem o processador desenhar a cena de novo.
- **Desfazer mais firme**: seção ou ajuste que o jogo criou depois da otimização também volta ao valor original, inclusive em backup feito por versão anterior.

## Versão 5.5

- **Cartões sem espaço vazio**: cada linha tem a própria altura, e cabem mais otimizações na tela. A busca (Ctrl+F) acha pelo nome do jogo.
- **Aviso novo no Início**: o app lê as configs e diz quais jogos deste PC estão com V-Sync ou limite de FPS ligado. Só leitura.
- **Assetto Corsa** nas configs leves e no FPS destravado. Os espelhos continuam ligados, com menos detalhe; resolução e detalhe do mundo ficam.
- **Skyrim Special Edition e Fallout 4** nas configs leves. A trava de 60 FPS deles fica, porque sem ela a física quebra.
- **Project Zomboid** vem preso em 60 FPS e agora vai a 244, o máximo que ele aceita. A água e as poças ficam mais leves e, no PC fraco, também o vento e a sombra dos corpos.
- **Assassin's Creed Odyssey e Valhalla** nas configs leves e no FPS destravado. **Far Cry 5** e **Black Flag Resynced** só no FPS destravado.
- **Jogos conhecidos turbinados**: de 45 para 104 jogos. Se já estava ligado, desligue e ligue de novo para pegar os novos.
- **Desfazer mais certeiro** quando a pessoa ou o jogo mexe no arquivo depois.
- A simulação e a auditoria não fecham mais o MSI Afterburner.

## Versão 5.4

- **Wi-Fi sem picos no jogo** (novo): com o jogo na tela, o Wi-Fi para de procurar outras redes e usa o modo de baixa latência do driver. Usa a API do Windows e não grava nada: saiu do jogo, volta sozinho. Testado com um driver simulado; ainda não num Wi-Fi de verdade.
- **Euro Truck Simulator 2 e American Truck** nas configs leves: escala, retrovisores, sombras, reflexos e grama, conforme o PC. Só reduz; conferido em dois arquivos reais do jogo, sem medir FPS.
- **Um jogo travado não para os outros**: se o arquivo de um jogo estiver preso ou numa pasta protegida pelo Windows, o app avisa e segue para o próximo. Arquivo com acento em codificação antiga volta byte a byte.
- **PUBG, Marvel Rivals, Escape from Tarkov e Call of Duty** (Warzone e os de 2019 para cá): o app lê a config e diz o que mudar no menu do jogo. Ele **não escreve** nesses arquivos, porque as regras deles não deixam. Até a 5.3 o app mexia no PUBG ("FPS destravado" e "Jogos Unreal mais leves") e no Marvel Rivals ("Configs leves" e "FPS destravado"): quem ligou pode desligar e o arquivo volta como era.
- **Dead by Daylight** vai a 120 FPS, o máximo que o jogo aceita. Antes só um dos dois valores mudava e o limite de 60 continuava valendo.
- **Rust** nas duas: efeitos, grama, sombras de luzes e qualidade de malha; a distância de visão não muda.
- **Cyberpunk 2077** nas duas: baixa sombras, névoa, nuvens, reflexos e Ray Tracing usando a lista de valores que o próprio jogo grava no arquivo; textura, DLSS/FSR e resolução ficam como estão.
- **Valheim** nas configs leves e no FPS destravado. O jogo guarda os gráficos no registro do Windows; se você mudar algo no menu dele depois, o app respeita.
- **GTA San Andreas online**: o SA-MP vem travado em 50 FPS de fábrica e agora vai a 90, o máximo que ele aceita; o MTA perde o V-Sync que vem ligado e ganha config leve.
- **EA SPORTS FC, Forza Horizon 6, War Thunder, Dota 2 e Rainbow Six** nas configs leves e no FPS destravado. No FC sai primeiro o que a própria EA classifica como mais pesado (cabelo em fios e sombreamento). Testado em arquivos reais, sem medir FPS.
- **Jogos conhecidos turbinados**: de 27 para 45 jogos e o executável certo do Apex (DX12), do Rainbow Six e do Call of Duty, que tinham mudado de nome. As regras de rede são criadas de uma vez (26 em 3 s) e desfazer não deixa chave vazia no registro.
- **Red Dead Redemption 2** nas configs leves, e **Red Dead 2, The Witcher 3 e Black Ops 3** no FPS destravado. Só reduz, e desfazer volta o arquivo idêntico. Ganho de FPS ainda não medido.
- **Exame**: avisa se a NVIDIA está gravando o jogo sem parar (Replay Instantâneo) ou com a sobreposição ligada, se o notebook está na bateria e se o cabo de rede caiu para 100 Mbps.

## Versão 5.3

- **GTA V e FiveM: perfil de FPS** (novo): ajusta os gráficos do Legacy, do Enhanced e do FiveM em três níveis, conforme o PC. Só baixa o que pesa; o original fica guardado.
- **FiveM: citizen leve** (hoje "massinha"; novo, opcional, para PC fraco): gerada na hora a partir dos arquivos originais, conferidos por SHA-256, só diminuindo números. Menos grama e entulho, sombra mais curta, sem raios de luz. A citizen de antes volta ao desligar. Servidor com modo puro ignora a pasta. Ainda não medida dentro do FiveM.
- **Minecraft turbinado** (novo): um perfil a mais no launcher oficial com Fabric, Sodium e outros mods de desempenho, conferidos por SHA-512. Minecraft 1.21.11, mesma cena, 4 núcleos: +77% de FPS e +81% de 1% low com o processador no limite (2 rodadas); +33% e +30% com a placa presa em 600 MHz (3 rodadas).
- **Radeon: perfil de FPS** (novo): pela API oficial da AMD (ADLX), desliga Chill, limite de FPS, V-Sync e suavização forçados e, em PC fraco, limita a tesselação a 8x. Cada opção é relida do driver e volta ao desligar. Testado com um driver simulado; ainda não numa Radeon de verdade.
- **Jogos menores no disco** (novo, opcional): para HD ou SSD quase cheio. Compactação transparente do Windows só nos arquivos que encolhem: 16,0 → 12,6 GB no Sons Of The Forest, 2,2 GB a menos no PEAK. Conteúdo conferido por SHA-256 e desfazer exato. Ainda não testado num HD de verdade.
- **Jogos Unreal mais leves** (novo, opcional): nos jogos feitos na Unreal (menos PUBG, Marvel Rivals, Valorant e Fortnite), baixa sombras, iluminação global, reflexos, efeitos e folhagem. Só reduz, e volta ao desligar. Ganho de FPS ainda não medido.
- **Aplicar de novo** guarda o que você mudou no jogo desde a última vez, e desligar devolve isso.
- **FPS destravado** também em Rainbow Six Siege, Dota 2, Euro/American Truck, FiveM e BlueStacks. No Valorant e no Overwatch o app só lê a config e avisa onde tirar o limite no menu do jogo.
- **Limpezas novas**: componentes antigos do Windows, desfragmentação/TRIM e cache de servidores do FiveM.
- **Programas pesando** (novo): o Início mostra o que gasta processador e memória por trás do jogo, e a página Inicialização mostra quanto cada programa pesou ao ligar o PC, medido pelo próprio Windows.
- **Left 4 Dead 2, Portal 2 e outros da Source antiga** entram no FPS destravado e nas configs leves.
- **Soltar o freio** acha memória virtual no HD ou pequena demais e jogo em modo de compatibilidade.
- **Cache da Steam, Epic e Discord** (limpeza nova): 1 GB no PC de teste, sem tocar em login nem conversas.
- **Os residentes do app são leves**: ajustador e timer juntos usam 1,5 MB de memória e 0,2% de um núcleo.
- **Serviços do Windows agrupados** (novo): menos processos em PC com até 12 GB de RAM.

## Versão 5.2.2

Corrige a 5.2: religar o overclock logo depois de desligar não apaga o perfil; "Máximo" e "Só jogos" não baixam a imagem do CS2 em PC forte nem deixam o boot lento em PC com HD; desfazer "Configs leves" e "FPS destravado" juntos no Fortnite e no Marvel Rivals volta a config original; item de jogo não aparece ativado se nada mudou; launcher religado fica ligado; a placa volta ao valor de fábrica antes de desinstalar o Afterburner.

## Versão 5.2

Rodada de uma noite pensada em todo tipo de PC, com atenção ao fraco (4 núcleos, 8 a 12 GB de RAM, RX 580). Só entrou o que passou no teste.

- **FPS destravado nos jogos** (novo): tira o V-Sync e o teto de FPS que o próprio jogo gravou. Roblox (60 → 240), Minecraft, LoL, CS2, Apex, GTA V, Rocket League e jogos em Unreal. A qualidade da imagem não muda.
- **Overclock que se confere**: depois de aplicar, o app lê na placa se entrou, testa a estabilidade e baixa sozinho se a placa errar ou o driver cair. Desfazer volta a placa aos valores de fábrica na hora. Tabela nova para GTX 750 e 900. Nas Radeon, confere pela velocidade antes e depois.
- **Afterburner sem winget**: se o winget faltar, baixa do endereço oficial e só roda se o SHA-256 bater.
- **Perfil NVIDIA relido do driver**: cada opção vale por si. Os drivers da série 621 não têm mais o Low Latency Ultra, e o app avisa.
- **CS2: imagem leve** (novo): cerca de +40% de FPS e +30% de 1% low contra o médio, com a placa presa em 600 MHz para imitar uma fraca.
- **CS2: resolução 1280×960** e **CS2: FPS acima da latência** (novos, opcionais, fora dos botões de 1 clique): +28% de FPS contra 1080p e, sem o Reflex, +11 a 18% de 1% low e até +17% de FPS (três sessões). A primeira perde nitidez, a segunda aumenta um pouco o atraso do mouse.
- **Atalho "Hora do jogo"** (novo): fecha navegador, nuvem e torrent antes de jogar e reabre tudo depois. Com 4 núcleos, programas pesados abertos custaram 22% do FPS no CS2.
- **Navegador leve e Steam leve** (novos): abas paradas dormem; a Steam devolve uns 50 MB da placa de vídeo e 40 MB de RAM.
- **Launchers só quando você abrir** (novo): Steam, Epic, EA, Ubisoft, Battle.net, Riot, Spotify e Teams saem da inicialização do Windows.
- **Soltar o freio do PC** (novo): desfaz ajustes ruins de outros otimizadores. Com menos de 16 GB o SysMain fica ligado, porque é ele que liga a compressão de memória.
- **Exame de saúde**: avisa processador freado por calor, disco com erro, memória instável, disco do Windows cheio, jogo no HD com SSD sobrando e limite de FPS esquecido no driver NVIDIA ou no Radeon Software, e Steam gravando os jogos em segundo plano.
- **Erros de montagem**: avisa se o cabo do monitor está na placa-mãe ou se a placa de vídeo está num slot de poucas pistas.
- **Desfazer mais cuidadoso nos jogos**: volta só as linhas que o app mudou; teclas e sensibilidade trocadas depois ficam. Dá para desligar uma otimização sem perder as outras do mesmo jogo.
- **RX 400/500, Vega e Radeon VII**: o app acha e instala o driver do ramo próprio da AMD.
- **`--auditar=arquivo.txt`**: liga cada item de registro no Windows de verdade, relê, desfaz e confere se voltou igual. Achou dois itens que o Windows recusava em silêncio; agora o app avisa.

Testado e deixado de fora: limitar o FPS em processador fraco (o 1% low caiu de 17% a 31%).

## Versão 5.1

Os botões Recomendado, Só jogos e Máximo não ligam mais o que pode deixar o jogo pior: "NVIDIA: desempenho máximo" (0,1% low 9% pior no CS2), "G-SYNC no ponto certo" (limita o FPS de propósito), "DLSS mais novo" (o modelo transformer é mais pesado), "Tela cheia otimizada" e "Kernel fixo na RAM" (sem ganho medido). Eles continuam no app para ligar um por um.

## Versão 5.0

Rodada de 8 horas de pesquisa e testes A/B num PC real (Ryzen 7 5700X + RTX 5070). Cada teste no CS2 usa a mesma cena (Mirage, câmera presa, 10 bots) na ordem A B B A B A A B. O ganho só conta acima do ruído e com todos os pares na mesma direção.

- **Teste de FPS automático no CS2**: no Teste de desempenho, "Usar o CS2 (mede sozinho)" abre o jogo, entra no mapa com bots, prende a câmera e mede 3 trechos de 25 s, sem F10. Também mede o uso da placa de vídeo e diz quem limita o FPS: o processador ou a placa.
- **Novo item "NVIDIA: G-SYNC no ponto certo"**: V-Sync no driver + limite 3 FPS abaixo do Hz, só quando o monitor tem G-SYNC/VRR.
- **Resizable BAR em qualquer placa**: AMD e Intel Arc agora também são conferidas (antes era só NVIDIA).
- **Notebook**: avisos de bateria, Economia de energia ligada na tomada, Dynamic Boost (NVIDIA) ou Intel DTT com erro, MUX/Advanced Optimus e memória em canal único com vídeo integrado.
- **Vídeo integrado reconhecido direito**: Core Ultra, Arc 140V, Radeon 780M/890M/8060S e Ryzen com "RX Vega 11 Graphics".
- **NVIDIA**: otimização encadeada no automático (forçada ligada piorou o 1% low em 3,9%); "desempenho máximo" saiu do Recomendado (piorou o 0,1% low em 9%); aviso de limite de FPS global esquecido.
- **Plano de energia**: preferência de energia e teto também nos núcleos de desempenho (Intel híbrido); Intel Arc sem forçar a economia do PCIe desligada.
- **Afterburner**: sensores no máximo 1 vez por segundo e sem a checagem de acessibilidade.
- **VRR do Windows** liberado desde o Windows 10 1903.
- **Confirmado no teste**: plano do app +10% de FPS contra o Equilibrado, núcleos acordados +4%, Game DVR desligado +3%, prioridade do jogo (GameTuner) P99 3,8% melhor, overclock +10–11% na placa (no CS2 deste PC quem limita é o processador). Neutros: Modo de Jogo, tela cheia exclusiva forçada, timer de 0,5 ms com FPS livre, Power Throttling no PC de mesa, filtragem de textura em desempenho.
- **Revisão do código novo**: o teste do CS2 tira o limite de FPS do driver só durante a medição e devolve depois, guarda o fps_max da pessoa, abre a Steam sem administrador e avisa quando ANTES e DEPOIS foram medidos de jeitos diferentes.

### Versão 4.9

- **20 funções novas**, cada uma conferindo antes se serve para o PC: PC sem acordar de madrugada, memória virtual e TRIM ligados de volta quando foram desligados, Defender com varredura em prioridade baixa, indexação que espera o jogo, sem reabrir programas ao ligar, DNS só pela rede certa (opcional), Alt+Shift sem trocar o teclado no jogo, sem janela ao ligar pen drive, Alt+Tab só com janelas, Chrome e Brave sem rodar escondidos, Edge sem barra lateral e propagandas, Explorador sem recentes e nuvem (opcional), sem dicas online, mapas sem baixar sozinhos, Office sem telemetria e 4 limpezas (atualizações compartilhadas, despejos de memória, instaladores de driver e logs antigos).
- **Autoteste opção por opção**: cada função é ligada sozinha, conferida e desfeita antes do teste com todas juntas.

### Versão 4.8

- Revisão completa: Low Latency Ultra na NVIDIA, trilinear corrigido, detecção do Hyper-V corrigida, VBS protegido com Vanguard/FACEIT, Intel híbrido com Power Throttling só nos jogos, GameTuner longe de jogos com anti-cheat de kernel.

### Versão 4.7

- DLSS mais novo (modelo transformer) em todo jogo nas RTX, configs de desempenho em 7 jogos, chipset AMD automático, X3D de dois CCDs no plano Equilibrado e dicas de RAM em canal único e PBO.

### Versão 4.6

- Driver AMD Adrenalin mais novo automático (assinatura e placa conferidas, sem telemetria) e "AMD sem telemetria".
- Notebook: plano de energia separado para tomada e bateria, Modo de energia em Melhor desempenho, jogos na placa dedicada e sem Power Throttling.
- Cache de shaders preservado, sem Fault Tolerant Heap, USB sem economia no PC de mesa; MMCSS com o limite de rede no padrão.

### Versão 4.5.1

- Driver NVIDIA instalado antes de tudo que mexe na placa; taxa do monitor protegida depois da instalação e a cada logon.

### Versão 4.5

- **Driver NVIDIA mais novo** baixado do site oficial, com assinatura conferida, e instalado sozinho (driver, áudio HDMI e PhysX; as configurações do painel ficam).
- **Painel NVIDIA e Profile Inspector** com perfil de desempenho máximo; o Profile Inspector fica instalado com o perfil do app.

### Versão 4.4.3

- **Overclock ligado no Recomendado**: um clique e a placa já fica com o valor do modelo dela, aplicado sozinho a cada boot.

### Versão 4.4.2

- **Tudo automático no boot**: overclock e limite de energia entram sozinhos a cada vez que o Windows inicia e depois de suspender; o cartão do overclock sozinho já deixa o Afterburner abrindo com o Windows.
- **Overclock nas AMD**: memória +1 a +6% por modelo (RX 9000 a RX 5000) e núcleo +3% nas RX 400/500, calculado sobre o clock de fábrica da própria placa.

### Versão 4.4.1

- **Overclock por modelo**: um valor para cada placa NVIDIA da RTX 5090 à GTX 1050 (47 modelos), com uns 70% do que cada uma costuma aguentar.
- **AMD**: limite de energia conforme a série (RX 7000 +15%, 7600 XT +20%, RX 9000 +10%).
- **Intel Arc**: o app explica que o Afterburner só monitora essas placas.

### Versão 4.4

- **MSI Afterburner configurado sozinho** em NVIDIA e AMD: instala pelo winget se faltar, abre com o Windows e sobe o limite de energia até onde a placa aceita (menos RTX 4090/5090, pelo conector 12VHPWR).
- **Overclock automático por modelo** (RTX 50 a GTX 10), com margem abaixo do típico de cada série; AMD fica só com a energia; notebook fora.
- **Monitor na taxa máxima** que ele aceita.
- **Revisão completa** das otimizações para qualquer PC (detecção de placa, disco, notebook e idioma; X3D, Wi-Fi, QoS, timer, VRR, Game Bar, Update) e remoção do que piorava ou era mito.

### Versão 4.3.2

- **Correção**: o guardião (que reaplica as otimizações ao entrar no Windows) nunca grava nada no modo simulação.

### Versão 4.3.1

- **Início redesenhado**: o medidor de nível não sobrepõe mais o texto e a ficha do PC mostra cada peça com ícone, valor em destaque e detalhe numa linha própria (2 colunas quando cabe).

### Versão 4.3

Novidades da 4.3:

- **20 otimizações novas** (68 no total), cada uma conferindo antes se serve para o PC: placa AMD ou NVIDIA, Windows 10 ou 11, se já está feito e se o recurso está em uso. Quando não serve, o cartão fica indisponível com o motivo.
  - Energia: relógio do sistema no padrão (tira o HPET forçado).
  - GPU & Jogos: sem Game Bar, NVIDIA sem telemetria, AMD sem ULPS.
  - Rede: sem monitor de uso de dados (Ndu).
  - Periféricos: sem atalhos de acessibilidade no jogo.
  - Interface: barra de tarefas limpa, explorador prático, menu do botão direito completo (Windows 11).
  - Sistema: desligar mais rápido, sem registrar último acesso, Update sem reiniciar sozinho, Update sem trocar drivers, sem armazenamento reservado.
  - Privacidade: sem inventário de apps, sem voz online, busca sem nuvem, sem Assistência Remota, sem sincronizar na nuvem, sem localização.
- **Visual em qualquer tela**: menu que cabe em tela pequena e com escala de 125%/150%, blocos e cartões com altura conforme o texto, seta dos blocos ao lado do título e botões que descem de linha quando não cabem. A conferência visual aceita `--escala=1.5` e `--tamanho=1024x600`.

### Versão 4.2

Cada otimização tem um interruptor: ligou, aplica na hora; desligou, volta só aquela.

Novidades da 4.2 (privacidade e debloat, para Windows 10 e 11):

- Categoria **Privacidade**: telemetria no mínimo, sem ID de anúncios, sem histórico de atividades, sem coleta de digitação, sem Widgets/Notícias e Interesses, sem Copilot e Recall, sem apps instalados sozinhos e Edge sem rodar em segundo plano. Só registro e políticas, com backup e desfazer como o resto; o que é de uma versão só do Windows a outra ignora.
- **Rede**: Otimização de Entrega sem enviar atualizações para outros PCs.
- **Sistema**: serviços Xbox desligados (opcional; o serviço dos controles continua ligado).
- Página **Apps do Windows** (debloat): lista os apps desnecessários instalados na conta, com ícone, e remove um a um ou os sugeridos de uma vez. Remove todas as versões do pacote e confere se saiu; reinstala pela Microsoft Store.

Novidades da 4.1.1:

- Janela sem a barra de título do Windows: o app ocupa a janela toda, com botões próprios de minimizar, maximizar e fechar. Arrastar pelo topo move a janela (com encaixe nas bordas da tela) e clique duplo maximiza.

Novidades da 4.1:

- **Início** com o nível de otimização (anel) e **desempenho ao vivo**: uso de CPU, RAM e GPU em gráficos do último minuto.
- **Busca** no topo do menu (Ctrl+F) que acha otimizações de todas as categorias, sem ligar para acento.
- Página **Inicialização**: programas que abrem com o Windows, com ícone, fabricante e um interruptor cada. Usa as mesmas chaves do Gerenciador de Tarefas (`StartupApproved`), então nada é apagado.
- Aviso deslizante no canto ao terminar cada ação, botão **Cancelar** nos testes e ganho em selos coloridos no resultado.
- Aviso de versão nova publicada aqui no GitHub.

Correções da 4.1:

- desfazer confere se cada item voltou mesmo; o que não voltou continua no backup e aparece como ativo;
- backup e estado gravados de forma atômica (arquivo temporário + cópia `.bak`), sem corromper se o PC desligar no meio;
- a análise não chuta quando não consegue ler algo (notebook, SSD, WSL/Hyper-V, impressoras): o item fica indisponível com o motivo;
- tarefas do Windows já desligadas e hibernação já desligada não entram no backup à toa;
- configurações da NVIDIA só mudam se o valor original foi lido, e voltam ao padrão do driver ao desfazer;
- abrir o app duas vezes traz a janela já aberta; a pasta de dados fica protegida contra alteração por usuários comuns; avisa se o app foi aberto com outra conta de administrador;
- o registro (`log.txt`) é rotacionado ao passar de 2 MB.

### Versão 4.0

Interface refeita do zero.

- Menu lateral com as categorias: Energia & CPU, GPU & Jogos, Rede, Periféricos, Interface, Sistema e Limpeza, cada uma mostrando quantas estão ativas.
- Tela **Início** com a ficha do PC e a otimização com 1 clique: **Recomendado**, **Só jogos**, **Máximo** e **Completa com teste**.
- Página **Teste de desempenho**: Medir ANTES e Medir DEPOIS (sistema e, se quiser, FPS de um jogo com F10). Ganhos dentro da variação normal aparecem como "≈ (ruído)".
- Página **Backup e registro**: Desfazer tudo, ponto de restauração, pasta do backup e o registro de tudo que o app fez.
- Ponto de restauração do Windows antes da primeira mudança e backup do valor original de cada coisa alterada.
- Um guardião mantém as configurações depois de reiniciar ou atualizar o Windows.

Correções desta versão para quem abria em outro PC e via vários erros antes de o programa rodar:

- as ferramentas de medição dependiam de uma DLL do compilador (`libwinpthread-1.dll`) que só existia no PC onde foram compiladas; agora são compiladas sem depender dela;
- qualquer erro do PowerShell na análise do PC (por exemplo, impressora com o Spooler parado) estragava a leitura da análise inteira; agora cada item é lido separado e, se o PowerShell falhar, o básico vem direto do Windows;
- erros inesperados vão para o registro em vez de abrir a janela de exceção do .NET.

O que ele **não** faz de propósito: não mexe no arquivo de paginação, não desliga o Defender nem a Segurança do Windows, não desliga o Superfetch em HD e não mexe na BIOS (só avisa quando XMP/EXPO ou Resizable BAR estão desligados).

O passo a passo completo está em [`LEIA-ME.txt`](LEIA-ME.txt).

## Download

Baixe a versão pronta em **[Releases](../../releases)**.

## Compilar

Fonte em C# 5 / .NET Framework 4.8 (já vem no Windows 10/11):

| Arquivo | O que tem |
| --- | --- |
| `REI_Otimizador.cs` | motor: análise do PC, testes, otimizações, backup, desfazer e guardião |
| `Catalogo.cs` | lista das otimizações, com descrição e quando cada uma não se aplica |
| `Janela.cs` | janela, ciclo do teste e páginas das opções avançadas |
| `visual.xaml`, `Visual.cs` | a interface: páginas, estilos e animações (WPF dentro da janela) |
| `Clipes.cs`, `JanelaClipes.cs`, `TelaClipes.cs` | replay: ligar, ajustes, lista dos vídeos; quem grava é o `tools/REI_Clipes.cpp` |
| `SegundoPlano.cs` | o que fica aberto depois de fechar a janela: voz, jogo e memória; o programa é o `tools/REI_Fundo.cpp` |
| `Sondas.cs` | leitura direta das peças e do estado do PC, sem abrir o PowerShell |
| `Movimento.cs` | o anel de progresso, as brasas (desenhados por uma thread própria) e as etapas da tela de trabalho |
| `JanelaVisual.cs`, `JanelaCs2.cs` | ligação da interface com o motor: o passo a passo, os níveis e os resultados |
| `fotos`, `fontes` | imagens do CS2 e fonte embutidas no executável (`tools/visual.ps1`) |
| `Debloat.cs` | bloatware: apps, componentes e programas de fábrica (lista, remoção e volta) |
| `Inicializacao.cs` | programas que abrem com o Windows (lista e liga/desliga) |
| `Sensores.cs` | uso de CPU, RAM e GPU ao vivo |
| `OcSeguro.cs` | confere, testa e vigia o overclock da placa |
| `PcFraco.cs` | ajustes para PC fraco, "Hora do jogo" e jogos no HD |
| `Pesados.cs` | consumo médio de cada programa, para mostrar o que pesa por trás do jogo |
| `Compactar.cs` | compactação transparente dos jogos, arquivo por arquivo, com lista para desfazer |
| `Radeon.cs` | opções do Radeon Software pela API da AMD (cabeçalhos em `tools/adlx`, licença MIT) |
| `FiveM.cs` | citizen massinha do FiveM e cache de servidores |
| `Minecraft.cs` | perfil turbinado no launcher do Minecraft |
| `ConfigJogos.cs` | arquivos de configuração dos jogos (leve e FPS destravado) |
| `Saude.cs` | exame de saúde do PC pelos eventos do Windows |
| `Auditoria.cs` | conferência real item por item (`--auditar`) |
| `Extras.cs` | detecções e limpezas das funções novas da 4.9 e leitura do Resizable BAR |
| `Cs2Bench.cs` | teste de FPS automático no CS2 (console de rede + REI_FrameCap) |
| `UsoGpu.cs` | uso da placa de vídeo pelo contador do Windows (qualquer marca) |
| `Componentes.cs` | botões, cartões, interruptores, avisos e menu das opções avançadas |
| `tools/*.cpp` | ferramentas de medição em C++, embutidas no executável |

1. Rode `tools/build_tools.cmd` (MinGW-w64 g++). Ele compila com `-static`, então as ferramentas não dependem de nenhuma DLL que só existe no PC de quem compilou.
2. Rode `build.cmd`.

Para conferir sem alterar nada: `OtimizadorGabriel.exe --simular`.
