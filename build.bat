@echo off
chcp 65001 >nul
setlocal EnableExtensions EnableDelayedExpansion

cd /d "%~dp0"
set "PROJ=%CD%"
set "TOOLS=C:\hachihi-build"
set "APP_APK=%PROJ%\HachihiScanner.apk"
set "MODE=%~1"

echo ========================================================
echo   HACHIHI Network Scanner - Build APK / AAB
echo ========================================================
echo.

if /i "%MODE%"=="debug" goto :pick_done
if /i "%MODE%"=="release" goto :pick_done
if /i "%MODE%"=="aab" goto :pick_done

echo Chon loai file muon build:
echo   [1] APK Debug  (HachihiScanner.apk - cai thu ngay)
echo   [2] APK Release (release\app-release.apk)
echo   [3] AAB + APK Release (release\app-release.aab + .apk)
echo   [4] Tu dong tai JDK 21 + Android SDK (dung build.ps1)
echo.
set "CHOICE=1"
set /p "CHOICE=Nhap lua chon [1-4, mac dinh 1]: "
if "%CHOICE%"=="2" set "MODE=release"
if "%CHOICE%"=="3" set "MODE=aab"
if "%CHOICE%"=="4" goto :run_ps1
if not defined MODE set "MODE=debug"

:pick_done
rem --- Tu dong tim JDK 21 ---
if exist "%TOOLS%\jdk\bin\java.exe" set "JAVA_HOME=%TOOLS%\jdk"
if not defined JAVA_HOME (
    if exist "C:\Program Files\Android\Android Studio\jbr\bin\java.exe" (
        set "JAVA_HOME=C:\Program Files\Android\Android Studio\jbr"
    )
)
if not defined JAVA_HOME (
    if exist "%LOCALAPPDATA%\Programs\Android Studio\jbr\bin\java.exe" (
        set "JAVA_HOME=%LOCALAPPDATA%\Programs\Android Studio\jbr"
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

rem --- Tu dong khoi phuc hoac tao debug.keystore neu chua co ---
if not exist "%PROJ%\debug.keystore" (
    if exist "%PROJ%\debug.keystore.base64" (
        echo ^>^> Khoi phuc debug.keystore tu debug.keystore.base64...
        powershell -NoProfile -Command "[IO.File]::WriteAllBytes('%PROJ%\debug.keystore', [Convert]::FromBase64String((Get-Content '%PROJ%\debug.keystore.base64' -Raw).Trim()))"
    ) else (
        echo ^>^> Chua co debug.keystore, dang tu dong tao bang keytool...
        set "KEYTOOL=keytool"
        if defined JAVA_HOME if exist "%JAVA_HOME%\bin\keytool.exe" set "KEYTOOL=%JAVA_HOME%\bin\keytool.exe"
        "!KEYTOOL!" -genkeypair -v -keystore "%PROJ%\debug.keystore" -storepass android -alias androiddebugkey -keypass android -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Android Debug,O=Android,C=US"
        if errorlevel 1 (
            echo [LOI] Khong the tao debug.keystore. Hay kiem tra JDK.
            goto :end_fail
        )
    )
)

if /i "%MODE%"=="release" (
    if not exist "%PROJ%\keystore.properties" (
        echo [LUU Y] Chua co keystore.properties - ban Release se tam ky bang debug.keystore.
    )
)
if /i "%MODE%"=="aab" (
    if not exist "%PROJ%\keystore.properties" (
        echo [LUU Y] Chua co keystore.properties - ban Release se tam ky bang debug.keystore.
    )
)

if /i "%MODE%"=="release" goto :build_release_apk
if /i "%MODE%"=="aab" goto :build_release_aab

:build_debug_apk
echo.
echo ^>^> Dang dich APK Debug...
call :run_gradle assembleDebug
if errorlevel 1 goto :build_error

set "FOUND_APK="
for %%F in ("%PROJ%\app\build\outputs\apk\debug\*.apk") do set "FOUND_APK=%%~fF"
if not defined FOUND_APK (
    echo [LOI] Build xong nhung khong tim thay file .apk trong app\build\outputs\apk\debug\
    goto :end_fail
)
copy /y "%FOUND_APK%" "%APP_APK%" >nul
echo.
echo [THANH CONG] Da tao file APK:
echo   %APP_APK%
start "" explorer.exe /select,"%APP_APK%"
goto :end_ok

:build_release_apk
echo.
echo ^>^> Dang dich APK Release...
call :run_gradle assembleRelease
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
echo ^>^> Dang dich AAB + APK Release...
call :run_gradle bundleRelease assembleRelease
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

:run_gradle
if exist "%PROJ%\gradlew.bat" (
    call "%PROJ%\gradlew.bat" %* --stacktrace
    exit /b !errorlevel!
)
if exist "%PROJ%\gradle\wrapper\gradle-wrapper.jar" (
    java -Dorg.gradle.appname=gradlew -classpath "%PROJ%\gradle\wrapper\gradle-wrapper.jar" org.gradle.wrapper.GradleWrapperMain %* --stacktrace
    exit /b !errorlevel!
)
where gradle >nul 2>nul
if errorlevel 1 (
    echo [LOI] Khong tim thay gradlew.bat, gradle-wrapper.jar hoac lenh gradle.
    exit /b 1
)
call gradle %* --stacktrace
exit /b !errorlevel!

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
echo   - Chay lai build.bat va chon [4] de tu dong cai JDK 21 + Android SDK.
goto :end_fail

:end_fail
echo.
pause
exit /b 1

:end_ok
echo.
pause
exit /b 0
