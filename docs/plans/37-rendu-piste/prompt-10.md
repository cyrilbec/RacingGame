# Prompt 10 — Ciel dynamique et nuages volumétriques

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-nuages.md](contrat-nuages.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif :
  - `Gameplay/CloudField.cs`, avec la couverture partagée et les uniformes globaux `rg_cloud_*` ;
  - `Assembly/SkyShader.gdshader` (atmosphère et nuages en marche de rayons), qui remplace l'HDRI de Moyen à Ultra ;
  - nuages pilotés par `FrameView.Weather.CloudCover01` ;
  - ligne « 10 » de la table.
- Fichiers de départ, dans `src/RacingGame.Client/` :
  - `Assembly/WorldEnvironmentBuilder.cs`, en entier : HDRI, soleil aligné sur le panorama ;
  - `Assembly/WeatherLook.cs` (`Present`) : ciel gris par le brouillard, à garder cohérent ;
  - `Assembly/RenderQualitySettings.cs` ;
  - `RacingGameRoot.cs` : lecture de `FrameView` à l'heure de présentation ;
  - `project.godot` (`[shader_globals]`).
- Contraintes :
  - garder la direction du soleil actuelle (celle du panorama) ;
  - en Bas, l'HDRI reste inchangé ;
  - le ciel gris de pluie (`WeatherLook`) doit encore se voir, en mélangeant la couleur du ciel vers `FogColor` selon `FogSkyAffect`.
  - Godot : `shader_type sky`, `use_quarter_res_pass` ; tester `AT_QUARTER_RES_PASS` et `AT_CUBEMAP_PASS` pour limiter le coût de la radiance (moins de pas en cubemap).
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 10-ciel -Compare 08-vibreurs`, puis `-Tag 10-ciel-ultra -Quality Ultra -Compare 08-vibreurs-ultra`.
  - Vue `ciel` : nuages volumétriques éclairés.
  - Toutes les vues : exposition et ambiance proches de la référence (pas de virage de teinte).
  - Au mouillé : ciel couvert.
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0 ; sinon Haut passe à 24 pas et 4 pas de lumière, puis le contrat est corrigé. Aucune erreur de shader.
- Acquis à proposer : pas retenus par préréglage ; `gpu_ms` Haut et Ultra ; uniformes globaux créés.
