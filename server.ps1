$port = 8787
$root = $PSScriptRoot
$http = [System.Net.HttpListener]::new()
$http.Prefixes.Add("http://localhost:$port/")
$http.Start()
Write-Host "Servidor rodando em http://localhost:$port/ - Ctrl+C para parar"

while ($http.IsListening) {
    $ctx = $http.GetContext()
    $req = $ctx.Request
    $res = $ctx.Response
    
    $path = $req.Url.LocalPath
    if ($path -eq '/') { $path = '/cat.html' }
    
    $file = Join-Path $root $path.TrimStart('/')
    
    if ($path -match '\.(png|jpg|jpeg|gif|webp)$' -and (Test-Path $file)) {
        $res.ContentType = 'image/' + $path.Split('.')[-1]
        $bytes = [IO.File]::ReadAllBytes($file)
        $res.OutputStream.Write($bytes, 0, $bytes.Length)
    }
    elseif ($path -eq '/cat.html') {
        $res.ContentType = 'text/html; charset=utf-8'
        $html = [IO.File]::ReadAllText((Join-Path $root 'cat.html'), [Text.Encoding]::UTF8)
        $bytes = [Text.Encoding]::UTF8.GetBytes($html)
        $res.OutputStream.Write($bytes, 0, $bytes.Length)
    }
    elseif ($path -eq '/config') {
        $res.ContentType = 'application/json'
        $cfg = @{ pasta = 'assets'; fps = 24 } | ConvertTo-Json
        $bytes = [Text.Encoding]::UTF8.GetBytes($cfg)
        $res.OutputStream.Write($bytes, 0, $bytes.Length)
    }
    else {
        $res.StatusCode = 404
    }
    
    $res.Close()
}
