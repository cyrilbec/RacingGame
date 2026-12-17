# Publie la racine de composition RacingGame.Composition.Native (adaptateur RacingGame.Host.Native, 60 exports rg_*, API 25) en NativeAOT
# dans artifacts/native/bin ; la DLL garde le nom RacingGame.Host.Native.dll (chemin attendu par les clients et le banc).
# Lancer depuis la racine du depot. Code 0 seulement si la publication et le controle des exports passent.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Set-Location $root

$expectedExports = @(
    'rg_api_version', 'rg_frame_view_size',
    'rg_host_create', 'rg_host_start', 'rg_host_tick', 'rg_host_notify_key', 'rg_host_set_focused',
    'rg_host_send_action', 'rg_host_next_event', 'rg_host_destroy',
    'rg_last_error', 'rg_host_session_info', 'rg_diag_solver_hash',
    'rg_session_resolve', 'rg_host_notify_pointer', 'rg_host_render_quality', 'rg_host_display_mode', 'rg_host_road_frame',
    'rg_host_road_overlay', 'rg_host_copy_road_texture', 'rg_host_skid_points', 'rg_host_trackside_objects', 'rg_host_trackside_bindings', 'rg_host_vehicle_visual', 'rg_host_set_anchors',
    'rg_host_set_wiper_geometry', 'rg_host_set_windscreen', 'rg_host_windscreen_water', 'rg_host_render_effects', 'rg_host_render_setting', 'rg_host_render_setting_effective', 'rg_host_set_body_bounds',
    'rg_host_copy_ffb_telemetry', 'rg_host_set_keychain_contacts',
    'rg_host_settle_soft_parts', 'rg_host_rehearse_dashboard', 'rg_host_rehearse_wipers', 'rg_host_set_tire_points', 'rg_host_grass_chunk',
    'rg_host_free_camera_dragging', 'rg_host_set_free_camera', 'rg_host_set_viewer', 'rg_host_replay_command',
    'rg_host_set_rain_override', 'rg_host_force_tire_shape', 'rg_host_paint_rubber_fixture', 'rg_host_publish_water_fixture',
    'rg_host_present_free', 'rg_host_ground_height', 'rg_host_adjust_cockpit', 'rg_host_adjust_seat', 'rg_host_duplicate_profile',
    'rg_host_set_simulated_connected', 'rg_host_set_simulated_axis', 'rg_host_set_simulated_button',
    'rg_host_particle_spawns', 'rg_host_particle_looks', 'rg_host_birds',
    'rg_content_describe_stage', 'rg_content_describe_vehicle', 'rg_content_free')

$out = Join-Path $root 'artifacts\native\bin'
$project = 'src\RacingGame.Composition.Native'
$published = Join-Path $out 'RacingGame.Composition.Native.dll'
$dll = Join-Path $out 'RacingGame.Host.Native.dll'

# 1. Outillage MSVC
$vcvars = & (Join-Path $PSScriptRoot 'find-msvc.ps1')
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrEmpty($vcvars)) { exit 1 }
$vcvars = ([string]$vcvars).Trim()
# vswhere.exe doit etre dans le PATH : le linker NativeAOT et vcvars64.bat l'appellent.
$env:PATH = (Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer') + ';' + $env:PATH

# 2. Publication NativeAOT (RuntimeIdentifier en ligne de commande, pas dans le csproj)
New-Item -ItemType Directory -Force $out | Out-Null
$sw = [Diagnostics.Stopwatch]::StartNew()
cmd /c "call `"$vcvars`" && dotnet publish $project -c Release -r win-x64 -o $out"
if ($LASTEXITCODE -ne 0) { [Console]::Error.WriteLine('dotnet publish a echoue.'); exit 1 }
$sw.Stop()
Move-Item -LiteralPath $published -Destination $dll -Force

# 3. Copie des DLL FMOD chargees par FmodCoreAudioBackend (fmod.dll, fmodstudio.dll)
foreach ($name in 'fmod.dll', 'fmodstudio.dll') {
    $src = Join-Path $root "fmod\$name"
    if (-not (Test-Path -LiteralPath $src)) { [Console]::Error.WriteLine("DLL FMOD absente : fmod\$name"); exit 1 }
    Copy-Item -LiteralPath $src -Destination $out -Force
}

# 4. Controle des exports : exactement ceux de $expectedExports
$dump = cmd /c "call `"$vcvars`" && dumpbin /exports `"$dll`""
if ($LASTEXITCODE -ne 0) { [Console]::Error.WriteLine('dumpbin a echoue.'); exit 1 }
$all = @()
foreach ($line in $dump) {
    if ($line -match '^\s+\d+\s+[0-9A-Fa-f]+\s+[0-9A-Fa-f]+\s+(\S+)') { $all += $Matches[1] }
}
# NativeAOT ajoute ses propres exports (Brotli, DotNetRuntimeDebugHeader) : seuls les rg_* forment l'API C.
$actual = @($all | Where-Object { $_ -like 'rg_*' })
$runtime = $all.Count - $actual.Count
$missing = @($expectedExports | Where-Object { $actual -notcontains $_ })
$extra = @($actual | Where-Object { $expectedExports -notcontains $_ })
if ($missing.Count -gt 0 -or $extra.Count -gt 0 -or $actual.Count -ne $expectedExports.Count) {
    [Console]::Error.WriteLine("Exports : manquants [$($missing -join ', ')] ; surplus [$($extra -join ', ')] ; total $($actual.Count) / $($expectedExports.Count).")
    exit 1
}

$size = (Get-Item -LiteralPath $dll).Length
Write-Output ("DLL : {0} ({1} octets)" -f $dll, $size)
Write-Output ("Exports : {0} rg_* (ok) ; {1} exports runtime NativeAOT" -f $actual.Count, $runtime)
Write-Output ("Duree de publication : {0:N1} s" -f $sw.Elapsed.TotalSeconds)
exit 0
