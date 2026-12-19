@echo off
cd /d "%~dp0"
if not exist bin mkdir bin
set F=%windir%\Microsoft.NET\Framework64\v4.0.30319
"%F%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:assets\FolderDeck.ico /out:bin\FolderDeck.exe /r:%F%\WPF\PresentationFramework.dll /r:%F%\WPF\PresentationCore.dll /r:%F%\WPF\WindowsBase.dll /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
