Add-Type -AssemblyName System.Net, System.Net.WebSockets
Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
public static class KB { [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk); }
'@

$root = $PSScriptRoot
$http = [System.Net.HttpListener]::new()
$http.Prefixes.Add('http://localhost:8787/')
$http.Start()

$clients = [System.Collections.ArrayList]::new()

$keyMap = @{ 0x57='W'; 0x41='A'; 0x53='S'; 0x44='D'; 0x20='SPACE'; 0xA0='SHIFT_L'; 0xA2='CTRL_L'; 0x51='Q'; 0x45='E'; 0x52='R'; 0x46='F'; 0x31='1'; 0x32='2'; 0x33='3'; 0x34='4'; 0x35='5' }

$lastKeys = @()
$lastMouse = @{ X=0; Y=0 }
$mouseDir = 'right'
$moveTicks = 0

function SendAll($msg) {
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($msg)
    $seg = [System.ArraySegment[byte]]::new($bytes)
    foreach ($c in $clients.ToArray()) {
        try { $c.SendAsync($seg, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, [System.Threading.CancellationToken]::None).Wait() }
        catch { $clients.Remove($c) | Out-Null }
    }
}

$httpJob = Start-Job -ScriptBlock {
    param($port, $root)
    $http = [System.Net.HttpListener]::new()
    $http.Prefixes.Add("http://localhost:$port/")
    $http.Start()
    while ($http.IsListening) {
        $ctx = $http.GetContext()
        $req = $ctx.Request
        $res = $ctx.Response
        $path = $req.Url.LocalPath
        if ($path -eq '/') { $path = '/cat.html' }
        $file = Join-Path $root $path.TrimStart('/')
        if (Test-Path $file) {
            if ($path -match '\.(png)$') { $res.ContentType = 'image/png' }
            elseif ($path -match '\.(html)$') { $res.ContentType = 'text/html; charset=utf-8' }
            $bytes = [IO.File]::ReadAllBytes($file)
            $res.OutputStream.Write($bytes, 0, $bytes.Length)
        } else { $res.StatusCode = 404 }
        $res.Close()
    }
} -ArgumentList 8787, $root

$wsJob = Start-Job -ScriptBlock {
    $listener = [System.Net.HttpListener]::new()
    $listener.Prefixes.Add('http://localhost:8788/')
    $listener.Start()
    $clients = [System.Collections.ArrayList]::new()
    while ($listener.IsListening) {
        $ctx = $listener.GetContext()
        if ($ctx.Request.IsWebSocketRequest) {
            $wsCtx = $ctx.AcceptWebSocketAsync($null).Result
            $clients.Add($wsCtx.WebSocket) | Out-Null
        }
    }
}

Write-Host "Servidor rodando: http://localhost:8787/cat.html | WebSocket: ws://localhost:8788/"
Write-Host "Pressione Ctrl+C para parar"

while ($true) {
    Start-Sleep -Milliseconds 50
    
    $nowKeys = @()
    foreach ($vk in $keyMap.Keys) {
        if ([KB]::GetAsyncKeyState($vk) -band 0x8000) { $nowKeys += $keyMap[$vk] }
    }
    if (($nowKeys -join ',') -ne ($lastKeys -join ',')) {
        $lastKeys = $nowKeys
        SendAll ('{"type":"keys","keys":' + ($nowKeys | ConvertTo-Json -Compress) + '}')
    }
    
    Add-Type -AssemblyName System.Windows.Forms
    $m = [System.Windows.Forms.Cursor]::Position
    $dx = $m.X - $lastMouse.X
    $dy = $m.Y - $lastMouse.Y
    $lastMouse = @{ X=$m.X; Y=$m.Y }
    if ([Math]::Abs($dx) -ge 5 -or [Math]::Abs($dy) -ge 5) {
        $mouseDir = if ([Math]::Abs($dx) -ge [Math]::Abs($dy)) { if ($dx -gt 0) { 'right' } else { 'left' } } else { if ($dy -gt 0) { 'down' } else { 'up' } }
        $moveTicks = 10
        SendAll ('{"type":"mouse","dir":"' + $mouseDir + '","ticks":' + $moveTicks + '}')
    } elseif ($moveTicks -gt 0) {
        $moveTicks--
    }
}
