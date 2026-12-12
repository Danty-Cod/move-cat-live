Set-Location 'e:\cs\Counter Strike\Cat Danty\CatDanty'
$port = 8787
$http = [System.Net.HttpListener]::new()
$http.Prefixes.Add("http://+:$port/")
$http.Start()
Write-Host "Servidor Cat Danty rodando em http://localhost:$port/cat.html" -ForegroundColor Green
Write-Host "Feche esta janela para parar o servidor" -ForegroundColor Yellow
while ($http.IsListening) {
    $ctx = $http.GetContext()
    $req = $ctx.Request
    $res = $ctx.Response
    $path = $req.Url.LocalPath
    if ($path -eq '/') { $path = '/cat.html' }
    $file = Join-Path 'e:\cs\Counter Strike\Cat Danty\CatDanty' $path.TrimStart('/')
    if (Test-Path $file) {
        if ($path -match '\.png$') { $res.ContentType = 'image/png' }
        elseif ($path -match '\.html$') { $res.ContentType = 'text/html; charset=utf-8' }
        else { $res.ContentType = 'application/octet-stream' }
        $bytes = [IO.File]::ReadAllBytes($file)
        $res.OutputStream.Write($bytes, 0, $bytes.Length)
    } else {
        $res.StatusCode = 404
    }
    $res.Close()
}
