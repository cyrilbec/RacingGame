[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Tag,
    [string]$Compare,
    [string]$Vehicle = '2024_porsche_992_gt3_r',
    [string]$Livery = '',
    [ValidateSet('propre', 'sale', 'pluie', 'degats')][string]$State = 'propre',
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

# Captures de rendu des voitures. Echoue (code 1) sur code de retour non nul ou erreur dans le journal.
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
$views = @('34avant', 'profil', '34arriere', 'roue', 'poursuite', 'capot', 'cockpit')
$root = Join-Path $repository 'captures/rendu-voiture'
$folder = Join-Path $root $Tag

Push-Location $repository
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
try {
    & dotnet build RacingGame.sln -c Debug --nologo -p:UseSharedCompilation=false -v q
    if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation.' }

    $godot = (Resolve-Path -LiteralPath $GodotPath).Path
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    New-Item -ItemType Directory -Path $folder | Out-Null
    $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) "capture-car-$([guid]::NewGuid())")).FullName
    # Reglages isoles : .NET ignore APPDATA, seul RACINGGAME_USERDATA detourne le dossier de reglages.
    $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
    $log = Join-Path $env:APPDATA 'capture.log'
    & $godot --path $client --max-fps 60 --quit-after 3600 --log-file $log --script (Join-Path $PSScriptRoot 'capture_car_render.gd') -- --capture $folder --vehicle $Vehicle --state $State $(if ($Livery) { '--livery'; $Livery })
    $code = $LASTEXITCODE
    $env:APPDATA = $previousAppData
    $env:RACINGGAME_USERDATA = $previousUserData
    # Le journal peut etre rempli apres la sortie du processus : attente bornee (60 s) de la confirmation ou d'une erreur.
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern 'CAPTURE OK', 'SCRIPT ERROR', 'ERROR:' -Quiet))) { Start-Sleep -Milliseconds 200 }
    $errors = if (Test-Path -LiteralPath $log) { @(Select-String -LiteralPath $log -Pattern 'SHADER ERROR', 'ERROR:', 'SCRIPT ERROR') } else { @() }
    if ($errors.Count -gt 0) { $errors | ForEach-Object { Write-Host $_.Line }; throw 'Erreurs dans le journal Godot.' }
    if ($code -ne 0) { throw "Godot a quitte avec le code $code." }
    if (-not (Test-Path -LiteralPath $log) -or -not (Select-String -LiteralPath $log -Pattern 'CAPTURE OK' -Quiet)) { throw 'Aucune confirmation CAPTURE OK.' }

    if ($Compare) {
        Add-Type -AssemblyName System.Drawing
        $width = 800; $height = 450; $gap = 4
        $sheet = [Drawing.Bitmap]::new(2 * $width + 3 * $gap, $views.Count * ($height + $gap) + $gap)
        $g = [Drawing.Graphics]::FromImage($sheet)
        $g.Clear([Drawing.Color]::Black)
        $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $font = [Drawing.Font]::new('Arial', 16, [Drawing.GraphicsUnit]::Pixel)
        for ($row = 0; $row -lt $views.Count; $row++) {
            foreach ($column in 0, 1) {
                $name = if ($column -eq 0) { $Compare } else { $Tag }
                $x = $gap + $column * ($width + $gap); $y = $gap + $row * ($height + $gap)
                $file = Join-Path $root "$name/$($views[$row]).png"
                if (Test-Path -LiteralPath $file) {
                    $image = [Drawing.Image]::FromFile($file)
                    $g.DrawImage($image, $x, $y, $width, $height)
                    $image.Dispose()
                } else {
                    $g.FillRectangle([Drawing.Brushes]::Gray, $x, $y, $width, $height)
                }
                $g.FillRectangle([Drawing.Brushes]::Black, $x, $y, $width, 24)
                $g.DrawString("$($views[$row]) - $name", $font, [Drawing.Brushes]::White, $x + 4, $y + 3)
            }
        }
        $g.Dispose()
        $sheetPath = Join-Path $root "$Tag-comparaison.png"
        $sheet.Save($sheetPath, [Drawing.Imaging.ImageFormat]::Png)
        $sheet.Dispose()
        Write-Host $sheetPath
    }

    foreach ($view in $views) { Write-Host (Join-Path $folder "$view.png") }
    Get-Content -LiteralPath (Join-Path $folder 'gpu.txt')
}
catch {
    Write-Host $_.Exception.Message
    exit 1
}
finally {
    $env:APPDATA = $previousAppData
    $env:RACINGGAME_USERDATA = $previousUserData
    Pop-Location
}
