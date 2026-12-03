# Contrat — film d'eau sur carrosserie

Lu par les prompts 01, 02, 03. Un prompt peut ajouter, pas renommer.

## Classe `WaterFilm` (client, `src/RacingGame.Client/Vehicle/WaterFilm.cs`)

- `WaterFilm.Create(Node parent, int size = 256)` : crée deux `SubViewport` (`size` × `size`, `render_target_update_mode = UPDATE_ALWAYS`, fond transparent) en ping-pong ; retourne l'instance.
- `float Step(double dtSeconds, Vector2 accelMps2, float wet)` : un pas par image. Lit la texture de l'image précédente, écrit dans l'autre viewport, puis inverse le rôle. `accelMps2` : x = latéral (positif = vers la droite du véhicule), y = longitudinal (positif = accélération vers l'avant). `wet` ∈ [0, 1] : débit de pluie qui alimente le film.
- `ViewportTexture Texture` : texture de sortie (film courant).
- `void Reset()` : vide les deux viewports (changement de tentative).

## Shader de pas `WaterFilmStep.gdshader` (`src/RacingGame.Client/Vehicle/WaterFilmStep.gdshader`)

Uniforms : `sampler2D prev_film` (canal R = épaisseur normalisée 0-1, G = non utilisé), `vec2 accel_mps2`, `float dt`, `float wet`, `float rain_gain`, `float flow_gain`, `float merge_gain`.

Règles (en coordonnées UV de la carrosserie, v = 0 à l'avant, v = 1 à l'arrière ; u = 0 à gauche) :
- Gravité : la goutte descend le long de la surface, donc le film se déplace vers `v` décroissant, puis vers le bas de la carrosserie. Advection par décalage `d = flow_gain * dt * (-accel_mps2 * vec2(1.0, -1.0))`, appliqué au point d'échantillonnage (`UV - d`).
- Ruissellement : `epsilon = 0.0008`, un film inférieur à `epsilon` s'évapore (×0.97 par seconde).
- Pluie : `film += wet * rain_gain * dt`, borné à 1.
- Fusion : diffusion légère (moyenne des 4 voisins pondérée par `merge_gain`), qui fait grossir les zones voisines et les rejoindre.
- Sortie : épaisseur clampée [0, 1].

Valeurs initiales : `rain_gain = 0.25`, `flow_gain = 0.6`, `merge_gain = 0.15`, `dt` = `delta` de la `SceneTree` borné à 1/30 s.

## Uniforms côté carrosserie (`CarSurfaceCommon.gdshaderinc`)

- `uniform sampler2D water_film : filter_linear, repeat_disable;` (texture de la classe `WaterFilm`).
- `uniform bool water_film_active = false;` : vrai uniquement pour la voiture du joueur.
- Dans `drop_offset` : si `water_film_active`, la normale d'une goutte vient de `water_film` (gradient par différences finies sur 3×3 texels), et la présence vient de l'épaisseur lue. Sans `water_film_active`, comportement actuel inchangé (adversaires).

## Accélération (client, `VehicleSurfaceState.cs`)

- `Vector2 AccelFromSpeed(float speedMps, float prevSpeedMps, double dt)` : longitudinal = `(speed - prevSpeed) / dt`, lissé `a += (raw - a) * (1 - exp(-dt / 0.08))`. Latéral : estimé à 0 tant qu'aucun signal de lacet n'est disponible dans le cadre client (décision documentée dans `contexte.md`). Ne pas lire `Physics`, `Session`, `Frontend` ni `Controls`.
