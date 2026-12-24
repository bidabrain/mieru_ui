$ErrorActionPreference = 'Stop'
$sample = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes('mierus://test:dummy@example.com?port=443&protocol=TCP'))
$exe = Join-Path $PSScriptRoot 'build\mieru-core.exe'
$savedEncoding = $OutputEncoding
$savedInput = [Console]::InputEncoding
try {
    [Console]::InputEncoding = [Text.Encoding]::UTF8
    foreach ($bom in @($false, $true)) {
        $OutputEncoding = [Text.UTF8Encoding]::new($bom)
        $reply = @($sample | & $exe list - 0)
        if ($LASTEXITCODE -ne 0 -or !($reply -match '^NODE ')) {
            throw "Import failed (BOM=$bom, exit=$LASTEXITCODE): $reply"
        }
    }
} finally {
    $OutputEncoding = $savedEncoding
    [Console]::InputEncoding = $savedInput
}
$probe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$probe.Start()
$port = $probe.LocalEndpoint.Port
function Start-TestCore {
    $info = [Diagnostics.ProcessStartInfo]::new($exe,"0 global $port")
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $script:proc = [Diagnostics.Process]::Start($info)
    $proc.StandardInput.WriteLine($sample)
    do {
        $task = $proc.StandardOutput.ReadLineAsync()
        if (!$task.Wait(15000) -or $null -eq $task.Result) { throw 'Core failed to respond' }
    } until ($task.Result -match '^(READY|ERROR )')
    return $task.Result
}
function Stop-TestCore {
    if ($proc -and !$proc.HasExited) {
        $proc.StandardInput.Close()
        if (!$proc.WaitForExit(3000)) { $proc.Kill(); throw 'Core failed to exit' }
    }
}
try {
    if ((Start-TestCore) -notlike 'ERROR *') { throw 'Port collision missed' }
} finally { $probe.Stop(); Stop-TestCore }
try {
    if ((Start-TestCore) -ne 'READY') { throw 'Startup failed' }
    $client = [Net.Sockets.TcpClient]::new('127.0.0.1',$port)
    $stream = $client.GetStream()
    $stream.ReadTimeout = 3000
    $stream.Write([byte[]](5,1,0),0,3)
    if ($stream.ReadByte() -ne 5 -or $stream.ReadByte() -ne 0) { throw 'SOCKS handshake failed' }
} finally {
    if ($client) { $client.Dispose() }
    Stop-TestCore
}
$probe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,$port)
$probe.Start()
$probe.Stop()
'Windows smoke test passed'
Push-Location $PSScriptRoot
try {
    $sources = (Get-ChildItem *.cs).FullName
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /win32icon:Mieru.ico /resource:mark.png /resource:mountains.png /platform:x64 /main:Integration /codepage:65001 /reference:build\zxing.dll,System.Web.dll,System.Security.dll,System.Web.Extensions.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll /out:build\Integration.exe tests\Integration.cs $sources
    if ($LASTEXITCODE) { throw 'Integration test build failed' }
    & .\build\Integration.exe
    if ($LASTEXITCODE) { throw 'Client integration failed' }
} finally { Pop-Location }
