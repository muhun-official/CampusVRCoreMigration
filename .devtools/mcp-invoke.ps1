# mcp-invoke.ps1 — minimal MCP Streamable HTTP client for the Unity MCP server
# (CoplayDev MCPForUnity at http://127.0.0.1:6666/mcp).
# Usage:  & .devtools\mcp-invoke.ps1 -Method tools/call -Params '{"name":"...","arguments":{...}}'
#         & .devtools\mcp-invoke.ps1 -Method tools/list
# Results: full JSON payload written to $env:TEMP\dsh_mcp_last.json; console shows
# a compact status line plus a short preview of the payload.

param(
  [Parameter(Mandatory = $true)][string]$Method,
  [string]$Params = '{}',
  [string]$OutFile = '',
  [switch]$SessionOnly
)

$ErrorActionPreference = 'Stop'
$base = 'http://127.0.0.1:6666/mcp'
$tmp = $env:TEMP
$sidFile = Join-Path $tmp 'dsh_unity_mcp.sid'
$lastFile = Join-Path $tmp 'dsh_mcp_last.json'
$script:requestId = Get-Random -Minimum 1000 -Maximum 2147483000

function Get-Sid { if (Test-Path $sidFile) { (Get-Content $sidFile -Raw).Trim() } else { '' } }
function Set-Sid([string]$v) { Set-Content -Path $sidFile -Value $v -NoNewline -Encoding ascii }

function Invoke-Rpc([int]$id, [string]$method, $paramsObj, [string]$sid) {
  $bodyObj = @{ jsonrpc = '2.0'; id = $id; method = $method }
  if ($paramsObj -ne $null) { $bodyObj.params = $paramsObj }
  $body = $bodyObj | ConvertTo-Json -Compress -Depth 40
  $hdrs = @{ 'Content-Type' = 'application/json'; 'Accept' = 'application/json, text/event-stream' }
  if ($sid) { $hdrs['mcp-session-id'] = $sid }
  $resp = Invoke-WebRequest -Uri $base -Method Post -Headers $hdrs -Body $body -UseBasicParsing -TimeoutSec 180
  $newSid = $null
  if ($resp.Headers -and $resp.Headers['mcp-session-id']) { $newSid = $resp.Headers['mcp-session-id'] }
  $dataLines = @()
  foreach ($line in ($resp.Content -split "`n")) {
    if ($line -like 'data:*') {
      $d = $line.Substring(5).Trim()
      if ($d) { $dataLines += $d }
    }
  }
  if ($dataLines.Count -eq 0) { $dataLines = @($resp.Content) }
  return @{ Data = $dataLines; NewSid = $newSid }
}

function Resolve-Result($dataLines) {
  # Prefer the JSON-RPC envelope whose id matches ours; fall back to last parseable data line.
  foreach ($raw in $dataLines) {
    try {
      $obj = $raw | ConvertFrom-Json
      if ($obj.id -ne $null -and "$($obj.id)" -eq "$($script:requestId)") { return $obj }
    } catch { }
  }
  for ($i = $dataLines.Count - 1; $i -ge 0; $i--) {
    try {
      $obj = $dataLines[$i] | ConvertFrom-Json
      if ($obj.jsonrpc) { return $obj }
    } catch { }
  }
  return $null
}

function Initialize-Session {
  $id = $script:requestId + 1
  $initParams = @{
    protocolVersion = '2025-06-18'
    capabilities    = @{}
    clientInfo      = @{ name = 'dsh-bridge'; version = '1.0.0' }
  }
  $r = Invoke-Rpc $id 'initialize' $initParams ''
  $obj = Resolve-Result $r.Data
  if (-not $obj -or $obj.error) { throw "initialize failed: $($obj | ConvertTo-Json -Compress)" }
  $sid = $r.NewSid
  if (-not $sid) { throw 'initialize returned no mcp-session-id header' }
  Set-Sid $sid
  Invoke-Rpc ($id + 1) 'notifications/initialized' $null $sid | Out-Null
  return $sid
}

$sid = Get-Sid
if (-not $sid) { $sid = Initialize-Session }
if ($SessionOnly) { Write-Output "session=$sid"; exit 0 }

try {
  $paramsObj = $null
  if ($Params -and $Params.Trim()) { $paramsObj = $Params | ConvertFrom-Json }
  $script:requestId++
  $r = Invoke-Rpc $script:requestId $Method $paramsObj $sid
  $obj = Resolve-Result $r.Data
  if (-not $obj) {
    Write-Output ("RAW-RESPONSE (no JSON-RPC envelope): " + (($r.Data | Select-Object -First 1)))
    exit 2
  }
  if ($obj.error) {
    # Possibly an expired/invalid session -> re-initialize and retry once.
    $code = $obj.error.code
    if ($code -eq -32600 -or $code -eq -32001 -or "$($obj.error.message)" -match 'session') {
      $sid = Initialize-Session
      $r = Invoke-Rpc $script:requestId $Method $paramsObj $sid
      $obj = Resolve-Result $r.Data
    }
    if ($obj.error) {
      Write-Output ("ERROR " + ($obj.error | ConvertTo-Json -Compress -Depth 20))
      exit 1
    }
  }
  $resultJson = $obj.result | ConvertTo-Json -Depth 60
  $target = if ($OutFile) { $OutFile } else { $lastFile }
  Set-Content -Path $target -Value $resultJson -Encoding utf8
  Write-Output ("OK bytes=" + $resultJson.Length)
  $preview = if ($resultJson.Length -gt 700) { $resultJson.Substring(0, 700) } else { $resultJson }
  Write-Output $preview
} catch {
  Write-Output ("CALL-FAILED: " + $_.Exception.Message)
  exit 3
}
