<#
.SYNOPSIS
    Vypíše z Player.log jen to, co se týká modů z tohoto repa, a chyby.
.DESCRIPTION
    Názvy modů bere ze složek v mods\ (s mod\mod.yaml). Sekce výstupu:
    stav načtení modů, problémy našich modů (varování, chyby a výjimky, které je zmiňují),
    ostatní chyby a výjimky (jen začátek, mohou být následkem našeho patche) a vlastní řádky [<Mod>].
    Opakované stejné záznamy sloučí s počtem. Funguje i za běhu hry.
.PARAMETER Mod
    Názvy modů, které mě zajímají. Bez parametru všechny.
.PARAMETER Prev
    Čte Player-prev.log (předchozí spuštění hry).
.PARAMETER ProblemsOnly
    Vynechá běžné informační řádky modů.
.PARAMETER Path
    Jiný soubor logu (např. od hráče).
.EXAMPLE
    pwsh tools\player-log.ps1
    pwsh tools\player-log.ps1 -Mod PyCPU -Prev -ProblemsOnly
#>
[CmdletBinding()]
param(
    [string[]]$Mod,
    [switch]$Prev,
    [switch]$ProblemsOnly,
    [string]$Path
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Kolik řádků výjimky (zásobníku volání) vypsat u našich a u ostatních záznamů.
$OwnLines = 20
$OtherLines = 3

function Read-LogEntry {
    <#
    .SYNOPSIS
        Rozdělí log na záznamy: řádek s časem (nebo výjimka bez času) a jeho pokračování.
    .OUTPUTS
        Objekty Time, Level, Lines, IsException.
    #>
    param([string]$LogPath)

    $entry = $null
    foreach ($line in Get-Content -LiteralPath $LogPath -Encoding UTF8) {
        if ($line -match '^\[(?<time>\d+:\d+:\d+\.\d+)\] (?:\[\d+\] \[(?<level>\w+)\] ?)?(?<text>.*)$') {
            $time = $Matches.time
            $level = $Matches.ContainsKey('level') ? $Matches.level : 'INFO'
            $text = $Matches.text
        }
        elseif ($line -match '^[\w.+`]*Exception\b') {
            # Neodchycenou výjimku píše Unity samo, bez času a úrovně.
            $time = '--:--:--.---'; $level = 'ERROR'; $text = $line
        }
        else {
            if ($entry -and $line.Trim()) { $entry.Lines.Add($line) }
            continue
        }
        if ($entry) { $entry }
        $entry = [pscustomobject]@{
            Time        = $time
            Level       = $level
            Lines       = [System.Collections.Generic.List[string]]@($text)
            IsException = $text -match '\w*Exception\b'
        }
    }
    if ($entry) { $entry }
}

function Write-LogSection {
    <#
    .SYNOPSIS
        Vypíše nadpis a záznamy, stejné sloučí do jednoho s počtem opakování.
    #>
    param([string]$Title, [object[]]$Entries, [int]$MaxLines)

    "`n== $Title ($($Entries.Count))"
    foreach ($group in $Entries | Group-Object { $_.Level + ($_.Lines -join "`n") } | Sort-Object { $order[$_.Group[0]] }) {
        $first = $group.Group[0]
        $count = $group.Count -gt 1 ? " (×$($group.Count))" : ''
        "[$($first.Time)] $($first.Level)$count $($first.Lines[0])"
        $first.Lines | Select-Object -Skip 1 -First ($MaxLines - 1) | ForEach-Object { "    $_" }
        if ($first.Lines.Count -gt $MaxLines) { "    … a dalších $($first.Lines.Count - $MaxLines) řádků" }
    }
}

$root = Split-Path $PSScriptRoot -Parent
$allMods = @(Get-ChildItem (Join-Path $root 'mods') -Directory |
    Where-Object { Test-Path (Join-Path $_.FullName 'mod\mod.yaml') } | ForEach-Object Name)
$unknown = @($Mod | Where-Object { $_ -and $_ -notin $allMods })
if ($unknown) { throw "Neznámý mod: $($unknown -join ', '). Na výběr: $($allMods -join ', ')." }
$mods = $Mod ? $Mod : $allMods

if (-not $Path) {
    $Path = Join-Path $env:USERPROFILE 'AppData\LocalLow\Klei\Oxygen Not Included' ($Prev ? 'Player-prev.log' : 'Player.log')
}
$entries = @(Read-LogEntry $Path)
$order = @{}
for ($i = 0; $i -lt $entries.Count; $i++) { $order[$entries[$i]] = $i }

$names = ($mods | ForEach-Object { [regex]::Escape($_) }) -join '|'
$own = [System.Collections.Generic.List[object]]::new()
$problems = [System.Collections.Generic.List[object]]::new()
$others = [System.Collections.Generic.List[object]]::new()
foreach ($e in $entries) {
    $isProblem = $e.Level -ne 'INFO' -or $e.IsException
    # Bez koncové hranice slova, ať se chytí i typy jako InfiniteGeneratorController.
    if ($isProblem -and ($e.Lines -join "`n") -match "\b(?:$names)") { $problems.Add($e) }
    elseif ($e.Lines[0] -match "^\[(?:$names)\]") { $own.Add($e) }
    elseif ($e.Level -notin 'INFO', 'WARNING' -or $e.IsException) { $others.Add($e) }
}

$build = $entries | ForEach-Object { $_.Lines[0] } | Where-Object { $_ -match '^Build: \w+-\d+' } | Select-Object -First 1
"$Path ($((Get-Item -LiteralPath $Path).LastWriteTime.ToString('yyyy-MM-dd HH:mm')))"
$build ? $build : 'Build: v logu není'

"`n== Načtení modů"
$heads = @($entries | ForEach-Object { $_.Lines[0] })
foreach ($name in $mods) {
    $state = if ($heads -contains "[$name] Mod loaded!") { 'načten' }
    elseif ($heads -contains "Loading MOD dll: $name.dll") { 'CHYBA: DLL načtena, ale OnLoad nedoběhl' }
    else { 'nenačten (vypnutý, chybí, nebo hra skončila dřív)' }
    "$($name): $state"
}

Write-LogSection 'Problémy našich modů' $problems.ToArray() $OwnLines
Write-LogSection 'Ostatní chyby a výjimky' $others.ToArray() $OtherLines
if (-not $ProblemsOnly) { Write-LogSection 'Řádky našich modů' $own.ToArray() $OwnLines }
