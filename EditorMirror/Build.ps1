param([switch]$Check, [switch]$Demo)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$sourceDirectories = 'EditorCore', 'EditorDemo', 'EditorMirror'
$sources = foreach ($directory in $sourceDirectories) {
    Get-ChildItem (Join-Path $root $directory) -Filter '*.cs' |
        Where-Object Name -ne 'SmokeCheck.cs' | ForEach-Object FullName
}

$flags = @('/nologo', '/platform:x86', '/optimize+', '/codepage:65001')
if (!$Demo) { $flags += '/define:MIRROR' }
$referencePath = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.0'
if (Test-Path (Join-Path $referencePath 'mscorlib.dll')) {
    $flags += '/noconfig', '/nostdlib+'
    foreach ($assembly in 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Xml', 'System.Xml.Linq', 'Microsoft.VisualBasic') {
        $flags += '/reference:' + (Join-Path $referencePath ($assembly + '.dll'))
    }
}
else {
    Write-Host 'The .NET 4.0 reference pack is absent. Compiling with the installed v4 CLR libraries.'
    $flags += '/reference:Microsoft.VisualBasic.dll'
}

if ($Check) {
    $checkPath = Join-Path ([IO.Path]::GetTempPath()) ('KvantCheck-' + [Guid]::NewGuid().ToString('N') + '.exe')
    try {
        & $compiler @flags /target:exe "/out:$checkPath" @sources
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
Get-Item -LiteralPath $target
