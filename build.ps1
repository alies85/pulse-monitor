param([switch]$NoRestore, [switch]$SmokeTest)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE) { throw "dotnet failed with exit code $LASTEXITCODE" }
}
try {
    if (!$NoRestore) { Invoke-DotNet restore PulseMonitor.slnx }
    Invoke-DotNet run --project tests/Checks -c Release --no-restore
    $out = Join-Path $PSScriptRoot 'artifacts'
    $app = Join-Path $out 'app'
    if (Test-Path $app) { Move-Item -LiteralPath $app -Destination (Join-Path $out ("previous-" + [guid]::NewGuid().ToString("N"))) }
    Invoke-DotNet publish src/Monitor -c Release --no-restore -o $app
    foreach ($name in 'App.xbf','PulseMonitor.pri','Pulse.ico','Pulse.png','PulseMonitor.exe') {
        if (!(Test-Path (Join-Path $app $name))) { throw "Missing resource $name" }
    }
    if ($SmokeTest) {
        $start = Get-Date
        $process = Start-Process "$app\PulseMonitor.exe" -ArgumentList '--check' -PassThru
        if (!$process.WaitForExit(60000) -or $process.ExitCode -ne 0 -or
            (Get-Item "$env:LOCALAPPDATA\PulseNet\SelfTest\checked.txt").LastWriteTime -lt $start) {
            throw 'WinUI smoke test failed'
        }
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = Join-Path $out 'app.zip'
    if (Test-Path $zip) { Remove-Item -LiteralPath $zip }
    [IO.Compression.ZipFile]::CreateFromDirectory($app, $zip)
    Invoke-DotNet publish src/Setup -c Release --no-restore -o "$out\setup"
    Get-FileHash "$out\setup\PulseSetup.exe"
} finally {
    Pop-Location
}
