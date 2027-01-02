param([switch]$Release)
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$proj   = Split-Path -Parent $MyInvocation.MyCommand.Path
$tools  = "C:\hachihi-build"
$jdkDir = "$tools\jdk"
$sdkDir = "$tools\android-sdk"
$pkg    = "com.aistudio.hachihiscanner.xktqwm"
$apkOut = "$proj\HachihiScanner.apk"

New-Item -ItemType Directory -Force $tools | Out-Null

# 1) JDK 21 (chỉ tải lần đầu)
if (-not (Test-Path "$jdkDir\bin\java.exe")) {
    Write-Host ">> Tải JDK 21..."
    Invoke-WebRequest "https://api.adoptium.net/v3/binary/latest/21/ga/windows/x64/jdk/hotspot/normal/eclipse" -OutFile "$tools\jdk.zip"
    Expand-Archive "$tools\jdk.zip" "$tools\jdk_tmp" -Force
    Move-Item (Get-ChildItem "$tools\jdk_tmp" | Select-Object -First 1).FullName $jdkDir -Force
    Remove-Item "$tools\jdk_tmp","$tools\jdk.zip" -Recurse -Force
}
$env:JAVA_HOME = $jdkDir
$env:Path = "$jdkDir\bin;$env:Path"

# 2) Android SDK command-line tools (chỉ tải lần đầu)
$sdkmgr = "$sdkDir\cmdline-tools\latest\bin\sdkmanager.bat"
if (-not (Test-Path $sdkmgr)) {
    Write-Host ">> Tải Android SDK tools..."
    Invoke-WebRequest "https://dl.google.com/android/repository/commandlinetools-win-11076708_latest.zip" -OutFile "$tools\cmd.zip"
    Expand-Archive "$tools\cmd.zip" "$tools\cmd_tmp" -Force
    New-Item -ItemType Directory -Force "$sdkDir\cmdline-tools" | Out-Null
    Move-Item "$tools\cmd_tmp\cmdline-tools" "$sdkDir\cmdline-tools\latest" -Force
    Remove-Item "$tools\cmd_tmp","$tools\cmd.zip" -Recurse -Force
}
$env:ANDROID_HOME = $sdkDir
$env:ANDROID_SDK_ROOT = $sdkDir
if (-not (Test-Path "$sdkDir\platforms\android-36")) {
    Write-Host ">> Cài Android platform 36 (vài phút)..."
    "y`ny`ny`ny`ny`ny`ny`ny`n" | & $sdkmgr --licenses | Out-Null
    & $sdkmgr "platforms;android-36" "platform-tools"
}
"sdk.dir=$($sdkDir -replace '\\','/')" | Set-Content "$proj\local.properties" -Encoding ASCII

# Hàm chạy Gradle (dùng gradlew.bat nếu có, ngược lại gọi thẳng gradle-wrapper.jar)
function Invoke-Gradle([string[]]$Tasks) {
    Set-Location $proj
    if (Test-Path "$proj\gradlew.bat") {
        & "$proj\gradlew.bat" @Tasks --stacktrace
    } elseif (Test-Path "$proj\gradle\wrapper\gradle-wrapper.jar") {
        & "$jdkDir\bin\java.exe" "-Dorg.gradle.appname=gradlew" -classpath "$proj\gradle\wrapper\gradle-wrapper.jar" org.gradle.wrapper.GradleWrapperMain @Tasks --stacktrace
    } elseif (Get-Command gradle -ErrorAction SilentlyContinue) {
        gradle @Tasks --stacktrace
    } else {
        throw "Không tìm thấy gradlew.bat, gradle-wrapper.jar hoặc lệnh gradle."
    }
    if ($LASTEXITCODE -ne 0) {
        throw "Build lỗi, xem thông báo đỏ phía trên."
    }
}

