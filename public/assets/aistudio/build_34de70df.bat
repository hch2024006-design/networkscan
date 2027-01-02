@echo off
chcp 65001 >nul
setlocal EnableExtensions EnableDelayedExpansion

cd /d "%~dp0"
set "PROJ=%CD%"
set "TOOLS=C:\hachihi-build"
set "MODE=%~1"

echo ========================================================
echo   HACHIHI Remote - Build APK / AAB
echo ========================================================
echo.

if /i "%MODE%"=="debug" goto :pick_done
if /i "%MODE%"=="release" goto :pick_done
if /i "%MODE%"=="aab" goto :pick_done

echo Chon loai file muon build:
echo   [1] APK Debug  (HachihiRemote.apk - cai thu ngay, khong can khoa)
echo   [2] APK Release (release\app-release.apk - can keystore.properties)
echo   [3] AAB + APK Release (dang Google Play - can keystore.properties)
echo   [4] Tu dong tai JDK 21 + Android SDK (dung build.ps1)
echo.
set "CHOICE=1"
set /p "CHOICE=Nhap lua chon [1-4, mac dinh 1]: "
if "%CHOICE%"=="2" set "MODE=release"
if "%CHOICE%"=="3" set "MODE=aab"
if "%CHOICE%"=="4" goto :run_ps1
if not defined MODE set "MODE=debug"

:pick_done
if /i "%MODE%"=="release" (
    if not exist "%PROJ%\keystore.properties" (
        echo.
        echo [LOI] Chua co file keystore.properties de ky ban Release.
        echo Hay chay make-keystore.bat truoc de tao khoa phat hanh.
        goto :end_fail
    )
)
if /i "%MODE%"=="aab" (
    if not exist "%PROJ%\keystore.properties" (
        echo.
        echo [LOI] Chua co file keystore.properties de ky ban Release.
        echo Hay chay make-keystore.bat truoc de tao khoa phat hanh.
        goto :end_fail
    )
)

rem --- Tu dong tim JDK 21 ---
if exist "%TOOLS%\jdk\bin\java.exe" set "JAVA_HOME=%TOOLS%\jdk"
if not defined JAVA_HOME (
    if exist "C:\Program Files\Android\Android Studio\jbr\bin\java.exe" (
        set "JAVA_HOME=C:\Program Files\Android\Android Studio\jbr"
    )
)
if defined JAVA_HOME set "PATH=%JAVA_HOME%\bin;%PATH%"

where java >nul 2>nul
if errorlevel 1 (
    echo [THONG BAO] Chua tim thay JDK. Chuyen sang build.ps1 de tu dong tai JDK 21 + SDK...
    goto :run_ps1
)

rem --- Tu dong tim Android SDK ---
if exist "%TOOLS%\android-sdk\platforms\android-36" set "ANDROID_HOME=%TOOLS%\android-sdk"
if not defined ANDROID_HOME if defined ANDROID_SDK_ROOT set "ANDROID_HOME=%ANDROID_SDK_ROOT%"
if not defined ANDROID_HOME if exist "%LOCALAPPDATA%\Android\Sdk" set "ANDROID_HOME=%LOCALAPPDATA%\Android\Sdk"

if not defined ANDROID_HOME (
    echo [THONG BAO] Chua tim thay Android SDK. Chuyen sang build.ps1 de tu dong tai SDK...
    goto :run_ps1
)
set "ANDROID_SDK_ROOT=%ANDROID_HOME%"

if not exist "%PROJ%\local.properties" (
    set "SDK_ESC=%ANDROID_HOME:\=/%"
    echo sdk.dir=!SDK_ESC!>"%PROJ%\local.properties"
)

if /i "%MODE%"=="release" goto :build_release_apk
if /i "%MODE%"=="aab" goto :build_release_aab

:build_debug_apk
echo.
echo ^>^> Dang dich APK Debug...
call "%PROJ%\gradlew.bat" assembleDebug --stacktrace
if errorlevel 1 goto :build_error

set "FOUND_APK="
for %%F in ("%PROJ%\app\build\outputs\apk\debug\*.apk") do set "FOUND_APK=%%~fF"
if not defined FOUND_APK (
    echo [LOI] Build xong nhung khong tim thay file .apk trong app\build\outputs\apk\debug\
    goto :end_fail
)
copy /y "%FOUND_APK%" "%PROJ%\HachihiRemote.apk" >nul
echo.
echo [THANH CONG] Da tao file APK:
echo   %PROJ%\HachihiRemote.apk
start "" explorer.exe /select,"%PROJ%\HachihiRemote.apk"
goto :end_ok

:build_release_apk
echo.
echo ^>^> Dang dich APK Release da ky...
call "%PROJ%\gradlew.bat" assembleRelease --stacktrace
if errorlevel 1 goto :build_error

if not exist "%PROJ%\release" mkdir "%PROJ%\release"
set "FOUND_APK="
for %%F in ("%PROJ%\app\build\outputs\apk\release\*.apk") do set "FOUND_APK=%%~fF"
if not defined FOUND_APK (
    echo [LOI] Build xong nhung khong tim thay file .apk trong app\build\outputs\apk\release\
    goto :end_fail
)
copy /y "%FOUND_APK%" "%PROJ%\release\app-release.apk" >nul
echo.
echo [THANH CONG] Da tao APK Release:
echo   %PROJ%\release\app-release.apk
start "" explorer.exe /select,"%PROJ%\release\app-release.apk"
goto :end_ok

:build_release_aab
echo.
echo ^>^> Dang dich AAB + APK Release da ky...
call "%PROJ%\gradlew.bat" bundleRelease assembleRelease --stacktrace
if errorlevel 1 goto :build_error

if not exist "%PROJ%\release" mkdir "%PROJ%\release"
set "FOUND_AAB="
for %%F in ("%PROJ%\app\build\outputs\bundle\release\*.aab") do set "FOUND_AAB=%%~fF"
if defined FOUND_AAB copy /y "%FOUND_AAB%" "%PROJ%\release\app-release.aab" >nul

set "FOUND_APK="
for %%F in ("%PROJ%\app\build\outputs\apk\release\*.apk") do set "FOUND_APK=%%~fF"
if defined FOUND_APK copy /y "%FOUND_APK%" "%PROJ%\release\app-release.apk" >nul

echo.
echo [THANH CONG] Da tao ban phat hanh:
if defined FOUND_AAB echo   - AAB (Google Play): %PROJ%\release\app-release.aab
if defined FOUND_APK echo   - APK (cai thu):     %PROJ%\release\app-release.apk
start "" explorer.exe "%PROJ%\release"
goto :end_ok

:run_ps1
if /i "%MODE%"=="release" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PROJ%\build.ps1" -Release
) else if /i "%MODE%"=="aab" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PROJ%\build.ps1" -Release
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PROJ%\build.ps1"
)
if errorlevel 1 goto :end_fail
goto :end_ok

:build_error
echo.
echo [THAT BAI] Qua trinh dich bi loi. Xem thong bao loi phia tren.
echo Goi y:
echo   - Kiem tra ket noi Internet (lan dau can tai thu vien Gradle).
echo   - Neu loi chu ky Release, kiem tra lai mat khau va alias trong keystore.properties.
echo   - Hoac chay lai build.bat va chon [4] de tu dong cai JDK 21 + Android SDK.
goto :end_fail

:end_fail
echo.
pause
exit /b 1

:end_ok
echo.
pause
exit /b 0
