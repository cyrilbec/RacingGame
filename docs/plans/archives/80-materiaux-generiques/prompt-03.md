# Prompt 03 — Godot applique le vocabulaire

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-vocabulaire.md](contrat-vocabulaire.md).

- Objectif : `src/clients/RacingGame.Client.Godot/Track/StageMaterials*.cs`, `WorldEnvironmentBuilder.cs` (l.134-187), `VegetationField.cs` (l.77) lisent `StageLook` ; un `switch` exhaustif sans branche par défaut par énumération ; mêmes shaders, mêmes paramètres qu'avant (aucun changement visuel voulu).
- Pas de lancement de Godot (campagne) : build du csproj Godot.
- Scénarios d'itération : `RG_ONLY=vocabulaire|frontière` ; build de la solution.
- Critère de sortie : partie Godot de « vocabulaire : deux clients » verte.
