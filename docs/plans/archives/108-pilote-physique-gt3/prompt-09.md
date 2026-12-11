# Prompt 09 — Construire les bancs de séparation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C3](../../etudes/migration-physique/contrat-vertical-aero.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Construire dans le projet headless les deux bancs virtuels définis par le contrat de calibrage du plan 107 : banc pneu seul (charge, glissement, carrossage, pression imposés, sans suspension) et banc train seul (pose et efforts imposés au moyeu, loi d’adhérence coupée). Chaque banc couvre le mode historique et le mode opt-in.
- Points de départ : `ITireForceModel`, `BrushTireForceModel`, `Suspension/AxleKinematics.cs` (~92–120), `VehicleSimulator.Kinematics.cs` (~193–258), `src/RacingGame.Physics.Headless/Program.cs` (~744).
- Sorties : courbes par essai d’identification du contrat, valeurs comparées aux résultats analytiques, sans toucher au solveur. Garder intacts les scénarios et seuils du Prompt 01. Lister les commandes et libellés RG_ONLY dans le compte rendu.
