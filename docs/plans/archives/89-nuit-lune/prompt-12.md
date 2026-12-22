# Prompt 12 — Mesure des coûts de nuit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-eclairage-circuits.md](contrat-eclairage-circuits.md), [contrat-vue-nuit.md](contrat-vue-nuit.md).

- Objectif : mesurer au banc le budget de nuit (cas courant ≤ +4,0 ms GPU (initialement +1,0 ms, assoupli après mesure par décision de l'utilisateur), pire cas ≤ +2,5 ms, par rapport au même circuit de jour) dans les deux moteurs, et la cadence physique et FFB (banc headless `--bench`) ; confirmer ou abaisser les valeurs de départ non mesurées : plafonds de sources de circuit (128 Unreal, 48 Godot, 4 ombres), défauts du rang 43 « Lumières des adversaires » (Godot 8, Unreal 16).
- Conditions : préréglage Haut, 3440×1440 si possible (annoncer la résolution), banc seul sur la machine ; cas courant : Road Atlanta, 23:00, joueur et 5 adversaires, sec ; pire cas : Long Beach, 23:00, 31 adversaires dans le champ, pluie forte.
- Outils : Godot, écrire `tools/godot/measure_night_lights.gd` sur le modèle de `tools/godot/measure_windscreen_gpu.gd` (mesure `gpu_ms`, jour puis nuit, mêmes conditions) ; Unreal, `gpu_ms` de `Source/RacingGame/RacingCapture.cpp` (client Unreal), MegaLights désactivé puis activé (`Config/DefaultEngine.ini`). Aucun code de jeu ajouté pour la mesure.
- MegaLights : activé seulement s'il fait tenir le budget Unreal que la configuration désactivée ne tient pas ; sinon laissé désactivé.
- Dépassement : abaisser le défaut du rang 43 ou le plafond de sources de circuit (constantes du contrat), puis remesurer une fois ; toujours au-delà : le signaler, sans élargir le budget. Valeurs tenues : les écrire « mesurées » dans `contrat-eclairage-circuits.md` et `contrat-vue-nuit.md`.
- Scénarios : aucun ; banc headless obligatoire (prompt 14 et prompt 07 touchent `RacingGame.Physics`, `RacingGame.Session`, `RacingGame.Host`).
- Critère de sortie : tableau des mesures dans `docs/plans/archives/heure-nuit-saisons-sondes.md`, section « Mesures du plan 89 » (avec la colonne MegaLights) ; défauts et plafonds finals dans les contrats.
