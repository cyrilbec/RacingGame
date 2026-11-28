# Prompt 02 — Dépôt dans le solveur et rejeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-session.md](contrat-session.md).
Contrats à lire : [contrat-physique.md](contrat-physique.md).

**But.** Faire évoluer la carte pendant la conduite et garder le rejeu déterministe.

**Fichiers.** `src/RacingGame.Physics/TrackRubberState.cs` (ajout `Deposit…`), `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (appel), fichiers du rejeu (`ReplayFile`, chercher par grep), `src/RacingGame.Client/RacingGameRoot.cs` (construction de l'état, ligne ~124), nouveau `src/RacingGame.Physics.Headless/RubberDepositScenarios.cs`.

**Travail.**
1. `TrackRubberState.DepositFromWheel(station, offset, lateralSlipSign, slidingPowerW, normalLoadN, distanceRolledM, dt)` :
   - gomme fine : `rubber += DepositPerJoule · P · dt` étalée sur la largeur de l'aire de contact ;
   - billes : `marbles += MarblesPerJoule · max(0, P − MarblesThresholdWatts) · dt`, déposées à `offset + lateralSlipSign · MarblesThrowMeters` (étalement ±0,4 m) ;
   - balayage : sous la roue, `marbles *= 1 − MarblesSweepPerMeter · distanceRolledM` si la charge > 500 N ;
   - pluie (`wet`) : `marbles *= 1 − 0,02 · dt` sur les cellules touchées ;
   - bornes 0..1, aucun dépôt hors bande.
2. Calcul de `P` (puissance de glissement) dans le solveur à partir des forces et vitesses de glissement déjà calculées pour la roue (`VehicleSimulator.Tires.cs`, autour de `_tireSpatial.Step`).
3. Sessions : la carte **persiste entre les essais** d'une même session (la piste évolue). Au début de chaque essai, mémoriser l'empreinte de la grille de départ.
4. Rejeu : enregistrer les paramètres triés `rubber.level` (niveau de l'état de piste) et `rubber.sha256` (empreinte de la grille au départ de l'essai) dans la liste existante (clé, valeur) de l'en-tête — pas de changement de format. Écrire la grille de départ à côté du rejeu (`<fichier>.rubber.bin`, format `RRB1`). Au rejeu : charger ce fichier, vérifier l'empreinte, sinon refuser avec un message en français.
5. `RacingGameRoot` : construire `TrackRubberState` si `stage.RubberBaseline` existe, avec `initial = baseline.Clone()` mis à l'échelle par le niveau d'état de piste (paramètre `RubberLevel` lu dans les réglages ; par défaut 0 = « neuve »). prompt 08 ajoutera le choix dans le menu.

**Scénarios.**
- Roue bloquée en ligne droite : la gomme augmente seulement sous la trajectoire des roues ; aucune bille sous le seuil.
- Dérive : billes déposées du côté extérieur, à `MarblesThrowMeters ± 0,4` m.
- Passages répétés sur des billes : elles diminuent.
- Énergie nulle → grille inchangée au bit près.
- Rejeu : un tour avec carte non vide enregistré, relu et re-simulé → états identiques au bit près (s'inspirer du scénario « Replay : un tour de l'ovale… ») ; grille annexée altérée → refus.

**Doc.** `docs/replay.md` (paramètres `rubber.*`, fichier annexe, refus), section « Gomme sur la piste » du README physique (dépôt, billes, balayage, pluie).

---