# Tự động khôi phục từ debug.keystore.base64 hoặc tạo mới bằng keytool nếu chưa có
$ksFile = "$proj\debug.keystore"
if (-not (Test-Path $ksFile)) {
    $b64File = "$proj\debug.keystore.base64"
    if (Test-Path $b64File) {
        Write-Host ">> Khôi phục debug.keystore từ debug.keystore.base64..."
        $b64 = (Get-Content $b64File -Raw).Trim()
        [IO.File]::WriteAllBytes($ksFile, [Convert]::FromBase64String($b64))
    } else {
        Write-Host ">> Chưa có debug.keystore, đang tự động tạo bằng keytool..."
        & "$jdkDir\bin\keytool.exe" -genkeypair -v `
            -keystore $ksFile `
            -storepass android -alias androiddebugkey -keypass android `
            -keyalg RSA -keysize 2048 -validity 10000 `
            -dname "CN=Android Debug,O=Android,C=US"
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $ksFile)) {
            throw "Không thể tạo debug.keystore tại $ksFile."
        }
    }
}

# 3a) Bản phát hành (-Release): tạo AAB + APK và xác minh chữ ký bằng apksigner
if ($Release) {
    $warn = @()
    if (-not (Test-Path "$proj\keystore.properties")) {
        $warn += "Chưa có keystore.properties — bản release hiện ký bằng debug.keystore (chỉ dùng cài thử/phát trực tiếp, chưa đăng Google Play)."
    }
    if ($warn.Count -gt 0) {
        Write-Host "`nCẢNH BÁO TRƯỚC KHI PHÁT HÀNH:" -ForegroundColor Yellow
        $warn | ForEach-Object { Write-Host " - $_" -ForegroundColor Yellow }
        $go = Read-Host "Vẫn build bản phát hành? (y/n)"
        if ($go -ne "y") { Write-Host "Đã dừng."; return }
    }
    Write-Host ">> Build bản phát hành (AAB + APK)..."
    Invoke-Gradle @("bundleRelease", "assembleRelease")
    $out = "$proj\release"
    New-Item -ItemType Directory -Force $out | Out-Null
    $aab = Get-ChildItem "$proj\app\build\outputs\bundle\release\*.aab" | Select-Object -First 1
    $apkR = Get-ChildItem "$proj\app\build\outputs\apk\release\*.apk" | Select-Object -First 1
    if ($aab)  { Copy-Item $aab.FullName  "$out\app-release.aab" -Force }
    if ($apkR) { Copy-Item $apkR.FullName "$out\app-release.apk" -Force }

    if ($apkR) {
        $apksigner = Get-ChildItem "$sdkDir\build-tools\*\apksigner.bat" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1
        if ($apksigner) {
            Write-Host ">> Kiểm tra chữ ký APK bằng apksigner..."
            & $apksigner.FullName verify --verbose "$out\app-release.apk"
            if ($LASTEXITCODE -ne 0) { throw "APK release không vượt qua kiểm tra chữ ký apksigner." }
        } else {
            Write-Host "Lưu ý: Không tìm thấy build-tools/*/apksigner.bat để tự kiểm tra chữ ký." -ForegroundColor Yellow
        }
    }

    Write-Host "`nXONG:" -ForegroundColor Green
    if ($aab)  { Write-Host " - Đăng Google Play (khuyến nghị, tự chia ABI): $out\app-release.aab" }
    if ($apkR) { Write-Host " - Cài thử / phát trực tiếp (universal APK):    $out\app-release.apk" }
    Start-Process explorer.exe $out
    return
}

# 3) Build Debug APK
Write-Host ">> Build APK..."
Invoke-Gradle @("assembleDebug")

# 4) Lấy APK
$apk = Get-ChildItem "$proj\app\build\outputs\apk\debug\*.apk" | Select-Object -First 1
if (-not $apk) { throw "Build xong nhưng không tìm thấy file APK trong app\build\outputs\apk\debug." }
Copy-Item $apk.FullName $apkOut -Force
Write-Host "`nXONG: $apkOut" -ForegroundColor Green

