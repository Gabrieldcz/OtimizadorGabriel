@echo off
rem ============================================================
rem  Confiar no Otimizador Gabriel  (rode UMA vez neste PC)
rem  Deixa o Windows reconhecer o app como assinado por "Gabriel"
rem  (some o aviso de "editor desconhecido") e tenta liberar no Defender.
rem ============================================================
cd /d "%~dp0"
net session >nul 2>&1
if %errorlevel% neq 0 (
  powershell -NoProfile -Command "Start-Process -Verb RunAs -FilePath '%~f0'"
  exit /b
)
if not exist "%~dp0OtimizadorGabriel.cer" (
  echo ERRO: coloque o arquivo OtimizadorGabriel.cer na MESMA pasta deste .cmd.
  pause & exit /b
)
echo Instalando o certificado do Otimizador Gabriel como confiavel...
set FALHOU=0
certutil -addstore -f Root "%~dp0OtimizadorGabriel.cer" >nul || set FALHOU=1
certutil -addstore -f TrustedPublisher "%~dp0OtimizadorGabriel.cer" >nul || set FALHOU=1
if "%FALHOU%"=="0" (echo   certificado confiavel: OK) else (echo   ERRO: o Windows nao aceitou o certificado. O app funciona assim mesmo, so mostra "editor desconhecido".)
echo.
echo Tentando liberar o app no Windows Defender...
powershell -NoProfile -Command "try { Add-MpPreference -ExclusionPath (Join-Path '%~dp0' 'OtimizadorGabriel.exe') -ErrorAction Stop; Add-MpPreference -ExclusionPath 'C:\ProgramData\OtimizadorGabriel' -ErrorAction Stop; if (((Get-MpPreference).ExclusionPath) -match 'OtimizadorGabriel') { Write-Host '   Defender: liberado.' } else { Write-Host '   Defender: a Protecao contra Adulteracao esta LIGADA - veja abaixo.' } } catch { Write-Host '   Defender: nao foi possivel por script.' }"
echo.
echo Se o Defender nao liberou automaticamente (Protecao contra Adulteracao ligada):
echo   Abra "Seguranca do Windows" ^> "Protecao contra virus e ameacas" ^>
echo   "Gerenciar configuracoes" ^> "Exclusoes" ^> "Adicionar uma exclusao" ^> "Pasta"
echo   e escolha a pasta onde esta o OtimizadorGabriel.exe.
echo   (Isso e opcional: o app ja esta assinado e reconhecido.)
echo.
echo PRONTO. Agora e so dar 2 cliques no OtimizadorGabriel.exe.
pause
