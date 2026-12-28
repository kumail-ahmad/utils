$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$outExe = Join-Path $PSScriptRoot "ScreenMimic.exe"
$manifest = Join-Path $PSScriptRoot "app.manifest"
$sources = @(
    (Join-Path $PSScriptRoot "NativeMethods.cs"),
    (Join-Path $PSScriptRoot "MacroModels.cs"),
    (Join-Path $PSScriptRoot "InputEngine.cs"),
    (Join-Path $PSScriptRoot "MainForm.cs"),
    (Join-Path $PSScriptRoot "Program.cs")
)

& $csc /nologo /target:winexe /platform:anycpu /optimize+ `
    /win32manifest:$manifest `
    /out:$outExe `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Runtime.Serialization.dll `
    $sources

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built $outExe ($([Math]::Round((Get-Item $outExe).Length / 1KB, 1)) KB)"
