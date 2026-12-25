<#
 Ký số (Authenticode) cho exe / trình cài đặt, kèm timestamp RFC 3161.
 Dùng:
   .\sign.ps1 -File HachihiNetworkScanner.exe -Thumbprint <SHA1 của chứng chỉ trong kho Windows>
   .\sign.ps1 -File dist\HachihiNetworkScanner_Setup_3.0.0.exe -Pfx C:\keys\hachihi.pfx -PfxPassword (Read-Host -AsSecureString)
 Với chứng chỉ trên USB token / HSM (EV, OV theo quy định mới): dùng -Thumbprint hoặc -Subject, token sẽ hỏi PIN.
 Với Azure Trusted Signing: dùng signtool kèm dlib Azure.CodeSigning.Dlib thay cho tham số chứng chỉ (xem docs của Microsoft).
#>
param(
    [Parameter(Mandatory = $true)][string]$File,
    [string]$Thumbprint,
    [string]$Subject,
    [string]$Pfx,
    [System.Security.SecureString]$PfxPassword,
    [string]$TimestampUrl = "http://timestamp.digicert.com",
    [string]$Description = "Hachihi Network Scanner",
    [string]$DescriptionUrl = "https://hachihi.vn"
)
$ErrorActionPreference = "Stop"

$signtool = (Get-Command signtool.exe -ErrorAction SilentlyContinue).Source
if (-not $signtool) {
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $signtool) { throw "Không tìm thấy signtool.exe (cài Windows SDK)." }
if (-not (Test-Path $File)) { throw "Không thấy file: $File" }

$args = @("sign", "/fd", "SHA256", "/td", "SHA256", "/tr", $TimestampUrl, "/d", $Description, "/du", $DescriptionUrl)
if ($Pfx) {
    $args += @("/f", $Pfx)
    if ($PfxPassword) {
        $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($PfxPassword)
        $args += @("/p", [Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr))
    }
} elseif ($Thumbprint) { $args += @("/sha1", $Thumbprint) }
elseif ($Subject)      { $args += @("/n", $Subject) }
else { $args += "/a" }   # tự chọn chứng chỉ ký mã phù hợp trong kho

$args += $File
& $signtool @args
if ($LASTEXITCODE -ne 0) { throw "signtool ký thất bại ($LASTEXITCODE)" }

& $signtool verify /pa /v $File | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Xác minh chữ ký thất bại" }
Write-Host "[OK] Đã ký và xác minh: $File" -ForegroundColor Green
