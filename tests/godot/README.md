# Scripts Godot de vérification

Lancés par `tools/verify.ps1` (les rendus avec affichage sont marqués « rendu »). Chaque script s'exécute avec `godot --headless --path src/clients/RacingGame.Client.Godot --script tests/godot/<nom>.gd -- <mode> <dossier utilisateur isolé>`, sauf indication contraire. `verify_vehicle.gd`, aide partagée, reste dans `tools/godot/`.

- `verify_wiper.gd` : essuie-glaces, balai passif, moteur `Off`/`Low`, géométrie de la vitre (`--wiper`). Accepte `--vehicle <id>`.
- `verify_mirror_schedule.gd` : rétroviseurs redessinés au rythme du planning (`--mirror-schedule`, cadence, sonde, contenu optionnel) ; `redraws` = ceil(`frames` / cadence) plus ou moins 1 en vue intérieure.
- `verify_center_mirror.gd` : rétroviseur central, type `mirror` ou `camera`, maillages résolus, rendu en vue intérieure (`--center-mirror`, type attendu, `.png` optionnel). Accepte `--vehicle <id>`.
- `verify_tire_deformation.gd` : déformation visuelle des pneus, shader sur les pneus seuls, retour aux matériaux d'origine (`--tire-deformation`). Accepte `--vehicle <id>`.
- `verify_free_camera.gd` : caméra libre, orbite, jamais sous la piste, sortie, souris libérée (`--free-camera`). Accepte `--vehicle <id>`.
- `verify_dashboard_display.gd` : écran du tableau de bord, pages parcourues, commandes transmises au solveur (`--dashboard-display`). Accepte `--vehicle <id>`.
- `verify_dashboard_leds.gd` : LED du tableau de bord, émission, barre de régime, clignotement au limiteur (`--dashboard-leds`). Accepte `--vehicle <id>`.
- `verify_fuel_menu.gd` : essence au départ (`--fuel-menu`). Accepte `--vehicle <id>`.
- `verify_sebring_stage.gd` : chargement et départ à Sebring (`--sebring --porsche`).
- `verify_stage_replay.gd` : mode rejeu sur les replays produits par le headless (`--stage-replay`, trois `.rgreplay`).
- `verify_stage_materials.gd` : shaders Assetto Corsa des circuits et cohérence de `materials.json` (`--stage-materials`, `--stage <id>`).
- `verify_vegetation.gd` : arbres 3D d'un circuit, nombre d'arbres et couloir de l'axe (`--vegetation --stage <id>`).
- `verify_trackside.gd` : objets de bord de piste et habillage d'un circuit (`--trackside --stage <id>`).
- `verify_trackside_geometry.gd` : extension de `verify_trackside.gd` pour la zone déformable et la pose du panneau de Sebring (`--trackside --stage sebring`). Non lancé par `verify.ps1`.
- `verify_ribbons.gd` : rubans de chaussée d'un circuit, nombre par type, distance au sol (`--ribbons --stage <id>`).
- `verify_wildlife.gd` : oiseaux sur un jeu d'essai injecté, groupes, ombre et shader (`--wildlife`).
- `verify_render_look.gd` : application des réglages de rendu, une propriété relue par choix (`--render-look`, sans partie).
- `verify_tire_emissions.gd` : émissions de pneus, fumée seulement pendant un blocage (`--tire-emissions`). Accepte `--vehicle <id>`.
- `verify_rubber_overlay.gd` : gomme sur la piste (`--rubber-overlay`, rendu).
- `verify_skidmarks.gd` : traces de pneus (`--skidmarks`, rendu).
- `verify_wet_track.gd` : piste mouillée, vues virage, ligne droite et flaque (`--wet-track`, rendu).
- `verify_rain_render.gd` : pluie et pare-brise, particules et secteurs séchés (`--rain-render`, rendu).
- `verify_water_film.gd` : film d'eau sur la carrosserie, dérive au freinage et en virage (capture `artifacts/gouttes-carrosserie/film.png`). Exige un rendu GPU, à lancer à la main avec affichage, hors `verify.ps1`.
