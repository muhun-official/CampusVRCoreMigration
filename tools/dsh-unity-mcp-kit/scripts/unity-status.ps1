# unity-status.ps1 — thin Windows wrapper around unity-status.mjs.
# Prefer `node unity-status.mjs` when node is on PATH; this file exists for
# terminals where invoking Node directly is awkward.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$node = (Get-Command node -ErrorAction SilentlyContinue).Source
if (-not $node) { $node = 'node' }
& $node (Join-Path $here 'unity-status.mjs') @args
exit $LASTEXITCODE
