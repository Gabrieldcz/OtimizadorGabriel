@echo off
cd /d %~dp0
set T=%~dp0tools
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF
powershell -NoProfile -ExecutionPolicy Bypass -File tools\visual.ps1 || exit /b 1
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /optimize+ /target:winexe /platform:x64 /win32manifest:app.manifest /win32icon:logo.ico /out:OtimizadorGabriel.exe ^
 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
 /r:System.Xaml.dll /r:%WPF%\PresentationFramework.dll /r:%WPF%\PresentationCore.dll /r:%WPF%\WindowsBase.dll /r:%WPF%\WindowsFormsIntegration.dll /resource:visual.g.resources,OtimizadorGabriel.g.resources ^
 /resource:%T%\REI_Bench.exe,REI_Bench.exe /resource:%T%\REI_DpcIsr.exe,REI_DpcIsr.exe /resource:%T%\REI_FrameCap.exe,REI_FrameCap.exe ^
 /resource:%T%\REI_GameTuner.exe,REI_GameTuner.exe /resource:%T%\REI_GtaAudio.exe,REI_GtaAudio.exe /resource:%T%\REI_NvDrs.exe,REI_NvDrs.exe /resource:%T%\REI_Timer05.exe,REI_Timer05.exe /resource:%T%\REI_Clipes.exe,REI_Clipes.exe /resource:%T%\REI_Fundo.exe,REI_Fundo.exe /resource:%T%\REI_OcTeste.exe,REI_OcTeste.exe /resource:%T%\REI_Queda.exe,REI_Queda.exe /resource:%T%\REI_HoraDoJogo.exe,REI_HoraDoJogo.exe /resource:%T%\REI_Radeon.exe,REI_Radeon.exe ^
 /resource:cs2_autoexec.cfg,cs2_autoexec.cfg /resource:logo_preview.png,logo.png /resource:pros.json,pros.json ^
 *.cs
