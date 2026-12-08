# Otimizador Gabriel

Programa para Windows 10/11 (64 bits) que analisa o PC, aplica otimizações para jogos e mede antes e depois para mostrar o ganho real. Não instala nada.

## Versão 4.0

Interface refeita do zero. Cada otimização é um botão: **Ativar** aplica na hora e **Desfazer** volta só aquela.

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
| `Janela.cs` | janela principal e páginas |
| `Componentes.cs` | botões, cartões e menu desenhados à mão no tema escuro |
| `tools/*.cpp` | ferramentas de medição em C++, embutidas no executável |

1. Rode `tools/build_tools.cmd` (MinGW-w64 g++). Ele compila com `-static`, então as ferramentas não dependem de nenhuma DLL que só existe no PC de quem compilou.
2. Rode `build.cmd`.

Para conferir sem alterar nada: `OtimizadorGabriel.exe --simular`.
