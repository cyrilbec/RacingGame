# Prompt 16 — Finalisation

Modèle : Haiku, thinking low (documentation, validations, archivage).

- Aucune nouvelle fonctionnalité. Une correction de code délicate se confie à un sous-agent `sonnet`, demandé explicitement ici.
- Documentation :
  - `src/clients/RacingGame.Client.Unreal/README.md` : prérequis (carte graphique compatible ray tracing, DirectX 12, plugin DLSS facultatif), `build-materials.ps1`, `capture-track-render.ps1`, options `-rgcapture=` et `-rgfg=`, réglage `FrameGeneration`, table des préréglages (lien vers `RacingRenderQuality.cpp`).
  - `docs/portage-moteur.md`, section 3 « Intégration Unreal (état réel) » : éclairage par `ARacingEnvironment`, matériaux générés par script, champs de `Weather.Look` nuls dans l'hôte natif (seuls `fog_density`, `off_road_wetness` et `adjustment_saturation` sont lus).
  - `docs/ARCHITECTURE.md` : une ligne si la liste des exports natifs y figure.
- Planche de comparaison avec Godot (seul prompt qui lance Godot) :
  1. `./tools/godot/capture-track-render.ps1 -Tag ref46 -Stage imola_2024 -State tous -Quality Haut`.
  2. `./tools/unreal/capture-track-render.ps1 -Tag p16 -Stage imola_2024 -State tous -Quality Haut -Compare captures/rendu-piste/ref46`.
- Validation : `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`, suite headless complète, `./tools/verify-quick.ps1` complet, `python -I tools/check_plans.py`.
- Archivage : `git mv docs/plans/46-unreal-lumiere docs/plans/archives/46-unreal-lumiere`, liens corrigés, commit.
- Compte rendu, à transmettre à l'utilisateur :
  - chemins des trois planches `comparaison-imola_2024-<etat>.png` ;
  - cadences par préréglage en 3440×1440 (acquis des prompts 14 et 15) ;
  - à refaire dans le dépôt principal après la fusion (`Content/` et `artifacts/` ne sont pas versionnés) : `publish-host.ps1`, `import-content.ps1`, `build-materials.ps1` ;
  - essais en jeu restants : partie sur Imola par temps sec puis sous pluie constante en Haut ; passage de l'ombre au soleil en vue habitacle (exposition) ; ombres de nuages qui défilent ; mirage au bout de la ligne droite ; flou de mouvement à haute vitesse ; latence avec la génération d'images.
