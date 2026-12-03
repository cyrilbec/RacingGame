# Contrat — météo publiée, ciel et nuages

Lu par les prompts 09, 10 et 11.

## Frontière (prompt 09)

- `WeatherView` (`src/RacingGame.Host/FrameView.Camera.cs`, lignes ~58-68) reçoit `float CloudCover01` (0 à 1) et `float AirTemperatureC` (°C), ajoutés à la fin. Remplis par `WeatherPublisher.Fill` (`src/RacingGame.Host/WeatherPublisher.cs`, ~49-61) à partir du `WeatherSample` courant (`src/RacingGame.Physics/Weather/WeatherTimeline.cs`, ~4-6).
- Sans chronologie météo : 0,2 et 20.
- Mise à jour de `docs/ARCHITECTURE.md` (section « Frontière client ») et de la documentation de `FrameView`.
- Scénario headless `meteo publiee` : chronologie à deux clés (t = 0 : nuages 0,1, 15 °C ; t = 100 s : nuages 0,9, 25 °C). À t = 50 s, on attend nuages 0,5 ± 0,01 et 20 ± 0,05 °C, interpolation de `WeatherTimeline` à vérifier.

## Couverture partagée (client)

- `Gameplay/CloudField.cs` : un `ImageTexture` R8 de 1024² généré une fois au démarrage.
  - `FastNoiseLite` de type Perlin à 5 octaves, fréquence de base 1/130 par pixel (blobs d'environ 700 m, pour que les nuages restent aussi larges que hauts), rendu périodique sur 1024 pixels, puis normalisé ;
  - une texture couvre 12 km, soit environ 11,7 m par pixel ;
  - graine 37.
- Dérive : vent fixe de 6 m/s vers l'azimut 45°, avancé à l'heure de présentation (aucune source de vent n'existe).
- Uniformes globaux :
  - `rg_cloud_coverage` (sampler2D, répétée) ;
  - `rg_cloud_params` (vec4 : décalage x m, décalage z m, couverture 0 à 1, altitude de base m = 1 200) ;
  - `rg_cloud_params_b` (vec4 : épaisseur m = 1 000, densité = 0,04, `sun_dir.y`, réservé).
- Couverture lissée sur 10 s depuis `FrameView.Weather.CloudCover01`.
- Densité en un point `(x, h, z)` : `d = clamp((cov(xz) − (1 − couverture)) / max(couverture, 0,05), 0, 1) × profil(h) × détail`.
  - `cov` lit `rg_cloud_coverage` en `(xz + décalage) / 12 000` ;
  - `profil` = `smoothstep(0, 0,15, u) × smoothstep(1, 0,6, u)`, avec `u = (h − base) / épaisseur` ;
  - `détail` = `0,65 + 0,35 × bruit 3D procédural` (prompt 10) ;
  - `dôme` (ciel seul, prompt 10) : le sommet suit une demi-ellipse de `d`, `u_sommet = 0,08 + 0,5 × √(d·(2 − d)) + (bruit − 0,5) × 0,18`, adouci sur 0,22 ; la densité est multipliée par `1 − smoothstep(u_sommet − 0,22, u_sommet, u)`. Nuage nul sur le bord, plat à la base, aussi haut que large (aucune colonne verticale). Le sommet reste sous `u = 0,7` : la marche du ciel ne parcourt que `[base, base + 0,7 × épaisseur]`.
  - Le prompt 11 utilise `d` sans le détail.

## Ciel (prompt 10)

- `Assembly/SkyShader.gdshader` (`shader_type sky`), appliqué par `WorldEnvironmentBuilder` selon la qualité (HDRI en Bas).
- Atmosphère : diffusion de Rayleigh et de Mie comme le `PhysicalSkyMaterial` de Godot, avec les mêmes paramètres par défaut. Disque solaire suivant `LIGHT0_DIRECTION`.
- Nuages : marche le long de la tranche [base, base + épaisseur].
  - Haut : 24 pas et 4 pas vers le soleil (32 et 6 dépassaient 7 ms en mouillé, prompt 10 ; 24 et 4 donnent 7,05–7,12 ms en mouillé Imola, dérogation acceptée) ; Ultra : 64 et 8 (uniformes `cloud_steps` et `light_steps`) ;
  - Beer-Lambert `T = exp(−σ·d·Δ)` avec `σ = 0,04` ;
  - phase Henyey-Greenstein double (g = 0,6 et −0,3, mélange 0,7) ;
  - poudre `1 − exp(−2·d)`.
- Passage au quart de résolution (`use_quarter_res_pass`) ; `Sky.ProcessMode = Incremental` ; radiance de 256.
- Raccord de lumière : l'énergie du soleil et l'ambiance restent pilotées par `WeatherLook`. Aucune exposition ne change.

## Ombres de nuages (prompt 11)

- Effet de compositeur (contrat de post-traitement). Pour chaque pixel hors ciel :
  - position monde `P` reconstruite depuis la profondeur ;
  - `Q = P + L·((base + 0,5·épaisseur − P.y) / L.y)`, avec `L` la direction vers le soleil (`L.y > 0,05`) ;
  - `ombre = d(Q)` sans le détail ;
  - `couleur ×= 1 − 0,65 × ombre × part_soleil`, avec `part_soleil = 0,6`, ramenée à 0 par pluie (× (1 − Rain01)).
- Les voitures sont concernées aussi (c'est voulu).
