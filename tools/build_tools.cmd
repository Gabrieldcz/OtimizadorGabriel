@echo off
rem Compila as ferramentas de medição em C++ (MinGW-w64 g++).
rem -static embute libstdc++/libgcc/libwinpthread no .exe: sem isso, em outro PC
rem o Windows mostra "libwinpthread-1.dll não foi encontrado" a cada teste.
cd /d %~dp0
set F=-O2 -std=c++17 -static -s
set L=-ladvapi32 -luser32 -lpsapi -ltdh -lole32
g++ %F% REI_Bench.cpp     -o REI_Bench.exe     -ld3d11 -ldxgi -ld3dcompiler %L% || goto erro
g++ %F% REI_DpcIsr.cpp    -o REI_DpcIsr.exe    %L% || goto erro
g++ %F% REI_FrameCap.cpp  -o REI_FrameCap.exe  %L% || goto erro
g++ %F% -D_WIN32_WINNT=0x0A00 REI_GameTuner.cpp -o REI_GameTuner.exe -mwindows -lshell32 -lpowrprof %L% || goto erro
g++ %F% -D_WIN32_WINNT=0x0A00 REI_Fundo.cpp -o REI_Fundo.exe -mwindows -lshell32 -luuid %L% || goto erro
g++ %F% -D_WIN32_WINNT=0x0A00 REI_GtaAudio.cpp -o REI_GtaAudio.exe %L% || goto erro
g++ %F% REI_NvDrs.cpp     -o REI_NvDrs.exe     %L% || goto erro
g++ %F% REI_Timer05.cpp   -o REI_Timer05.exe   -mwindows -lwinmm %L% || goto erro
g++ %F% -D_WIN32_WINNT=0x0A00 REI_OcTeste.cpp -o REI_OcTeste.exe -ld3d11 -ldxgi -ld3dcompiler || goto erro
g++ %F% -D_WIN32_WINNT=0x0A00 REI_Queda.cpp -o REI_Queda.exe -lpdh -lshell32 %L% || goto erro
g++ %F% -municode -mwindows -D_WIN32_WINNT=0x0A00 REI_HoraDoJogo.cpp -o REI_HoraDoJogo.exe -lrstrtmgr -lshell32 -luser32 || goto erro
g++ %F% -municode -mwindows -D_WIN32_WINNT=0x0A00 REI_Clipes.cpp -o REI_Clipes.exe -lole32 -luuid -lshell32 -luser32 || goto erro
gcc -O2 -static -s -Iadlx REI_Radeon.c -o REI_Radeon.exe || goto erro
echo Ferramentas compiladas.
exit /b 0
:erro
echo ERRO ao compilar as ferramentas.
exit /b 1
