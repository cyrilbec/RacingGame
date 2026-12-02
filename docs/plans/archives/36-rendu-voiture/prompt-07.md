# Prompt 07 — Finalisation

Modèle : Haiku, thinking low

- Objectif : captures finales, documentation, archivage. Pas de nouvelle fonctionnalité.
- Décision utilisateur : le flou de rotation des jantes est abandonné. Retirer son chemin de code (disque de flou, `SetWheelSpin`/`SetWheelSpinForVerification` et leurs options de capture `-WheelSpin`/`--wheel-spin`), ou le désactiver proprement si le retrait casse le build. Les jantes restent en rendu net à toute vitesse ; la capture `06-roues-rapides` n'est pas refaite.
- Captures finales, pour chaque voiture :
  - Porsche : `-Tag 07-final -Compare 00-reference` ;
  - `mercedes_amg_gt3` et `porsche_992_gt3_cup` : `-Tag 07-final-<id> -Vehicle <id> -Compare 00-reference-<id>`.
  Une erreur de shader propre à une voiture se corrige avec un sous-agent `sonnet` demandé explicitement, avec une seule tentative.
- Documentation (lire la section « Documentation » de `docs/regles-agents.md`) :
  - `src/RacingGame.Client/vehicles/README.md` : blocs `visual.materials` et `visual.paint`, rôles, cuisson de l'AO (commande `tools/bake_vehicle_ao.gd`, à relancer pour toute nouvelle voiture) ;
  - `tools/README.md` : `capture-car-render.ps1`, `dump_vehicle_materials.gd`, `bake_vehicle_ao.gd` ;
  - `docs/ARCHITECTURE.md` : une ligne pour les extensions visuelles `VehicleSurfaceMaterials` et `VehicleSurfaceState`, si une liste des extensions existe (grep `IVehicleVisualExtension`).
- Validation : exception du plan (index). Aucun `verify-quick`, par choix de l'utilisateur. `dotnet build` et captures sans erreur.
- Archivage selon `docs/plans/README.md` (`git mv` vers `archives/`, liens corrigés, commit).
- Compte rendu :
  - chemins des 3 planches finales ;
  - essais en jeu restants : Porsche GT3 R, vue poursuite et cockpit ; sortie hors piste (saleté) ; pluie (gouttes, coulures) ; freinage fort (disques) ; choc (rayures) ;   - rappel que `verify-quick` n'a pas été lancé.
