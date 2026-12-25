@echo off
chcp 65001 >nul
cd /d "%~dp0.."
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /define:I18N_TESTS /out:tests\I18nTest.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll tests\I18nTest.cs UI\I18n.cs UI\I18n.En.cs Core\AppSettings.cs
tests\I18nTest.exe
pause
