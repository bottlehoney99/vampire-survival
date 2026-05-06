$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$port = 5173
$server = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $port)
$server.Start()
Write-Host "UNIX6 Vanguard server running at http://localhost:$port/"

$mime = @{
  ".html" = "text/html; charset=utf-8"
  ".css" = "text/css; charset=utf-8"
  ".js" = "text/javascript; charset=utf-8"
  ".json" = "application/json; charset=utf-8"
}

while ($true) {
  $client = $server.AcceptTcpClient()
  try {
    $stream = $client.GetStream()
    $reader = [System.IO.StreamReader]::new($stream, [System.Text.Encoding]::ASCII, $false, 1024, $true)
    $request = $reader.ReadLine()
    while (($line = $reader.ReadLine()) -ne $null -and $line.Length -gt 0) {}

    $url = "/"
    if ($request -match "^[A-Z]+\s+([^\s]+)") { $url = $Matches[1] }
    $path = [Uri]::UnescapeDataString(($url.Split("?")[0]).TrimStart("/"))
    if ([string]::IsNullOrWhiteSpace($path)) { $path = "index.html" }
    $full = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine($root, $path))

    if (-not $full.StartsWith($root) -or -not [System.IO.File]::Exists($full)) {
      $body = [System.Text.Encoding]::UTF8.GetBytes("Not found")
      $header = "HTTP/1.1 404 Not Found`r`nContent-Length: $($body.Length)`r`nContent-Type: text/plain; charset=utf-8`r`nConnection: close`r`n`r`n"
    } else {
      $ext = [System.IO.Path]::GetExtension($full).ToLowerInvariant()
      $type = if ($mime.ContainsKey($ext)) { $mime[$ext] } else { "application/octet-stream" }
      $body = [System.IO.File]::ReadAllBytes($full)
      $header = "HTTP/1.1 200 OK`r`nContent-Length: $($body.Length)`r`nContent-Type: $type`r`nCache-Control: no-store`r`nConnection: close`r`n`r`n"
    }

    $headBytes = [System.Text.Encoding]::ASCII.GetBytes($header)
    $stream.Write($headBytes, 0, $headBytes.Length)
    $stream.Write($body, 0, $body.Length)
  } finally {
    $client.Close()
  }
}
