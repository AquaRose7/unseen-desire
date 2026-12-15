# Press pad tokens, then print the mod's [Say] lines (and errors) that appeared meanwhile.
# Usage: drive.ps1 "down wait:600 a wait:1500"
param([string]$keys = "", [int]$settle = 800)
$pd = "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
$log = Get-ChildItem "$env:APPDATA\Reloaded-Mod-Loader-II\Logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$before = @(Get-Content $log.FullName).Count
if ($keys) { & $pd front "wait:300" @($keys -split " ") | Out-Null }
Start-Sleep -Milliseconds $settle
Get-Content $log.FullName | Select-Object -Skip $before | Where-Object { $_ -match "\[Say\+?\]|ERROR|failed|CRASH" } | ForEach-Object { $_ -replace "^\[\d\d:\d\d:\d\d\] \[P5R Access\] ", "" }
