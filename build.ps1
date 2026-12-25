# ===============================================================================
# HACHIHI NETWORK SCANNER PRO - POWERSHELL AUTO COMPILER (.NET 4.5+)
# ===============================================================================
Write-Host "===============================================================================" -ForegroundColor Cyan
Write-Host "  HACHIHI NETWORK SCANNER PRO - AUTO COMPILER (POWERSHELL ENGINE)" -ForegroundColor Cyan
Write-Host "  HACHIHI Enterprise Network Solutions" -ForegroundColor DarkCyan
Write-Host "===============================================================================" -ForegroundColor Cyan
Write-Host ""

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $ScriptDir

Write-Host "[*] Working directory: $ScriptDir" -ForegroundColor Gray
Write-Host "[*] Locating Microsoft C# Compiler (csc.exe)..." -ForegroundColor Yellow

$cscPath = $null

# 1. Check PATH
$cmd = Get-Command "csc.exe" -ErrorAction SilentlyContinue
if ($cmd) {
    $cscPath = $cmd.Source
}

# 2. Check 64-bit .NET Framework
if (-not $cscPath) {
    $p64 = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (Test-Path $p64) { $cscPath = $p64 }
}

# 3. Check 32-bit .NET Framework
if (-not $cscPath) {
    $p32 = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    if (Test-Path $p32) { $cscPath = $p32 }
}

if (-not $cscPath) {
    Write-Host "[!] ERROR: csc.exe not found on this computer." -ForegroundColor Red
    Write-Host "Please make sure .NET Framework 4.5+ is enabled in Windows Features." -ForegroundColor Yellow
    Read-Host "Press Enter to exit..."
    exit 1
}

Write-Host "[+] Found C# Compiler: $cscPath" -ForegroundColor Green
Write-Host "[*] Compiling HachihiNetworkScanner.exe..." -ForegroundColor Yellow

$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Data.dll",
    "/r:System.Xml.dll",
    "/r:System.Xml.Linq.dll",
    "/r:Microsoft.CSharp.dll",
    "/r:System.IO.Compression.dll"
)

$args = @(
    "/nologo",
    "/target:winexe",
    "/out:HachihiNetworkScanner.exe",
    "/optimize+",
    "/platform:anycpu",
    "/win32icon:icon.ico",
    "/win32manifest:app.manifest"
) + $refs + @("/recurse:*.cs")

$proc = Start-Process -FilePath $cscPath -ArgumentList $args -NoNewWindow -Wait -PassThru

if ($proc.ExitCode -eq 0 -and (Test-Path "HachihiNetworkScanner.exe")) {
    Write-Host ""
    Write-Host "===============================================================================" -ForegroundColor Green
    Write-Host "  [SUCCESS] HachihiNetworkScanner.exe COMPILED SUCCESSFULLY!" -ForegroundColor Green
    Write-Host "===============================================================================" -ForegroundColor Green
    Write-Host "  Output: $ScriptDir\HachihiNetworkScanner.exe" -ForegroundColor White
    Write-Host ""
    $ans = Read-Host "Do you want to run Hachihi Network Scanner now? (Y/N, default Y)"
    if ($ans -ne "N" -and $ans -ne "n") {
        Start-Process ".\HachihiNetworkScanner.exe"
    }
} else {
    Write-Host ""
    Write-Host "[!] Compilation failed with exit code $($proc.ExitCode)." -ForegroundColor Red
    Read-Host "Press Enter to exit..."
    exit 1
}
