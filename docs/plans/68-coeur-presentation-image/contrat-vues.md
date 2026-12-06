# Contrat — nouvelles sous-vues de FrameView (version 11)

Lu par les prompts 01 à 08. Ordre d'ajout en fin de `FrameView` = ordre de ce fichier. Toutes en `[StructLayout(LayoutKind.Sequential, Pack = 4)]`, tableaux en `[InlineArray]`. Un prompt peut ajouter un champ en fin de sa vue (avant le prompt 09), pas en renommer.

| Champ de `FrameView` | Type | Contenu |
|---|---|---|
| `Surface` | `VehicleSurfaceView` | `float Spray, Front, Top, Wet, Dust, Scratch, Bugs, Rubber` (0 à 1, entrées de `ApplySurfaceState`) ; `DiscGlow4 DiscGlow` (4 × `HudColorF { float R, G, B, Energy }`, linéaire) ; `WaterFilmView WaterFilm` (une valeur `float` par paramètre de shader écrit par `WaterFilm.Step`, mêmes noms en PascalCase) |
| `Hud` | `HudView` | `Utf8Text32 Speed, Rpm, Gear, Stage, Steering, RoadWheels, Fuel, Weather` ; `HudColor FuelColor` ; `float SteeringFraction` (−1 à 1) ; `byte WeatherVisible` ; `HudColor4 TireTiles` ; `HudTireBands TireBands` (4 roues × nombre de bandes de `MinimalHud.SetTireData`, constante `HudView.BandsPerTire`) ; `Utf8Text64 ReplayStatus, ReplayWarning, ReplayHelp` ; `byte ReplayEnded` |
| `DashScreen` | `DashboardScreenView` | `byte Page, PageCount` ; `DashSlots Slots` (32 × `DashSlotView { Utf8Text16 Text; HudColor Color; float Value; byte Present }`, indexés par `DashSlot`) ; `float DeltaSeconds` ; `byte DeltaPresent` |
| `WeatherFx` | `WeatherFxView` | `Vector2 CloudOffsetMeters` ; `float CloudCover01` (lissée) ; `float HeatHaze01` ; `float RainAmount01` ; `float RainLifetimeSeconds` ; `float RainStreakMeters` ; `Vector3 CameraAirVelocity` (repère moteur, m/s) |
| `Effects` | `EffectsView` | `EmissionSpawns4 Spawns` (par roue : `ushort Smoke, Steam, Dust, Debris, Grass`) ; `SoilStyle4 Styles` (par roue : `float GrainKg, SizeMeters, Drag, Speed, Spread, GrassGrainKg`) ; `ushort SprayPuffSpawn` ; `uint GrassDamageRevision, SoilRutRevision` ; `Vector2 GroundFieldOriginMeters` |
| `Camera` (existante) | `CameraView` | ajout en fin : `byte ReplayShot` (0 aucun, 1 TV, 2 poursuite, 3 embarquée) |

- `HudColor` : `byte R, G, B, A` (sRGB). `Utf8Text16` : nouveau, 16 octets, même forme que `Utf8Text32` (FrameView.Camera.cs ~22).
- `enum DashSlot : byte` : une valeur par donnée affichée par au moins un écran (gt3, lapTimer, amg, generic) : vitesse, rapport, régime, carburant en litres, carburant consommé, litres par minute, température d'eau, d'huile, répartition de freinage, ABS, TC, carte moteur, limiteur, temps du tour, meilleur, écart, prédit, pit. Liste exacte fixée au prompt 05, au plus 32.
- `HostBuffers` : `GrassDamage` et `SoilRuts`, textures R8 carrées (taille de `GrassDamageField` : 512 texels de 0,08 m) ; réécrites quand la révision change, au plus une fois par image.
- `HostCommands.SetBodyBounds(Vector3 minMeters, Vector3 maxMeters)` (repère moteur, comme `SetAnchors`) et `HostOptions.ReplayCameras` (`bool`, défaut faux).
- API C v14, même version que les vues : export `int rg_host_set_body_bounds(rg_host* host, const float min_meters[3], const float max_meters[3])` (motif de `rg_host_set_anchors`, `src/RacingGame.Host.Native/RgCameraAnchors.cs`) et champ `uint8_t replay_cameras` en fin de `rg_host_options` (`RgHostOptions.cs`, traduit par `NativeHostOptions.cs`). Le plan 70 les utilise sans changer de version.