# 5) Cài thẳng lên điện thoại nếu đang cắm USB (bật Gỡ lỗi USB) và báo nguyên nhân nếu thất bại
$adb = "$sdkDir\platform-tools\adb.exe"
$reasons = @{
    "INSTALL_FAILED_UPDATE_INCOMPATIBLE"   = "Máy đang cài bản app ký bằng khóa khác. Cần gỡ app cũ rồi cài lại (mất dữ liệu đã lưu)."
    "INSTALL_FAILED_VERSION_DOWNGRADE"     = "Máy đang có bản mới hơn. Hãy gỡ bản đó trước."
    "INSTALL_FAILED_OLDER_SDK"             = "Android của máy quá cũ. App cần Android 8.0 trở lên."
    "INSTALL_FAILED_INSUFFICIENT_STORAGE"  = "Máy hết dung lượng. Hãy giải phóng khoảng 100 MB."
    "INSTALL_FAILED_USER_RESTRICTED"       = "Máy chặn cài qua USB. Vào Tùy chọn nhà phát triển, bật 'Cài đặt qua USB' (Xiaomi/Oppo/Vivo) rồi bấm Cho phép trên máy."
    "INSTALL_FAILED_ABORTED"               = "Bạn hoặc máy đã hủy lúc cài. Thử lại và bấm Cho phép trên điện thoại."
    "INSTALL_FAILED_VERIFICATION_FAILURE"  = "Play Protect chặn. Chọn 'Vẫn cài đặt' hoặc tắt quét tạm thời."
    "INSTALL_FAILED_NO_MATCHING_ABIS"      = "Máy không hỗ trợ kiểu chip của bản này."
    "INSTALL_PARSE_FAILED_NOT_APK"         = "File APK hỏng hoặc không đúng. Hãy build lại."
    "INSTALL_PARSE_FAILED_NO_CERTIFICATES" = "APK chưa được ký. Hãy kiểm tra file debug.keystore."
}
function Get-InstallReason($text) {
    $code = [regex]::Match($text, "INSTALL_[A-Z_]+").Value
    if (-not $code) { return @("", "Không rõ nguyên nhân. Nội dung: $text") }
    if ($reasons.ContainsKey($code)) { return @($code, $reasons[$code]) }
    return @($code, "Lỗi cài đặt: $code")
}
if (Test-Path $adb) {
    $prev = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $devices = @(& $adb devices 2>&1 | Where-Object { $_ -match "\sdevice$" })
    if ($devices.Count -gt 0) {
        Write-Host "`n>> Phát hiện điện thoại, đang cài..."
        $out = (& $adb install -r $apkOut 2>&1 | Out-String)
        if ($out -match "Success") {
            Write-Host "CÀI THÀNH CÔNG." -ForegroundColor Green
        } else {
            $info = Get-InstallReason $out
            Write-Host "KHÔNG CÀI ĐƯỢC: $($info[1])" -ForegroundColor Red
            if ($info[0] -eq "INSTALL_FAILED_UPDATE_INCOMPATIBLE" -or $info[0] -eq "INSTALL_FAILED_VERSION_DOWNGRADE") {
                $ans = Read-Host "Gỡ app cũ rồi cài lại? Dữ liệu đã lưu trong app sẽ mất (y/n)"
                if ($ans -eq "y") {
                    & $adb uninstall $pkg 2>&1 | Out-Null
                    $out2 = (& $adb install $apkOut 2>&1 | Out-String)
                    if ($out2 -match "Success") { Write-Host "CÀI THÀNH CÔNG." -ForegroundColor Green }
                    else { Write-Host "Vẫn lỗi: $((Get-InstallReason $out2)[1])" -ForegroundColor Red }
                }
            }
        }
    } else {
        Write-Host "`n(Không thấy điện thoại qua USB. Chép HachihiScanner.apk sang máy để cài thủ công.)"
    }
    $ErrorActionPreference = $prev
}

Start-Process explorer.exe $proj
