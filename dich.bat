@echo off
setlocal
title HACHIHI Network Scanner - Auto Compiler
color 0B

cd /d "%~dp0"

echo ===============================================================================
echo   HACHIHI NETWORK SCANNER PRO - TRINH BIEN DICH TU DONG CHO WINDOWS
echo   He thong ha tang mang va an ninh doanh nghiep HACHIHI Ecosystem
echo ===============================================================================
echo.
echo [*] Thu muc hien tai: %CD%
echo [*] Dang tim trinh bien dich Microsoft C# Compiler (csc.exe)...
echo.

set CSC=

:: 1. Kiem tra .NET 4.0 / 4.5 / 4.8 (64-bit)
if exist "%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" (
    set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    goto :FOUND
)

:: 2. Kiem tra .NET 4.0 / 4.5 / 4.8 (32-bit)
if exist "%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe" (
    set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    goto :FOUND
)

:: 3. Kiem tra csc.exe trong System PATH
where csc.exe >nul 2>&1
if %ERRORLEVEL% EQU 0 (
    set "CSC=csc.exe"
    goto :FOUND
)

:: 4. Kiem tra Visual Studio BuildTools / Enterprise / Professional / Community
if exist "%ProgramFiles%\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe" (
    set "CSC=%ProgramFiles%\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
    goto :FOUND
)
if exist "%ProgramFiles%\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe" (
    set "CSC=%ProgramFiles%\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe"
    goto :FOUND
)
if exist "%ProgramFiles%\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe" (
    set "CSC=%ProgramFiles%\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe"
    goto :FOUND
)
if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\Roslyn\csc.exe" (
    set "CSC=%ProgramFiles(x86)%\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
    goto :FOUND
)

:: Khong tim thay csc.exe
color 0C
echo.
echo [!] KHONG TIM THAY TRINH BIEN DICH C# (csc.exe) TREN HE THONG!
echo.
echo Huong dan kich hoat .NET Framework co san tren Windows:
echo 1. Nhan phim Windows + R, go: optionalfeatures va Enter
echo 2. Tich chon vao muc: ".NET Framework 3.5" hoac ".NET Framework 4.8 Advanced Services"
echo 3. Nhan OK de Windows tu dong kich hoat trong 10 giay.
echo.
pause
exit /b 1

:FOUND
echo [+] Da tim thay Compiler: "%CSC%"
echo.
echo [*] Dang tien hanh bien dich HachihiNetworkScanner.exe...
echo [*] Thiet lap: /target:winexe /optimize+ /platform:anycpu
echo.

echo [*] Kiem tra file tab WiFi...
if not exist "UI\WifiProPanel.cs" (
    echo [!] THIEU file UI\WifiProPanel.cs
    goto :FAILED
)
if not exist "UI\MainForm.Wifi.cs" (
    echo [!] THIEU file UI\MainForm.Wifi.cs
    goto :FAILED
)
findstr /c:"InitializeWifiTab" "UI\MainForm.cs" >nul 2>&1
if errorlevel 1 (
    echo [!] UI\MainForm.cs CHUA co dong InitializeWifiTab^(^); - hay dung file MainForm.cs trong ban moi.
    goto :FAILED
)
set /a PCOUNT=0
for /f %%f in ('dir /s /b Program.cs 2^>nul') do set /a PCOUNT+=1
if %PCOUNT% GTR 1 echo [!] CANH BAO: co %PCOUNT% file Program.cs trong thu muc con - se loi trung Main. Hay xoa ban cu/thu muc thua.
for /f "delims=" %%f in ('dir /s /b WifiPro.cs 2^>nul') do (
    echo [!] Phat hien file thua: %%f
    echo     File nay co ham Main thu hai - hay xoa hoac chuyen ra ngoai thu muc project.
    goto :FAILED
)
echo [+] Du file tab WiFi.
echo.

echo [*] Dong ban dang chay (neu co) de ghi de exe...
taskkill /f /im HachihiNetworkScanner.exe >nul 2>&1
timeout /t 1 /nobreak >nul

set "REFS=/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Data.dll /r:System.Xml.dll /r:System.Xml.Linq.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll"

:: Xoa file exe cu neu co
if exist "HachihiNetworkScanner.exe" del /f /q "HachihiNetworkScanner.exe" >nul 2>&1
if exist "HachihiNetworkScanner.exe" (
    echo [!] Khong xoa duoc exe cu ^(dang bi khoa^). Hay tat het ung dung Hachihi roi chay lai.
    goto :FAILED
)

"%CSC%" /nologo /target:winexe /out:HachihiNetworkScanner.exe /optimize+ /platform:anycpu %REFS% /recurse:*.cs /win32icon:icon.ico /win32manifest:app.manifest

if errorlevel 1 goto :FAILED
if not exist "HachihiNetworkScanner.exe" goto :FAILED

findstr /m /c:"WifiProPanel" HachihiNetworkScanner.exe >nul 2>&1
if errorlevel 1 (
    set "WIFIMSG=[!] CANH BAO: exe KHONG chua tab WiFi"
) else (
    set "WIFIMSG=[OK] exe da chua tab WIFI METER - tieu de cua so se co them + WiFi Meter"
)
color 0A
echo.
echo ===============================================================================
echo   [THANH CONG] DA BIEN DICH THANH CONG FILE: HachihiNetworkScanner.exe
echo ===============================================================================
echo.
echo   Duong dan file : %CD%\HachihiNetworkScanner.exe
echo   Kiem tra WiFi  : %WIFIMSG%
echo   Danh sach hang : oui.csv (dat canh exe; copy kem khi gui cho nguoi dung)
echo   Kien truc      : AnyCPU (Tuong thich 64-bit va 32-bit)
echo   Nen tang       : Microsoft .NET Framework 4.5+ (Windows 7/8/10/11)
echo.
echo [*] Ban co muon chay ung dung ngay bay gio khong?
echo [1] Co (Chay ngay)
echo [2] Khong (Thoat)
echo.
choice /c 12 /n /m "Lua chon cua ban (1 hoac 2): "
if errorlevel 2 goto :END
if errorlevel 1 (
    echo [*] Dang khoi dong HachihiNetworkScanner.exe...
    start "" "%CD%\HachihiNetworkScanner.exe"
    goto :END
)

:FAILED
color 0C
echo.
echo ===============================================================================
echo   [THAT BAI] CO LOI TRONG QUA TRINH BIEN DICH! Vui long kiem tra log o tren.
echo ===============================================================================
echo.

:END
echo.
echo Nhan phim bat ky de dong cua so nay...
pause >nul
