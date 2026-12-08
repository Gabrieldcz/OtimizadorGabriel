# Otimizador Gabriel

Programa para Windows 10/11 (64 bits) que analisa o PC, mede o desempenho, aplica otimizações e mede de novo para mostrar o ganho real. Não instala nada.

## Como funciona

1. **Análise** do PC (CPU, GPU, RAM, disco, rede, notebook ou desktop).
2. **Teste antes**: teste automático do sistema e, se quiser, teste de jogo.
3. **Backup** do que vai ser mudado e ponto de restauração do Windows.
4. **Otimizações** (35 itens em categorias: Energia & CPU, GPU & Jogos, Rede, Periféricos, Interface, Sistema e Limpeza).
5. **Teste depois**, com o comparativo. Ganhos dentro da variação normal aparecem como "≈ (ruído)".

Tem **Desfazer tudo**, modo `--simular` e um guardião que mantém as configurações depois de reiniciar ou atualizar o Windows.

Três perfis: **Recomendado**, **Máximo** e **Só jogos**. Em PC fraco o app detecta sozinho e marca as otimizações mais agressivas.

O que ele **não** faz de propósito: não mexe no arquivo de paginação, não desliga o Defender nem a Segurança do Windows e não desliga o Superfetch em HD.

O passo a passo completo está em [`LEIA-ME.txt`](LEIA-ME.txt).

## Download

Baixe a versão pronta em **[Releases](../../releases)**.

## Compilar

Fonte principal: `REI_Otimizador.cs` (C# / .NET Framework 4.8). As ferramentas de medição em C++ ficam em `tools/` e entram no executável como recurso.

1. Rode `tools/build_tools.cmd` (MinGW-w64 g++). Ele compila com `-static`, então as ferramentas não dependem de nenhuma DLL que só existe no PC de quem compilou.
2. Rode `build.cmd`.
