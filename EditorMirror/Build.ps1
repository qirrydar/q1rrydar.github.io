param([switch]$Check, [switch]$Demo, [switch]$Release)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$sourceDirectories = 'EditorCore', 'EditorDemo', 'EditorMirror'
$sources = foreach ($directory in $sourceDirectories) {
    Get-ChildItem (Join-Path $root $directory) -Filter '*.cs' |
        Where-Object Name -ne 'SmokeCheck.cs' | ForEach-Object FullName
}

$flags = @('/nologo', '/platform:x86', '/optimize+', '/codepage:65001')
if (!$Demo) { $flags += '/define:MIRROR', '/define:CHECK' }
$referencePath = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.0'
$localPack = Join-Path $root 'QuantCheck\net40\build\.NETFramework\v4.0'
if (Test-Path (Join-Path $localPack 'mscorlib.dll')) { $referencePath = $localPack }
if (Test-Path (Join-Path $referencePath 'mscorlib.dll')) {
    Write-Host "Targeting .NET Framework 4.0 x86 using $referencePath"
    $flags += '/noconfig', '/nostdlib+'
    foreach ($assembly in 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Xml', 'System.Xml.Linq', 'Microsoft.VisualBasic', 'WindowsBase') {
        $flags += '/reference:' + (Join-Path $referencePath ($assembly + '.dll'))
    }
}
else {
    if ($Release) { throw 'Release requires .NET Framework 4.0 references. Run EditorMirror/PrepareNet40.ps1.' }
    Write-Host 'The .NET 4.0 reference pack is absent. Compiling with the installed v4 CLR libraries.'
    $flags += '/reference:Microsoft.VisualBasic.dll', ('/reference:' + (Join-Path (Split-Path $compiler) 'WPF\WindowsBase.dll'))
}

if ($Check -or $Release) {
    $checkPath = Join-Path ([IO.Path]::GetTempPath()) ('KvantCheck-' + [Guid]::NewGuid().ToString('N') + '.exe')
    try {
        $smoke = Join-Path $root 'EditorCore\SmokeCheck.cs'
        & $compiler @flags /main:SmokeCheck /target:exe "/out:$checkPath" @sources $smoke
        if ($LASTEXITCODE -ne 0) { throw 'Core check build failed.' }
        & $checkPath
        if ($LASTEXITCODE -ne 0) { throw 'Core check failed.' }
        & $compiler @flags /define:CHECK /target:exe "/out:$checkPath" @sources
        if ($LASTEXITCODE -ne 0) { throw 'Check build failed.' }
        foreach ($mode in '--check-ui', '--check-mirror') {
            & $checkPath $mode
            if ($LASTEXITCODE -ne 0) { throw "Check failed ($mode)." }
            Write-Host "Passed $mode."
        }
    }
    finally {
        if (Test-Path -LiteralPath $checkPath) { Remove-Item -LiteralPath $checkPath }
    }
}

$target = if ($Demo) { Join-Path $root 'EditorDemo\Kvant2A-Demo.exe' } else { Join-Path $PSScriptRoot 'KvantMirror.exe' }
& $compiler @flags /target:winexe "/out:$target" @sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
if ($Release -and !$Demo) {
    $pe = [IO.File]::ReadAllBytes($target)
    $start = [BitConverter]::ToInt32($pe, 60)
    if ([BitConverter]::ToUInt16($pe, $start+4) -ne 0x14c -or
        [BitConverter]::ToUInt16($pe, $start+72) -gt 5 -or
        ([BitConverter]::ToUInt16($pe, $start+72) -eq 5 -and [BitConverter]::ToUInt16($pe, $start+74) -gt 1)) {
        throw 'Unexpected PE machine or subsystem version for XP.'
    }
    & (Join-Path $PSScriptRoot 'CHECK-XP.cmd') --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Release executable self-test failed.' }
    $files = 'KvantMirror.exe', 'READ-ME.txt', 'SAMPLE.csv', 'SAMPLE-SERIES.csv', 'CHECK-XP.cmd', 'TEST-IMPORT.cmd' |
        ForEach-Object { Join-Path $PSScriptRoot $_ }
    Compress-Archive -LiteralPath $files -DestinationPath (Join-Path $root 'KvantMirror-XP.zip') -Force
}
Get-Item -LiteralPath $target
