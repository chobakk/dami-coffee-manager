# Downloads the one-time Windows 7 extras into installer/prereqs (run on a Windows build machine).
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$dir = Join-Path $PSScriptRoot 'prereqs'
New-Item -ItemType Directory -Force $dir | Out-Null

function From-Catalog([string]$query, [string]$titleLike, [string]$out) {
  $html = (Invoke-WebRequest "https://www.catalog.update.microsoft.com/Search.aspx?q=$([uri]::EscapeDataString($query))" -UseBasicParsing).Content
  $hits = [regex]::Matches($html, "id=.([0-9a-f\-]{36})_link.[^>]*>\s*([^<]+?)\s*<")
  foreach ($h in $hits) { Write-Host "  catalog: $($h.Groups[2].Value)" }
  $hit = $hits | Where-Object { $_.Groups[2].Value -like $titleLike } | Select-Object -First 1
  if (-not $hit) { throw "Nothing in the Update Catalog like '$titleLike'" }
  $id = $hit.Groups[1].Value
  $body = @{ updateIDs = "[{`"size`":0,`"languages`":`"`",`"uidInfo`":`"$id`",`"updateID`":`"$id`"}]" }
  $dlg = (Invoke-WebRequest 'https://www.catalog.update.microsoft.com/DownloadDialog.aspx' -Method Post -Body $body -UseBasicParsing).Content
  $url = [regex]::Matches($dlg, "downloadInformation\[0\]\.files\[0\]\.url = '([^']+)'")[0].Groups[1].Value
  Write-Host "$out <- $url"
  Invoke-WebRequest $url -OutFile (Join-Path $dir $out) -UseBasicParsing
}

Write-Host "Visual C++ 2015-2019 x64"
Invoke-WebRequest 'https://aka.ms/vs/16/release/vc_redist.x64.exe' -OutFile (Join-Path $dir 'vc_redist.x64.exe') -UseBasicParsing
Write-Host "KB3063858"
$kb = Join-Path $dir 'Windows6.1-KB3063858-x64.msu'
$found = $false
foreach ($page in 'https://www.microsoft.com/en-us/download/details.aspx?id=47442', 'https://www.microsoft.com/en-us/download/confirmation.aspx?id=47442') {
  try {
    $html = (Invoke-WebRequest $page -UseBasicParsing).Content
    $m = [regex]::Match($html, 'https://download\.microsoft\.com/[^"''\s]*KB3063858-x64\.msu')
    if ($m.Success) { Write-Host "KB <- $($m.Value)"; Invoke-WebRequest $m.Value -OutFile $kb -UseBasicParsing; $found = $true; break }
    Write-Host "  no msu link on $page"
  } catch { Write-Host "  $page failed: $($_.Exception.Message)" }
}
if (-not $found) { From-Catalog 'KB3063858 Windows 7' '*Windows 7*x64*' 'Windows6.1-KB3063858-x64.msu' }
Write-Host "KB2999226 (Universal C Runtime for Windows 7)"
$ucrt = Join-Path $dir 'Windows6.1-KB2999226-x64.msu'
foreach ($page in 'https://www.microsoft.com/en-us/download/details.aspx?id=49093', 'https://www.microsoft.com/en-us/download/details.aspx?id=48234') {
  try {
    $html = (Invoke-WebRequest $page -UseBasicParsing).Content
    $m = [regex]::Match($html, 'https://download\.microsoft\.com/[^"''\s]*Windows6\.1-KB2999226-x64\.msu')
    if ($m.Success) { Write-Host "KB2999226 <- $($m.Value)"; Invoke-WebRequest $m.Value -OutFile $ucrt -UseBasicParsing; break }
    Write-Host "  no Win7 x64 msu on $page"
  } catch { Write-Host "  $page failed: $($_.Exception.Message)" }
}
if (-not (Test-Path $ucrt)) { From-Catalog 'KB2999226' '*Windows 7 for x64*' 'Windows6.1-KB2999226-x64.msu' }
Write-Host "WebView2 Runtime 109 (the last one for Windows 7)"
From-Catalog 'WebView2 Runtime 109.0.1518.140' '*Version 109*x64*1518.140*' 'WebView2Runtime-109-x64.exe'
Get-ChildItem $dir | Format-Table Name, Length | Out-String | Write-Host
