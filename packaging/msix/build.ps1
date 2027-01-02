param(
    [Parameter(Mandatory)][string]$X64,
    [Parameter(Mandatory)][string]$Arm64,
    [Parameter(Mandatory)][string]$Icon,
    [Parameter(Mandatory)][string]$Notices,
    [Parameter(Mandatory)][string]$Out,
    [string]$Version,
    [string]$Publisher = 'CN=OpenAoW Prototype',
    [string]$Identity = 'OpenAoW',
    [string]$MakeAppx = 'makeappx.exe'
)

$ErrorActionPreference = 'Stop'
if (-not $Version) {
    [xml]$props = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../../Directory.Build.props')
    $desktopVersion = $props.Project.PropertyGroup.Version | Where-Object { $_ }
    $Version = "$desktopVersion.0"
}
if ($Version -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw 'Use four numeric components for the package version'
}
if (Test-Path -LiteralPath $Out) { throw "Output already exists: $Out" }
if (-not (Get-ChildItem -LiteralPath $Notices -File)) { throw 'Supply bundled library notices' }
Add-Type -AssemblyName System.Drawing
$output = (New-Item -ItemType Directory -Path $Out).FullName
$packages = (New-Item -ItemType Directory -Path (Join-Path $output 'packages')).FullName
$image = [Drawing.Image]::FromFile((Resolve-Path -LiteralPath $Icon).ProviderPath)
try {
    foreach ($payload in @(
        @{ Architecture = 'x64'; Directory = $X64; Machine = 0x8664 },
        @{ Architecture = 'arm64'; Directory = $Arm64; Machine = 0xAA64 }
    )) {
        $binary = Join-Path $payload.Directory 'OpenAoW.exe'
        $reader = [IO.BinaryReader]::new([IO.File]::OpenRead((Resolve-Path -LiteralPath $binary).ProviderPath))
        try {
            $reader.BaseStream.Position = 0x3c
            $reader.BaseStream.Position = $reader.ReadInt32()
            if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne $payload.Machine) {
                throw "Wrong executable architecture: $binary"
            }
        } finally { $reader.Dispose() }

        $architecture = $payload.Architecture
        $stage = Join-Path $output $architecture
        Copy-Item -LiteralPath $payload.Directory -Destination $stage -Recurse
        Copy-Item -LiteralPath $Notices -Destination (Join-Path $stage 'Licenses') -Recurse
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../../LICENSE') -Destination (Join-Path $stage 'Licenses/COPYING')
        $assets = (New-Item -ItemType Directory -Path (Join-Path $stage 'Assets')).FullName
        foreach ($logo in @(
            @{ File = 'StoreLogo.png'; Edge = 50 },
            @{ File = 'Square150x150Logo.png'; Edge = 150 },
            @{ File = 'Square44x44Logo.png'; Edge = 44 }
        )) {
            $bitmap = [Drawing.Bitmap]::new($image, $logo.Edge, $logo.Edge)
            try { $bitmap.Save((Join-Path $assets $logo.File), [Drawing.Imaging.ImageFormat]::Png) }
            finally { $bitmap.Dispose() }
        }
        [xml]$manifest = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'AppxManifest.xml')
        $manifest.Package.Identity.Name = $Identity
        $manifest.Package.Identity.Version = $Version
        $manifest.Package.Identity.Publisher = $Publisher
        $manifest.Package.Identity.ProcessorArchitecture = $architecture
        $manifest.Save((Join-Path $stage 'AppxManifest.xml'))
        & $MakeAppx pack /d $stage /p (Join-Path $packages "OpenAoW-$architecture.msix")
        if ($LASTEXITCODE -ne 0) { throw "MakeAppx pack failed for $architecture" }
    }
} finally { $image.Dispose() }
& $MakeAppx bundle /d $packages /p (Join-Path $output "OpenAoW-$Version.msixbundle") /bv $Version
if ($LASTEXITCODE -ne 0) { throw 'MakeAppx bundle failed' }
