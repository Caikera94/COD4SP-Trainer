@echo off
rem Compila o COD4SP_Trainer.exe (32 bits) com o compilador C# que vem no Windows (.NET Framework 4).
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Compilador nao encontrado: %CSC%
  echo Instale o .NET Framework 4.x.
  exit /b 1
)
cd /d "%~dp0"
"%CSC%" -nologo -platform:x86 -target:winexe -optimize -win32icon:mw.ico -out:COD4SP_Trainer.exe Trainer.cs
if errorlevel 1 exit /b 1
echo Pronto: COD4SP_Trainer.exe
