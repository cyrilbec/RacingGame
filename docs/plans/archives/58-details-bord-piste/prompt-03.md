# Prompt 03 — Dents dans le solveur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-profil.md](contrat-profil.md).

- Objectif : appliquer le champ au contact du pneu (section « Application dans le solveur »). Écrire d'abord les scénarios, les voir échouer, puis coder.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (`SampleTireSupport` ~100, `TrySampleTireContact` ~177-248), `VehicleSimulator.cs` (`SetTrackQuery` ~98, rugosité ~283-297), `VehicleSimulator.State.cs` (commentaire ~16 : y déclarer les nouveaux champs), `Contracts/SolverRevision.cs`, `src/RacingGame.Physics.Headless/BumpScenarios.cs` (piste synthétique, tenue de vitesse), `KerbTeethScenarios.cs`.
- Scénarios (véhicule `2024_porsche_992_gt3_r`, 1000 Hz, piste plane avec bande λ 0,30, H 0,008 sous les roues gauches, 80 km/h tenus) :
  - « dents : fréquence » : pic du spectre de charge avant gauche à 74,1 ± 2 Hz ; amplitude à ce pic entre 10 % et 65 % de la charge statique ; charge jamais nulle.
  - « dents : volant » : moment de pivot des forces normales (`ForceFeedbackOutput`) : raie à 74 Hz au moins 5 fois celle de la même course sans dents ; valeur en Nm affichée.
  - « dents : stabilité » : volant droit 2 s sur les dents, écart de cap < 3°.
  - « dents : sans fichier » : état identique au bit avec champ nul et avec l'ancienne piste ; « dents : allocation » : 0 octet par pas.
- Comportement changé (Sebring) : incrémenter `SolverRevision.Current` et régénérer `fingerprints/solver.json` (`--update-fingerprints`) ; les empreintes des cas existants doivent rester identiques, sinon `Bloqué`.
- Scénarios d'itération : `RG_ONLY=dents :|pneu|dévers|empreinte|Replay :`.
- Critère de sortie : scénarios verts ; amplitude et Nm dans « Acquis ». Seuil non atteint : `Bloqué` avec les valeurs, ne pas déplacer le seuil.
