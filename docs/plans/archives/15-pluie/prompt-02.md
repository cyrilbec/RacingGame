# Prompt 02 — Carte de drainage automatique

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-eau.md](contrat-eau.md).

**But.** Calculer pour chaque circuit les cuvettes (flaques) et les pentes d'écoulement, sans retouche manuelle.

**Fichiers.** Nouveaux : `src/RacingGame.Physics/Track/TrackDrainageMap.cs`, `src/RacingGame.Physics.Headless/DrainageMapTool.cs`, `DrainageScenarios.cs`. Modifiés : `HeadlessOptions.cs`, `Program.cs`, `src/RacingGame.Session/StagePackage.cs` (bloc `water`), `src/RacingGame.Client/stages/imola_2024/stage.json` et `water.bin`. Lire `docs/regles-agents.md`, section « Outils réutilisables ».

**Travail.**
1. `TrackDrainageMap` et format `RWB1` selon le contrat (lecture stricte, messages en français, comme `RubberGrid.Read`).
2. Option `--build-drainage-map --stages <dossier> --stage <id>` : échantillonne `ITrackQuery` au centre de chaque cellule (`Road` du circuit pour passer de (s, d) au monde), remplit les cuvettes (inondation prioritaire), calcule les pentes de la surface remplie par différences centrées, note le matériau. Cellule sans échantillon : capacité 0, pente du voisin.
3. Écrit `water.bin` et le bloc `water` de `stage.json` ; n'affiche que : taille, durée, nombre de cuvettes > 2 mm, p50/p95/max des capacités, dévers médian.
4. `StagePackage` : bloc `water` optionnel, chemin validé comme `rubber` ; absent = `TrackDrainageMap.Uniform`.

**Scénarios (`DrainageScenarios.cs`).**
- Écriture/lecture `RWB1` identiques au quantum près ; fichier tronqué ou version inconnue → `InvalidDataException`.
- Terrain synthétique incliné à 2 % avec une cuvette de 10 mm et 2 m de diamètre : capacité au centre 10 mm ± 0,5 ; nulle à 2 m de la cuvette ; pente latérale 0,02 ± 0,002 hors cuvette.
- Imola : la carte se charge, capacité médiane < 0,5 mm, au moins une cuvette > 2 mm, dévers médian entre 0,5 % et 4 % (signaler la valeur).

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : `tools/README.md` (index), `docs/integration-circuit-toolkit.md` (étape « Carte de drainage » après la carte de gomme), `src/RacingGame.Client/stages/README.md` (bloc `water`).

**Hors périmètre.** Évolution de l'eau (prompt 03).
