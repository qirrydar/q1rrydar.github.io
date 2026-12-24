param(
    [string]$Mirror = (Join-Path $PSScriptRoot '..\EditorMirror\KvantMirror.exe'),
    [string]$Output = (Join-Path $PSScriptRoot 'KvantOffline.exe')
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$hash = (Get-FileHash -LiteralPath $Mirror -Algorithm SHA256).Hash
$source = Join-Path $PSScriptRoot 'KvantOffline.cs'
$shared = Join-Path $PSScriptRoot '..\EditorMirror\LaunchSafety.cs'
$pin = Join-Path ([IO.Path]::GetTempPath()) ('Offline-' + [Guid]::NewGuid().ToString('N') + '.cs')
try {
    Set-Content -LiteralPath $pin -Encoding ASCII -Value ('internal static class OfflineBuild { internal const string MirrorDigest = "' + $hash + '"; }')
    & $compiler /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 "/out:$Output" $source $shared $pin
    if ($LASTEXITCODE -ne 0) { throw 'Offline build failed.' }
    Write-Host "Offline launcher built for KvantMirror SHA-256 $hash"
}
finally {
    if (Test-Path -LiteralPath $pin) { Remove-Item -LiteralPath $pin }
}
