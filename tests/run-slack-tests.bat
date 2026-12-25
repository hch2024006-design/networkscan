@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0.."
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

echo [*] Bien dich bo kiem thu Slack (may chu Slack gia lap)...
"%CSC%" /nologo /target:exe /define:SLACK_MOCK_TESTS /out:tests\SlackMockTest.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Data.dll /r:System.Xml.dll /r:System.Xml.Linq.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll ^
  tests\SlackMockTest.cs UI\*.cs Core\*.cs Models\*.cs Engine\*.cs Protocols\*.cs
if errorlevel 1 (
  echo [THAT BAI] Khong bien dich duoc bo kiem thu Slack.
  pause
  exit /b 1
)
echo [*] Dang chay (luu y: ghi cau hinh Slack vao settings.ini cua tai khoan hien tai, se xoa cau hinh Slack sau khi chay)...
tests\SlackMockTest.exe
set RC=%ERRORLEVEL%
pause
exit /b %RC%
