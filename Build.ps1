# Build with the Windows .NET Framework C# compiler and Windows SDK metadata.
# Full tests are the default. No game, Discord, or running radio is required.
[CmdletBinding()]
param(
    [string] $WindowsMetadata,
    [switch] $SkipTests
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT -or
    -not [Environment]::Is64BitOperatingSystem) {
    throw 'Use 64-bit Windows with .NET Framework 4.8 and a Windows 10 or 11 SDK.'
}

if (-not $WindowsMetadata) {
    $kits = Join-Path $env:ProgramFiles 'Windows Kits\10\UnionMetadata'
    if (${env:ProgramFiles(x86)}) {
        $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata'
    }
    $WindowsMetadata = Get-ChildItem -Path "$kits\10.*\Windows.winmd" -File -ErrorAction SilentlyContinue |
        Sort-Object { [version]$_.Directory.Name } -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $WindowsMetadata -or -not (Test-Path -LiteralPath $WindowsMetadata -PathType Leaf)) {
    throw 'Install a Windows SDK or pass -WindowsMetadata with the full path to the SDK UnionMetadata Windows.winmd file.'
}
$WindowsMetadata = (Resolve-Path -LiteralPath $WindowsMetadata).ProviderPath
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$gac = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Runtime.WindowsRuntime'
$interop = Get-ChildItem -LiteralPath $gac -Filter 'System.Runtime.WindowsRuntime.dll' -File -Recurse -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $interop -or -not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The .NET Framework compiler and Windows Runtime interop library are required.'
}

$output = Join-Path $PSScriptRoot 'dist'
$testOutput = Join-Path $PSScriptRoot 'build\tests'
$app = Join-Path $output 'VodkaPresence.exe'
$null = [IO.Directory]::CreateDirectory($output)
$source = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File |
    Sort-Object Name | Select-Object -ExpandProperty FullName
$options = @(
    '/nologo', '/optimize+', '/platform:x64', '/codepage:65001',
    '/r:System.Web.Extensions.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
    '/r:System.Management.dll', "/r:$framework\System.Runtime.dll",
    "/r:$interop", "/r:$WindowsMetadata", "/r:$framework\System.Xaml.dll",
    "/r:$framework\WPF\PresentationCore.dll", "/r:$framework\WPF\PresentationFramework.dll",
    "/r:$framework\WPF\WindowsBase.dll", "/r:$framework\WPF\WindowsFormsIntegration.dll",
    '/resource:Settings.xaml,Settings.xaml', '/resource:Presence.ico,Presence.ico',
    '/resource:Emojis.json,Emojis.json'
)

Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    & $compiler @options /target:winexe /win32icon:Presence.ico "/out:$app" @source
    if ($LASTEXITCODE) { throw 'Application build failed.' }

    if (-not $SkipTests) {
        $null = [IO.Directory]::CreateDirectory($testOutput)
        & $compiler /nologo /platform:x64 /codepage:65001 /target:exe "/out:$testOutput\BridgeProbe.exe" "$PSScriptRoot\tests\BridgeProbe.cs"
        if ($LASTEXITCODE) { throw 'Synthetic bridge build failed.' }

        $tests = @('FormatTest', 'FrameRatesTest', 'SignalTest', 'SettingsTest',
                   'OptionsTest', 'SessionTest', 'PresencePipeTest', 'ActivityTest', 'MotionTest', 'RefreshTest')
        foreach ($test in $tests) {
            & $compiler @options /target:exe "/main:$test" "/out:$testOutput\$test.exe" @source "$PSScriptRoot\tests\$test.cs"
            if ($LASTEXITCODE) { throw "Could not build $test." }
            Push-Location -LiteralPath $testOutput
            try {
                & ".\$test.exe"
                if ($LASTEXITCODE) { throw "$test failed." }
            } finally {
                Pop-Location
            }
        }
    }
    $digest = (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash.ToLowerInvariant()
    "$digest  VodkaPresence.exe" | Set-Content -LiteralPath "$output\SHA256SUMS.txt" -Encoding Ascii
    Write-Output "Built $app"
} finally {
    Pop-Location
}
