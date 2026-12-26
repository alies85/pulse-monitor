param(
    [Parameter(Mandatory)][string]$Identity,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][string]$PublisherDisplayName,
    [version]$Version = '3.8.1.0',
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$app = Join-Path $root 'artifacts/store-app'
if (!$SkipBuild) {
    if (Test-Path $app) {
        Move-Item -LiteralPath $app -Destination "$app-previous-$([guid]::NewGuid().ToString('N'))"
    }
    dotnet publish "$root/src/Monitor" -r win-x64 -c Release --self-contained true -p:DebugType=None -p:StorePackage=true -o $app
    if ($LASTEXITCODE) { throw 'Publish failed' }
}
foreach ($file in 'App.xbf','PulseMonitor.pri','PulseMonitor.exe','Pulse.ico','Pulse.png','coreclr.dll') {
    if (!(Test-Path "$app/$file")) { throw "Missing $file" }
}
$tool = Get-ChildItem "C:/Program Files (x86)/Windows Kits/10/bin/*/x64/makeappx.exe" |
    Sort-Object FullName -Descending | Select-Object -First 1
if (!$tool) { throw 'Install the Windows SDK including MakeAppx.exe.' }
function EscapeXml([string]$value) { [Security.SecurityElement]::Escape($value) }
Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Image]::FromFile("$app/Pulse.png")
try {
    foreach ($size in 44,50,150) {
        $image = [Drawing.Bitmap]::new($icon, $size, $size)
        try { $image.Save("$app/Logo$size.png", [Drawing.Imaging.ImageFormat]::Png) }
        finally { $image.Dispose() }
    }
} finally { $icon.Dispose() }
@"
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
 xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
 IgnorableNamespaces="uap rescap">
 <Identity Name="$(EscapeXml $Identity)" Publisher="$(EscapeXml $Publisher)" Version="$Version" ProcessorArchitecture="x64" />
 <Properties>
  <DisplayName>Pulse Monitor</DisplayName>
  <PublisherDisplayName>$(EscapeXml $PublisherDisplayName)</PublisherDisplayName>
  <Logo>Logo50.png</Logo>
 </Properties>
 <Dependencies>
  <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0" />
 </Dependencies>
 <Resources><Resource Language="en-us"/></Resources>
 <Applications>
  <Application Id="PulseMonitor" Executable="PulseMonitor.exe" EntryPoint="Windows.FullTrustApplication">
   <uap:VisualElements DisplayName="Pulse Monitor" Description="Network monitor and usage alerts"
     BackgroundColor="transparent" Square150x150Logo="Logo150.png" Square44x44Logo="Logo44.png" />
  </Application>
 </Applications>
 <Capabilities>
  <rescap:Capability Name="runFullTrust"/>
  <rescap:Capability Name="allowElevation"/>
 </Capabilities>
</Package>
"@ | Set-Content "$app/AppxManifest.xml" -Encoding utf8
$package = "$root/artifacts/PulseMonitor-$Identity-$Version-x64.msix"
& $tool.FullName pack /o /d $app /p $package
if ($LASTEXITCODE) { throw 'MakeAppx failed' }
Get-FileHash $package
