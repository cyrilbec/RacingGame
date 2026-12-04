# Prompt 01 — Essai de jonction

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-rangement.md](contrat-rangement.md).

- Objectif et périmètre : section « Jonction » du contrat. Décider entre jonctions et copie avant tout déplacement. Prototype **jetable, jamais commité** ; arbre propre en fin de prompt (`git status` vide). Préalable à vérifier d'abord : `src/RacingGame.Launcher` existe et `RG_API_VERSION` vaut 2 (plans 25 et 44 fusionnés) ; sinon `Bloqué (information manquante : plans 25, 43, 44 non fusionnés)`.
- Une seule instance de Godot à la fois. Le prototype ne touche que `vehicles/` ; `stages/` et `surfaces/` suivent la même règle au prompt 02.
- Fichiers de départ : `tools/verify_vehicle.gd`, `tools/verify.ps1` (`New-GodotJob`, modèle de lancement d'un script), `tools/sync-assets.ps1` (~19-20).
- Scénarios d'itération : aucun.
- Critère de sortie : résultat de l'import et de `verify_vehicle.gd` à travers la jonction consigné dans « Acquis » proposé (« jonction acceptée » ou « jonction refusée : copie par sync-assets.ps1 »), dans les deux cas `Fait` ; arbre propre.
