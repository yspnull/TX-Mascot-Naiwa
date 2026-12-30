[CmdletBinding()]
param([switch]$IncludeDragon)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The x64 .NET Framework C# compiler is required.' }
$flags = @('/nologo','/optimize+','/target:winexe','/platform:x64','/codepage:65001',
           '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:Microsoft.CSharp.dll')
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path 'release' -Force | Out-Null
    $resources = @()
    if ($IncludeDragon) {
        if (!(Test-Path -LiteralPath 'local\atlas.png' -PathType Leaf)) {
            throw 'Put your optional sprite sheet in local\atlas.png or omit -IncludeDragon.'
        }
        $resources += '/resource:local\atlas.png,atlas.png'
    }
    $sources = Get-ChildItem -LiteralPath src -File -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
    & $compiler @flags @resources /out:release\DoulongTX.exe /main:Entry @sources
    if ($LASTEXITCODE) { throw 'Companion build failed.' }
    & $compiler @flags /out:release\RestoreTX.exe /main:RestoreEntry src\Native.cs src\Startup.cs
    if ($LASTEXITCODE) { throw 'Restore utility build failed.' }
    # Keep the optional recording and its notices together outside the EXE.
    if (Test-Path -LiteralPath 'assets\laugh-source.wav' -PathType Leaf) {
        foreach ($name in 'LICENCE.txt','NOTICE.md','laugh-source.wav') {
            $target = Join-Path 'release' $name
            if ($name -eq 'laugh-source.wav' -and (Test-Path -LiteralPath $target)) {
                if ((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath 'assets\laugh-source.wav').Hash) {
                    Write-Warning 'Kept the existing recording in release. Move it elsewhere to restore the bundled audio.'
                }
                continue
            }
            Copy-Item -LiteralPath (Join-Path 'assets' $name) -Destination $target -Force
        }
    }
    Write-Output 'Built release\DoulongTX.exe and release\RestoreTX.exe.'
} finally {
    Pop-Location
}
