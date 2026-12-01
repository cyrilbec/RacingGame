# Prompt 09 — Adversaires affichés dans Godot

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- **Objectif et périmètre** : section « Client » du contrat : argument `--opponents`, nœud `OpponentVehicleView`, application de `FrameView.Opponents`.
- **Fichiers de départ** :
  - `src/RacingGame.Client/RacingGameRoot.cs` : `Prepare` l.73-93, `_Process` l.215-255, `Release` l.24-31 ;
  - `src/RacingGame.Client/Assembly/VehicleAssembler.cs` l.11-34 et `src/RacingGame.Client/Vehicle/VehiclePackageLoader.cs` l.5 ;
  - `src/RacingGame.Client/Vehicle/VehicleView.cs` : `Present` l.318-345, pose et roues (modèle à suivre, sans cockpit) ;
  - `src/RacingGame.Client/Vehicle/VehicleView.Wheels.cs`.
- **Contraintes :**
  - Aucun calcul de simulation côté client ; aucune allocation par image dans `OpponentVehicleView`.
  - Le scénario « frontière : champs consommés » doit voir `Opponents` lu.
- **Scénarios d'itération** : `RG_ONLY=frontière` ; fin de prompt : headless complet, puis `dotnet build src/RacingGame.Client -c Release` (code de retour seul).
- **Critère de sortie** : client compilé.
- **Essai en jeu à demander** : lancement avec `--opponents` et 5 identifiants, à Imola. Voitures visibles, roues qui tournent, contacts au premier virage.
