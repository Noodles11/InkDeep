# Makes the pictures the funnels show (assets/funnel, FunnelWindowView) out of the game itself: build InkDeep.csproj,
# then run this. Three of each biome, one of each landmark, a crab's deal, a nest, a Murkling and a cuttlefish.
# (TopDownMain.Pictures.cs takes them; --picture=list says which depth of a seed holds what.)
param([string]$Godot = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
    [string]$Out = "", [string]$Only = "*")
$root = Split-Path $PSScriptRoot
if (-not $Out) { $Out = Join-Path $root 'assets\funnel' }
New-Item -ItemType Directory -Force $Out | Out-Null
$shots = @()
foreach ($b in @(@('sunlit-reef', 'AAAA2222', 2), @('shipwreck-graveyard', 'AAAA2222', 3), @('kelp-forest', 'AAAA2222', 5), @('spore-grottos', 'AAAA2222', 7),
        @('abyss', 'BBBB3333', 7), @('lost-atlantis', 'BBBB3333', 9), @('treasure-shoals', 'BBBB3333', 3))) {
    foreach ($k in 0..2) { $shots += , @("$($b[0])-$k,20", "--seed=$($b[1])", "--run-depth=$($b[2])", "--at=spot$k", '--calm', '--dark') }
}
foreach ($l in @(@('SalvageHold', 'AAAA2222', 3), @('CanopyNursery', 'AAAA2222', 6), @('SporeNursery', 'AAAA2222', 7), @('BeaconWell', 'AAAA2222', 9),
        @('SunkenTreasury', 'BBBB3333', 3), @('DrownedOrrery', 'BBBB3333', 9))) {
    $shots += , @("$($l[0]),6", "--seed=$($l[1])", "--run-depth=$($l[2])", "--at=biome-site=$($l[0])", '--calm', '--dbg-zoom=10')
}
$shots += , @('CrabDeal,6', '--seed=AB3CD4EF', '--run-depth=4', '--at=reef-crab', '--dbg-zoom=22')
$shots += , @('Nest,9', '--seed=AAAA2222', '--run-depth=4', '--at=reef-nest', '--dbg-zoom=22', '--hp=300')
$shots += , @('Murkling,3', '--seed=AAAA2222', '--run-depth=3', '--dbg-murks', '--dbg-tough', '--dbg-zoom=9')
$shots += , @('Cuttlefish,1.6', '--seed=AAAA2222', '--run-depth=5', '--at=fauna=Cuttlefish', '--calm', '--dark', '--dbg-zoom=9')

# Four at a time.
$running = @()
foreach ($shot in $shots | Where-Object { $_[0] -like $Only }) {
    while (@($running | Where-Object { -not $_.HasExited }).Count -ge 4) { Start-Sleep -Milliseconds 200 }
    $arguments = @('--path', "`"$root`"", '--resolution', '1200x1200', '--fixed-fps', '60', 'res://src/Game/TopDown/TopDownMain.tscn', '--') `
        + $shot[1..($shot.Count - 1)] + @("--picture=$($shot[0])", '--frames=120', "--capture=`"$Out`"")
    $running += Start-Process $Godot $arguments -PassThru -WindowStyle Hidden
}
$running | ForEach-Object { $_.WaitForExit() }
"$((Get-ChildItem $Out -Filter *.png).Count) pictures in $Out"
