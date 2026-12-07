# Prompt 04 — Godot sans menu

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-scission.md](contrat-scission.md).

- Objectif : section « Menus et réglages » du contrat, lignes du lot 04 : suppressions, chemins par `SessionInfo`, qualité lue dans `SessionInfo`, option `--write-session` de Physics.Headless, trois scripts `tools/godot/*.gd` rebranchés sur `--session`.
- Fichiers de départ : ceux cités dans le contrat ; `src/clients/RacingGame.Client.Godot/RacingGameRoot.cs` (l.163, l.232-262, l.476), `Assembly/GodotContentStore.cs`.
- Pas de lancement de Godot (campagne) : build du csproj Godot seulement ; les scripts `.gd` se relisent.
- Scénarios d'itération : `RG_ONLY=l'hôte calcule : Godot|garde-fous|frontière` ; build de la solution.
- Critère de sortie : plus aucune référence Godot aux services de menu ; build vert ; dettes correspondantes retirées.
