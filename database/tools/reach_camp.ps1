# Deploy the mod and drive the game from launch to a test save (slot 6, Kamoshida's Palace, by default) with the camp menu
# open. Every step waits for the mod's own [Say] line, so a wrong screen stops the run instead of
# pressing blindly. Usage: powershell -File reach_camp.ps1 [-NoDeploy] [-NoCamp] [-Slot N]
param([switch]$NoDeploy, [switch]$NoCamp, [int]$Slot = 6)
$ErrorActionPreference = "Stop"
# Haru's own games are never loaded: 3 = the new game (since 2026-10-26; slot 1 is Claude's work slot), 2 = May 4, 9 = May 9
if ($Slot -in 2, 3, 9) { throw "slot $Slot is Haru's game: never loaded (CLAUDE.md, the saves)" }
$repo = "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access"
$pd = "$repo\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"

function Log($m) { Write-Output ("{0:HH:mm:ss}  {1}" -f (Get-Date), $m) }
function Pad([string[]]$t) { & $pd @t | Out-Null }
function NewestLog { Get-ChildItem "$env:APPDATA\Reloaded-Mod-Loader-II\Logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1 }
function Says { Get-Content $script:logFile.FullName | Select-String "\[Say\+?\]" | ForEach-Object { $_.Line } }   # spoken lines only, not probes like [SayT]
function LastSay { (Says | Select-Object -Last 1) }
function Mark { $script:mark = @(Says).Count }          # WaitSay only looks at lines after the mark
function WaitSay($pattern, $seconds, [scriptblock]$nudge = $null) {
    $t = 0
    while ($t -lt $seconds) {
        $hit = @(Says) | Select-Object -Skip $script:mark | Where-Object { $_ -match $pattern } | Select-Object -Last 1
        if ($hit) { return $hit }
        if ($nudge -and $t -gt 0 -and $t % 4 -eq 0) { & $nudge }
        Start-Sleep 1; $t++
    }
    throw "timed out waiting for /$pattern/ ; last said: $(LastSay)"
}

# 1. close + deploy
if (Get-Process P5R -ErrorAction SilentlyContinue) { Stop-Process -Name P5R -Force; Start-Sleep 3; Log "game closed" }
if (-not $NoDeploy) {
    $b = & "C:\Program Files\dotnet\dotnet.exe" build "$repo\p5r.accessibility\p5r.accessibility.csproj" -c Debug --nologo -v minimal 2>&1
    if (-not ($b -match "Build succeeded")) { $b | Select-String "error" | Select-Object -First 10; throw "build failed" }
    $a = (Get-FileHash "$env:RELOADEDIIMODS\p5r.accessibility\p5r.accessibility.dll").Hash
    $o = (Get-FileHash "$repo\p5r.accessibility\obj\Debug\p5r.accessibility.dll").Hash
    if ($a -ne $o) { throw "DEPLOY MISMATCH" }
    Log "DEPLOY MATCH $a"
}
if (-not (Get-Process PadDriver -ErrorAction SilentlyContinue)) { Start-Process -FilePath $pd -ArgumentList "serve" -WindowStyle Hidden; Start-Sleep 3; Log "pad server started" }

# 2. launch
$before = (NewestLog).LastWriteTime
Start-Process -FilePath "D:\H I O\persona 5 royal mods\Reloaded-II.exe" -ArgumentList "--launch `"C:\Program Files (x86)\Steam\steamapps\common\P5R\P5R.exe`""
$t = 0; while (-not (Get-Process P5R -ErrorAction SilentlyContinue) -and $t -lt 60) { Start-Sleep 1; $t++ }
Start-Sleep 3; Pad front
$t = 0; while ($t -lt 30) { $script:logFile = NewestLog; $script:mark = 0; if ($script:logFile.LastWriteTime -gt $before -and (Get-Content $script:logFile.FullName | Select-String "P 5 R Access loaded")) { break }; Start-Sleep 1; $t++ }
Log "log: $($script:logFile.Name)"

# 3. Thieves Guild: No, then Next (mark is 0: the question may already have been spoken)
WaitSay "Thieves Guild" 60 | Out-Null
# The question opens on Yes or on No (it remembers the last answer): step until No, at most twice.
Pad front,down,"wait:800"
for ($i = 0; $i -lt 2 -and (LastSay) -notmatch "No$"; $i++) { Pad down,"wait:800" }
if ((LastSay) -notmatch "No$") { throw "network cursor not on No: $(LastSay)" }
Mark
# a press right after the cursor move is sometimes ignored (2026-09-27, twice): wait, and press again while nothing came
Pad front,"wait:700",a
WaitSay "not to connect" 20 { Pad front,a } | Out-Null
Pad a
Log "network answered No"

# 4. skip the movie to the title (A skips the opening movie)
Mark
WaitSay "Press any button" 90 { Pad front,a } | Out-Null
Pad front,a,"wait:2500"
# 5. Load Game on the option row
# the option's name starts the line ("Load Game. A red cat-shaped figure ...": the title's own picture is described after it since 2026-11-05)
for ($i = 0; $i -lt 4 -and (LastSay) -notmatch "\] Load Game(\.|$)"; $i++) { Pad right,"wait:700" }
if ((LastSay) -notmatch "\] Load Game(\.|$)") { throw "title cursor not on Load Game: $(LastSay)" }
Mark
Pad a
# 6. the slot (6 by default)
$s = WaitSay "\[Say\].*Slot \d" 30
for ($i = 0; $i -lt 16 -and (LastSay) -notmatch "Slot $Slot,"; $i++) { Pad down,"wait:600" }
if ((LastSay) -notmatch "Slot $Slot,") { throw "load cursor not on slot $($Slot): $(LastSay)" }
Log "on $(LastSay)"
# the list takes input a moment after it becomes readable â€” an immediate A is ignored
Start-Sleep 1.5
Mark
Pad a
# "Loading this file. Is this okay?" (dialogue path) then "Yes" / "No" (choice cursor)
$ans = WaitSay "\[Say\+?\] (Yes|No)$" 10
if ($ans -notmatch "Yes$") { Pad up,"wait:700" }
if ((LastSay) -notmatch "Yes$") { throw "load confirm not on Yes: $(LastSay)" }
Pad a
Log "loading slot $Slot"
# 7. field, then the camp menu
$t = 0; while ($t -lt 60) { if (Get-Content $script:logFile.FullName | Select-String "\[Nav\] field" | Select-Object -Last 1) { break }; Start-Sleep 1; $t++ }
Start-Sleep 4
if (-not $NoCamp) {
    Mark
    Pad front,y
    WaitSay "Camp menu" 15 | Out-Null
    Log "camp open: $(LastSay)"
}

