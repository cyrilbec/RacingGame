param(
    [string]$Tag,
    [string]$Compare,
    [string]$Stage = 'tous',
    [ValidateSet('sec', 'mouille', 'tous')][string]$State = 'tous',
    [ValidateSet('Bas', 'Moyen', 'Haut', 'Ultra')][string]$Quality = 'Haut',
    [string]$Debug,
    [int]$Tour = 0,
    [string]$Views,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

# Captures de rendu de la piste. Echoue (code 1) sur code de retour non nul ou erreur dans le journal.
$ErrorActionPreference = 'Stop'
if (-not $Tag) { Write-Host 'Attendu : -Tag <tag>'; exit 1 }
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
$root = Join-Path $repository 'captures/rendu-piste'
$folder = Join-Path $root $Tag

$stagesRoot = Join-Path $repository 'content/stages'
$stages = if ($Stage -eq 'tous') { @(Get-ChildItem -LiteralPath $stagesRoot -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'stage.json') } | ForEach-Object { $_.Name }) } else { @($Stage) }
if ($Stage -ne 'tous' -and -not (Test-Path -LiteralPath (Join-Path $stagesRoot "$Stage/stage.json"))) { Write-Host "Circuit absent : $Stage"; exit 1 }
$states = if ($State -eq 'tous') { @('sec', 'mouille') } else { @($State) }
$stages = @($stages | Where-Object {
    $present = $_ -ne 'sebring' -or (Test-Path -LiteralPath (Join-Path $client 'stages/sebring/stage.json'))
    if (-not $present) { Write-Warning "Circuit $_ absent : ignore." }
    $present
})

Push-Location $repository
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
try {
    & dotnet build RacingGame.sln -c Debug --nologo -p:UseSharedCompilation=false -v q
    if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation.' }

    $godot = (Resolve-Path -LiteralPath $GodotPath).Path
    # L'executable graphique ne rend ni sortie ni code de retour fiable : la console voisine est prise.
    $console = $godot -replace '(?<!_console)\.exe$', '_console.exe'
    if (Test-Path -LiteralPath $console -PathType Leaf) { $godot = $console }
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    New-Item -ItemType Directory -Path $folder | Out-Null
    foreach ($stageId in $stages) {
        foreach ($stateId in $states) {
            $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) "capture-track-$([guid]::NewGuid())")).FullName
            # Reglages isoles : .NET ignore APPDATA, seul RACINGGAME_USERDATA detourne le dossier de reglages.
            $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
            $log = Join-Path $env:APPDATA 'capture.log'
            $extra = @()
            if ($Debug) { $extra += @('--debug', $Debug) }
            if ($Tour -gt 0) { $extra += @('--tour', [string]$Tour) }
            if ($Views) { $extra += @('--views', $Views) }
            # Godot ecrit ses avertissements (ex. FMOD) sur stderr : sous 'Stop', Windows PowerShell 5.1 en fait une erreur fatale
            # qui tue le script au premier avertissement (code 1, message = la ligne d'avertissement). Les vraies erreurs passent par le journal et le code de retour.
            $ErrorActionPreference = 'Continue'
            & $godot --path $client --max-fps 60 --quit-after 7200 --log-file $log --script (Join-Path $PSScriptRoot 'capture_track_render.gd') -- --capture $folder --stage $stageId --state $stateId --quality $Quality @extra
            $code = $LASTEXITCODE
            $ErrorActionPreference = 'Stop'
            $env:APPDATA = $previousAppData
            $env:RACINGGAME_USERDATA = $previousUserData
            # Le journal peut etre rempli apres la sortie du processus : attente bornee (60 s) de la confirmation ou d'une erreur.
            $deadline = [DateTime]::UtcNow.AddSeconds(60)
            while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern 'CAPTURE OK', 'SCRIPT ERROR', 'ERROR:' -Quiet))) { Start-Sleep -Milliseconds 200 }
            $errors = if (Test-Path -LiteralPath $log) { @(Select-String -LiteralPath $log -Pattern 'SHADER ERROR', 'ERROR:', 'SCRIPT ERROR') } else { @() }
            if ($errors.Count -gt 0) { $errors | ForEach-Object { Write-Host $_.Line }; throw "Erreurs dans le journal Godot ($stageId $stateId)." }
            if ($code -ne 0) { throw "Godot a quitte avec le code $code ($stageId $stateId)." }
            if (-not (Test-Path -LiteralPath $log) -or -not (Select-String -LiteralPath $log -Pattern 'CAPTURE OK' -Quiet)) { throw "Aucune confirmation CAPTURE OK ($stageId $stateId)." }
            Select-String -LiteralPath $log -Pattern 'WARNING', 'SCATTER' | ForEach-Object { Write-Host $_.Line }
        }
    }

    if ($Compare) {
        # Une ligne par <stage>-<etat>-<vue> ; les noms viennent du fichier de vues (circuits et etats du tag).
        $rows = @(Get-ChildItem -LiteralPath $folder -Filter '*.png' | ForEach-Object { $_.BaseName } | Sort-Object)
        Add-Type -AssemblyName System.Drawing
        $width = 800; $height = 450; $gap = 4; $header = 44
        $sheet = [Drawing.Bitmap]::new(2 * $width + 3 * $gap, $header + $rows.Count * ($height + $gap) + $gap)
        $g = [Drawing.Graphics]::FromImage($sheet)
        $g.Clear([Drawing.Color]::Black)
        $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $font = [Drawing.Font]::new('Arial', 16, [Drawing.GraphicsUnit]::Pixel)
        $small = [Drawing.Font]::new('Arial', 14, [Drawing.GraphicsUnit]::Pixel)
        $gpuLine = ($Compare, $Tag | ForEach-Object {
            $gpuFile = Join-Path $root "$_/gpu.txt"
            $text = if (Test-Path -LiteralPath $gpuFile) { (Get-Content -LiteralPath $gpuFile | ForEach-Object { ($_ -replace ' gpu_ms=', ' ') }) -join ' | ' } else { 'absent' }
            "${_} : $text"
        }) -join '   ||   '
        $g.DrawString("gpu_ms  $gpuLine", $small, [Drawing.Brushes]::White, 4, 4)
        for ($row = 0; $row -lt $rows.Count; $row++) {
            foreach ($column in 0, 1) {
                $name = if ($column -eq 0) { $Compare } else { $Tag }
                $x = $gap + $column * ($width + $gap); $y = $header + $gap + $row * ($height + $gap)
                $file = Join-Path $root "$name/$($rows[$row]).png"
                if (Test-Path -LiteralPath $file) {
                    $image = [Drawing.Image]::FromFile($file)
                    $g.DrawImage($image, $x, $y, $width, $height)
                    $image.Dispose()
                } else {
                    $g.FillRectangle([Drawing.Brushes]::Gray, $x, $y, $width, $height)
                }
                $g.FillRectangle([Drawing.Brushes]::Black, $x, $y, $width, 24)
                $g.DrawString("$($rows[$row]) - $name", $font, [Drawing.Brushes]::White, $x + 4, $y + 3)
            }
        }
        $g.Dispose()
        $sheetPath = Join-Path $root "$Tag-comparaison.png"
        $sheet.Save($sheetPath, [Drawing.Imaging.ImageFormat]::Png)
        $sheet.Dispose()
        Write-Host $sheetPath
    }

    Get-ChildItem -LiteralPath $folder -Filter '*.png' | ForEach-Object { Write-Host $_.FullName }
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
