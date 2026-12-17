# Optional development dependency. Do not run this on the instrument PC.
$ErrorActionPreference = 'Stop'
$cache = Join-Path (Split-Path -Parent $PSScriptRoot) 'QuantCheck'
$destination = Join-Path $cache 'net40\build\.NETFramework\v4.0'
$package = Join-Path $cache 'net40-1.0.3.nupkg'
$sha256 = '54D6E20A1B61CAF79395D6D71D091265E81F5A5705AC4AE52AF45CA143C3C694'
[IO.Directory]::CreateDirectory($destination) | Out-Null
if (!(Test-Path -LiteralPath $package)) {
    $url = 'https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net40/1.0.3/microsoft.netframework.referenceassemblies.net40.1.0.3.nupkg'
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $package
}
if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -ne $sha256) {
    throw 'Unexpected reference package checksum. No files extracted.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($package)
try {
    foreach ($name in 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Xml', 'System.Xml.Linq', 'Microsoft.VisualBasic', 'WindowsBase') {
        $entry = $archive.GetEntry("build/.NETFramework/v4.0/$name.dll")
        if (!$entry) { throw "Missing $name.dll" }
        $target = Join-Path $destination $entry.Name
        if (!(Test-Path -LiteralPath $target)) {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target)
        }
    }
}
finally { $archive.Dispose() }
Write-Host "Reference pack ready in $destination"
