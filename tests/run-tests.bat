@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0.."
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

echo [*] Bien dich bo kiem thu...
"%CSC%" /nologo /target:exe /define:HACHIHI_TESTS /out:tests\RunTests.exe /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  tests\RunTests.cs Core\NetworkUtils.cs Core\Constants.cs Core\Logger.cs Core\AppInfo.cs Core\DeviceClassifier.cs Core\OuiUpdater.cs Core\AppSettings.cs Core\OuiData.cs ^
  Core\VendorInference.cs Core\DeviceBaseline.cs Core\SpeedMath.cs Models\DeviceModels.cs Engine\SnapshotComparer.cs Core\RiskAnalyzer.cs Core\AdminCsv.cs
if errorlevel 1 (
  echo [THAT BAI] Khong bien dich duoc bo kiem thu.
  pause
  exit /b 1
)
echo [*] Dang chay...
tests\RunTests.exe
set RC=%ERRORLEVEL%
pause
exit /b %RC%
