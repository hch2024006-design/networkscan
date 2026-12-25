<#
 Build bản phát hành: biên dịch -> (ký exe) -> đóng gói Inno Setup -> (ký trình cài đặt) -> SHA256.
 Ví dụ:
   .\build-release.ps1                                  # build + đóng gói, KHÔNG ký (chỉ để thử nội bộ)
   .\build-release.ps1 -Thumbprint ABCD1234...          # build + ký bằng chứng chỉ trong kho Windows
#>
param(
    [string]$Thumbprint,
    [string]$Pfx,
    [System.Security.SecureString]$PfxPassword
)
$ErrorActionPreference = "Stop"
Set-Location (Split-Path -Parent $MyInvocation.MyCommand.Path)

# --- 1. biên dịch ---
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = (Get-Command csc.exe).Source }
if (Test-Path HachihiNetworkScanner.exe) { Remove-Item HachihiNetworkScanner.exe -Force }
& $csc /nologo /target:winexe /out:HachihiNetworkScanner.exe /optimize+ /platform:anycpu `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Data.dll `
    /r:System.Xml.dll /r:System.Xml.Linq.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll `
    /win32icon:icon.ico /win32manifest:app.manifest /recurse:*.cs
if ($LASTEXITCODE -ne 0) { throw "Biên dịch thất bại" }

$signArgs = @{}
if ($Thumbprint) { $signArgs.Thumbprint = $Thumbprint }
if ($Pfx)        { $signArgs.Pfx = $Pfx; if ($PfxPassword) { $signArgs.PfxPassword = $PfxPassword } }
$doSign = $signArgs.Count -gt 0

# --- 2. ký exe ---
if ($doSign) { .\sign.ps1 -File HachihiNetworkScanner.exe @signArgs }
else { Write-Warning "Chưa ký số: Windows SmartScreen / antivirus sẽ cảnh báo khi khách tải về." }

# --- 2b. thư mục phát hành GitHub: NetworkScanner.exe + .sha256 + oui.csv (đính kèm vào Release) ---
New-Item -ItemType Directory -Force -Path release | Out-Null
Copy-Item HachihiNetworkScanner.exe release\NetworkScanner.exe -Force
if (Test-Path oui.csv) { Copy-Item oui.csv release\oui.csv -Force }
$h = (Get-FileHash release\NetworkScanner.exe -Algorithm SHA256).Hash.ToLower()
[IO.File]::WriteAllText("release\NetworkScanner.exe.sha256", "$h  NetworkScanner.exe`n")
Write-Host "Release: release\NetworkScanner.exe (+ .sha256, oui.csv). SHA256 = $h"

# --- 3. đóng gói ---
$iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) { $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
if (-not (Test-Path $iscc)) { throw "Chưa cài Inno Setup 6 (https://jrsoftware.org/isdl.php)" }
& $iscc installer\HachihiNetworkScanner.iss
if ($LASTEXITCODE -ne 0) { throw "Đóng gói Inno Setup thất bại" }

$setup = Get-ChildItem dist\HachihiNetworkScanner_Setup_*.exe | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($doSign) { .\sign.ps1 -File $setup.FullName @signArgs }

# --- 4. SHA256 để đăng kèm trên trang tải ---
$hash = (Get-FileHash $setup.FullName -Algorithm SHA256).Hash
"$hash  $($setup.Name)" | Set-Content "dist\SHA256SUMS.txt" -Encoding ASCII
Write-Host "`nHoàn tất: $($setup.FullName)`nSHA256: $hash" -ForegroundColor Green
