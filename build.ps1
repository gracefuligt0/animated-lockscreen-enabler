[CmdletBinding()]
param([switch]$Test, [switch]$MediaTest, [switch]$Package)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
$version = (Get-Content -LiteralPath "$root\VERSION" -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a three-part VERSION.' }

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path $framework)) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$compiler = Join-Path $framework 'csc.exe'
$out = (New-Item -ItemType Directory -Force "$root\build").FullName
$references = @('System.Xaml', 'System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions',
                'WPF\WindowsBase', 'WPF\PresentationFramework', 'WPF\PresentationCore')
$flags = @('/nologo', '/optimize+', '/warnaserror+', '/platform:anycpu', '/codepage:65001',
           "/resource:$root\src\Settings.xaml,Settings.xaml", "/win32manifest:$root\src\app.manifest")
foreach ($name in $references) { $flags += "/reference:$framework\$name.dll" }
$sources = @(Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName)
$versionFile = Join-Path $out 'Version.cs'
Set-Content $versionFile "[assembly: System.Reflection.AssemblyVersion(""$version.0"")]" -Encoding ASCII
$sources += $versionFile
& $compiler @flags /target:winexe "/out:$out\Afterglow.scr" @sources
if ($LASTEXITCODE) { throw 'Screen saver compilation failed.' }

if ($Test -or $MediaTest) {
    & $compiler @flags /target:exe /main:Afterglow.Tests "/out:$out\Tests.exe" @sources "$root\tests\Tests.cs"
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    $arguments = @("$root\tests\loop.mp4")
    if ($MediaTest) { $arguments += '--media' }
    & "$out\Tests.exe" @arguments
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}

if ($Package) {
    $archive = "$out\Afterglow-$version-windows.zip"
    Compress-Archive -LiteralPath "$out\Afterglow.scr", "$root\README.md" -DestinationPath $archive -Force
    $hash = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $(Split-Path $archive -Leaf)" | Set-Content "$archive.sha256" -Encoding ASCII
    Write-Output $archive
}
