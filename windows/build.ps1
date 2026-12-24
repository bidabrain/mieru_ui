param([ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version='0.0.0')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force build | Out-Null
    $package = Join-Path $PSScriptRoot 'build\zxing.zip'
    if (!(Test-Path $package)) {
        Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/zxing.net/0.16.10/zxing.net.0.16.10.nupkg' -UseBasicParsing -OutFile $package
    }
    if ((Get-FileHash $package).Hash -ne 'D27ACE46197FE68B97607943AAE6B76C4CA4A7A5ED28044B0F4BA61D33A70350') {
        throw 'Unexpected ZXing.Net package hash'
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('lib/net48/zxing.dll'), (Join-Path $PSScriptRoot 'build\zxing.dll'), $true)
    } finally { $archive.Dispose() }
    "[assembly:System.Reflection.AssemblyVersion(""$Version.0"")]" | Set-Content build\Version.cs -Encoding ASCII
    $sources = (Get-ChildItem *.cs).FullName
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /win32icon:Mieru.ico /resource:mark.png /resource:mountains.png /target:winexe /platform:x64 /codepage:65001 /optimize+ /reference:build\zxing.dll,System.Web.dll,System.Security.dll,System.Web.Extensions.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll /out:build\Mieru.exe build\Version.cs $sources
    if ($LASTEXITCODE) { throw 'GUI build failed' }
    go -C ../android/core build -tags with_gvisor -ldflags="-s -w" -o ../../windows/build/mieru-core.exe ../../windows/core.go
    if ($LASTEXITCODE) { throw 'Core build failed' }
    Copy-Item ../android/LICENSE build/LICENSE
    Copy-Item README.md build/README.txt
    Copy-Item Apache-2.0.txt build/Apache-2.0.txt
    $files = 'build/Mieru.exe','build/mieru-core.exe','build/LICENSE','build/README.txt','build/zxing.dll','build/Apache-2.0.txt'
    for ($attempt=1; ; $attempt++) {
        try {
            Compress-Archive -Force -Path $files -DestinationPath build/Mieru-Windows-x64.zip
            break
        } catch {
            if ($attempt -ge 3) { throw }
            Start-Sleep -Seconds 2
        }
    }
} finally { Pop-Location }
