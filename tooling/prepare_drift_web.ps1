$ErrorActionPreference = "Stop"

$release = "drift-2.35.4"
$baseUrl = "https://github.com/simolus3/drift/releases/download/$release"

Invoke-WebRequest "$baseUrl/sqlite3.wasm" -OutFile "web/sqlite3.wasm"
Invoke-WebRequest "$baseUrl/drift_worker.js" -OutFile "web/drift_worker.js"

Write-Host "Drift Web assets preparados em web/."
