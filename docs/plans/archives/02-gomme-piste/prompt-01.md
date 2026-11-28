# Prompt 01 — Modèle de données et adhérence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-session.md](contrat-session.md).
Contrats à lire : [contrat-physique.md](contrat-physique.md).

**But.** Créer la grille, les réglages, l'état de session et leur application à l'adhérence des pneus, sans dépôt (prompt 02).

**Fichiers.** Nouveaux : `src/RacingGame.Physics/Track/RubberGrid.cs`, `RubberSettings.cs`, `TrackRubberState.cs`, `src/RacingGame.Physics.Headless/RubberScenarios.cs`. Modifiés : `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`SimulationSetup`), `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (application du facteur), `src/RacingGame.Session/StagePackage.cs`, `src/RacingGame.Session/StageSetup.cs`, `src/RacingGame.Physics.Headless/Program.cs` (enregistrement).

**Travail.**
1. `RoadGridLayout` et `RubberGrid` selon le contrat (le plan 15-pluie réutilise `RoadGridLayout` pour l'eau avec ses propres pas de cellule). Largeur couverte : `halfWidthMeters` = demi-largeur de route + vibreurs + 3 m de dégagement (valeur fournie par l'appelant). Format `RRB1` petit-boutiste : signature, version u16 = 1, longueur f32, demi-largeur f32, StationCells i32, LateralCells i32, puis `Rubber` et `Marbles` quantifiés en u16 (0..65535), compressés Brotli. Lecture stricte (`InvalidDataException`, messages en français), comme `ReplayFile.Read`.
2. `TrackRubberState` : copie la grille initiale (jamais modifier la référence de `StageSetup`, partagée en lecture par `OptimalLapSearch`). `GripFactor` selon la formule des contrats. `PublishIfDue` produit un `RubberSnapshot` RG8 par échange de référence `volatile`, sans verrou dans le pas, au plus toutes les `PublishIntervalSeconds`.
3. Application dans `VehicleSimulator.Tires.cs` : une seule projection `Road.Project` par roue et par pas, au centre du contact (pas une par échantillon de l'aire de contact). Multiplier `GripScale` de chaque échantillon par `GripFactor(sample.MaterialId, wetness, station, offset)` avant `AddSurfaceSample` (`wetness` selon la règle du contrat, calculée en un seul endroit pour que le plan 15-pluie la rende continue). Si `Rubber` est null : aucun calcul, comportement identique au bit près. Appeler `PublishIfDue` en fin de pas.
4. `stage.json` : bloc optionnel `rubber` → `{ "map": "rubber.bin", "halfWidthMeters": 12, "asphalt": {...}, "curb": {...}, "depositPerJoule": 0, "marblesPerJoule": 0 }`. Absent = pas de carte. Valider le chemin comme les autres (`ValidateDataPath(..., ".bin")`). Fichier `map` absent mais bloc présent = grille vide aux dimensions du circuit. `StageSetup` expose `RubberBaseline` et `RubberSettings`.

**Scénarios (`RubberScenarios.cs`).**
- Écriture/lecture `RRB1` identiques au quantum près ; fichier tronqué ou signature fausse → `InvalidDataException`.
- `Sample` bilinéaire correct, bouclage en station autour de 0 / longueur, 0 hors bande.
- Sur une piste plate synthétique (réutiliser un `ITrackQuery` de test existant, ex. `DynamicsScenarios`) avec route droite : facteur 1 exact sans état ; avec `rubber = 1` sur le sec, l'accélération latérale maximale en virage stabilisé augmente de 3 à 5 % ; `marbles = 1` la réduit d'au moins 25 % ; `rubber = 1` sous la pluie la réduit de 7 à 13 %.
- Vibreur : sous la pluie, `rubber = 1` donne un facteur plus faible sur `Curb` que sur `Asphalt`.
- Déterminisme : deux simulations identiques avec état non vide → états bit à bit égaux.

**Doc.** `src/RacingGame.Physics/README.md` (nouvelle section « Gomme sur la piste » : grille, formule, réglages), `src/RacingGame.Client/stages/README.md` (bloc `rubber` de `stage.json`), `docs/PHYSICS.md` (ligne dans « Sous-systèmes »).

**Hors périmètre.** Dépôt, client Godot, outil de référence.

---
