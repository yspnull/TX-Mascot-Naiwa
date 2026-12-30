[CmdletBinding()]
param([string]$AudioFile)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The x64 .NET Framework C# compiler is required.' }
if ($AudioFile) { $AudioFile = (Resolve-Path -LiteralPath $AudioFile).Path }
$flags = @('/nologo','/optimize+','/platform:x64','/target:exe','/codepage:65001',
           '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:Microsoft.CSharp.dll')
$bin = Join-Path $PSScriptRoot 'release\tests'
New-Item -Path $bin -ItemType Directory -Force | Out-Null
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -File -Filter '*.cs' |
    Sort-Object Name | ForEach-Object { $_.FullName }
$cases = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -File -Filter '*Regression.cs' | Sort-Object Name)
if (!$cases.Count) { throw 'No tests found.' }
foreach ($case in $cases) {
    $name = $case.BaseName
    $exe = Join-Path $bin ($name + '.exe')
    & $compiler @flags "/main:$name" "/out:$exe" @sources $case.FullName
    if ($LASTEXITCODE) { throw "Build failed for $name" }
    if ($name -eq 'SoundRegression' -and $AudioFile) { & $exe $AudioFile }
    else { & $exe }
    if ($LASTEXITCODE) { throw "Test failed for $name" }
}
Write-Output "Passed $($cases.Count) test suites."
