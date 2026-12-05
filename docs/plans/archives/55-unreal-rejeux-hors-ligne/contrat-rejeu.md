# Contrat — rendu de rejeu hors ligne

## Mesure (prompt 01)

Scénario headless « natif : rejeu à pas fixe » : enregistrer un rejeu de 20 s (Porsche 992 Cup, Imola, commandes scriptées existantes des scénarios de rejeu), puis le rejouer deux fois par l'API C avec `rg_host_tick(1/60)`, en dormant 0 ms à chaque image la première fois et 50 ms la seconde. Relever `body.position` et `replay.latest_tick` à chaque image. Résultat attendu pour conclure « déterministe » : mêmes positions au bit près, image par image. Sinon le prompt écrit l'écart mesuré dans les Acquis et le prompt 02 s'applique.

## Mode hors ligne (prompt 02, seulement si la mesure échoue)

- API version 5 : champ ajouté en fin de `rg_host_options` : `uint8_t offline_step;` (1 = la simulation avance exactement de `real_dt` à chaque `rg_host_tick`, dans le thread appelant, sans boucle temps réel ; seulement avec un rejeu, sinon `RG_E_ARGUMENT`). `struct_size` = 112. Côté hôte : chemin dans `RealtimePhysicsLoop` ou `GameHost` qui avance le nombre de pas physiques de `real_dt` (1 000 Hz : 16 ou 17 pas pour 1/60 s, reste reporté) de façon synchrone.
- Le scénario du prompt 01 doit alors passer avec `offline_step` = 1. Ne pas modifier ce scénario ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.

## Caméras de rejeu (`URacingReplayCameras`)

- Poursuite : 6 m derrière, 1,8 m au-dessus, regard 2 m devant la voiture ; lissage critique de 0,3 s.
- Embarquée : pose de la vue pilote (`rg_camera_view` de la vue intérieure).
- TV : postes tous les 250 m de station, à 18 m du centre de la route côté extérieur du virage (signe de la courbure, sinon à gauche), 5 m de hauteur (`rg_host_road_frame`) ; poste actif = le plus proche devant la voiture ; champ ajusté pour garder la voiture à 15 % de la hauteur de l'image.
- Plan de caméra : liste `[{ "from": s, "camera": "tv" | "chase" | "onboard" }]` ; défaut : alternance TV 8 s, poursuite 6 s, embarquée 6 s.

## Tâche de rendu (`-rgreplayrender=<json>`, `ARacingReplayRenderer`)

`{ "outDir", "fps": 60, "width", "height", "mode": "cinema" | "pathtracer", "samples": 256, "start": s, "duration": s, "cameras": [...] }`. Pour chaque image de sortie : avancer l'hôte de `1/fps` (pas fixe), poser la caméra, puis attendre l'accumulation (`cinema` : 8 images sans avancer l'hôte, puis capture ; `pathtracer` : `samples` échantillons, `r.PathTracing.SamplesPerPixel`, débruiteur actif), écrire `frame_<n:06>.png`. Qualité `cinema` : préréglage Ultra + `r.Lumen.*` poussés (liste relevée par `-ListCVars` et consignée), résolution d'écran 100 %. `pathtracer` : `r.PathTracing=True` dans `DefaultEngine.ini` (section `[/Script/Engine.RendererSettings]`).

## Script `tools/unreal/render-replay.ps1`

Paramètres `-Replay`, `-Out`, `-Mode cinema|pathtracer`, `-Resolution 3840x2160`, `-Fps 60`, `-Start`, `-Duration`, `-Samples`. Écrit la requête de session (rejeu), la tâche, lance le client, attend, puis assemble `video.mp4` avec ffmpeg (`RACINGGAME_FFMPEG` ou `PATH`, H.264, CRF 16, yuv420p) s'il est trouvé ; sinon PNG seuls et message.
