# Prompt 01 — Valeurs périmées et build Unreal

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-echecs.md](contrat-echecs.md).

- Objectif : lignes 1 à 4 du contrat, rien d'autre.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingOpponentPawn.h` (l.38), `RacingScatter.h` (l.45) ; `src/RacingGame.Physics.Headless/FrameViewScenarios.cs` (l.21), `SimulationFaultScenarios.cs` (l.133), `FrontiereEntreesScenarios.cs` (l.57).
- Seules retouches de scénario permises : les trois valeurs périmées du contrat (192, 14, exclusion `KeychainContacts` avec sa raison en commentaire). Rien d'autre dans ces fichiers.
- Scénarios d'itération : `RG_ONLY=host frameview|défaut de simulation|frontière équivalence entrées` ; puis `./tools/unreal/build.ps1`.
- Critère de sortie : les trois contrôles verts ; `build.ps1` sans erreur (avertissements Unreal relevés dans le compte rendu).
