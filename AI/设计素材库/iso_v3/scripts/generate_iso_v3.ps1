$ErrorActionPreference = 'Stop'

$scriptDir = $PSScriptRoot
$isoRoot   = Split-Path -Parent $scriptDir
$libRoot   = Split-Path -Parent $isoRoot
$projRoot  = Split-Path -Parent (Split-Path -Parent $libRoot)

$texDir    = Join-Path $isoRoot 'textures'
$indivDir  = Join-Path $isoRoot 'tiles_individual'
$prevDir   = Join-Path $isoRoot 'previews'

$uiV2TexDir      = Join-Path $libRoot 'ui_v2\textures'
$fontPath        = Join-Path $projRoot 'Assets\AccessMaze\Resources\Fonts\AaYuanWeiTuSi.ttf'
$playerSheetPath = Join-Path $projRoot 'Assets\AccessMaze\Art\Characters\Player\player_walk_diagonal.png'

foreach ($d in @($texDir, $indivDir, $prevDir)) {
    if (-not (Test-Path $d)) {
        New-Item -ItemType Directory -Path $d -Force | Out-Null
    }
}

$sourceFiles = @(
    (Join-Path $scriptDir 'IsoMath.cs'),
    (Join-Path $scriptDir 'IsoEnvGenerator.cs'),
    (Join-Path $scriptDir 'IsoDeviceGenerator.cs'),
    (Join-Path $scriptDir 'IsoPreviewGenerator.cs')
)

Write-Host "[iso_v3] Compiling procedural 2:1 isometric art generator..."
Add-Type -Path $sourceFiles -ReferencedAssemblies @('System.Drawing', 'System.Core') -ErrorAction Stop

Write-Host "[iso_v3] Generating textures, individual tiles, and previews..."
[IsoArtV3.IsoV3EntryPoint]::RunAll($texDir, $indivDir, $prevDir, $uiV2TexDir, $fontPath, $playerSheetPath)

$sheets = Get-ChildItem -Path $texDir -Filter '*.png' | Sort-Object Name
$indivs = Get-ChildItem -Path $indivDir -Recurse -Filter '*.png'
$prevs  = Get-ChildItem -Path $prevDir -Filter '*.png' | Sort-Object Name

Write-Host ""
Write-Host "[iso_v3] Generation Complete!"
Write-Host ("  Sprite Sheets    : {0} files -> {1}" -f $sheets.Count, $texDir)
Write-Host ("  Individual Tiles : {0} files -> {1}" -f $indivs.Count, $indivDir)
Write-Host ("  Preview Boards   : {0} files -> {1}" -f $prevs.Count, $prevDir)
Write-Host ""
foreach ($s in $sheets) {
    $img = [System.Drawing.Image]::FromFile($s.FullName)
    try {
        Write-Host ("  [SHEET] {0,-32} {1,4} x {2,-4} ({3:N1} KB)" -f $s.Name, $img.Width, $img.Height, ($s.Length / 1KB))
    } finally {
        $img.Dispose()
    }
}
foreach ($p in $prevs) {
    $img = [System.Drawing.Image]::FromFile($p.FullName)
    try {
        Write-Host ("  [PREV ] {0,-38} {1,4} x {2,-4} ({3:N1} KB)" -f $p.Name, $img.Width, $img.Height, ($p.Length / 1KB))
    } finally {
        $img.Dispose()
    }
}
