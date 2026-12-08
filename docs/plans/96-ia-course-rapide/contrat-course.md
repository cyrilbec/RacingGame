# Contrat — contrôle de course (session)

Lu par les prompts 06, 07, 11, 12. Un prompt peut ajouter, pas renommer. Indices de voiture : 0 = joueur, `i + 1` = adversaire `i`.

## Réglages (`src/RacingGame.Session/Race/RaceSettings.cs`)

`public sealed record RaceSettings(int Laps, int PlayerGridSlot, ulong Seed)` ; `Laps` ∈ [1, 50], `PlayerGridSlot` ∈ [0, adversaires]. `SessionCompositionRequest` gagne `RaceSettings? Race = null` : null = pratique (comportement actuel inchangé, au bit près).

## Grille (`GridSpawns.Race`)

`public static VehicleSpawn[] Race(StageSetup stage, IReadOnlyList<VehicleSpecs> cars, int playerSlot)` ; `cars[0]` joueur. Emplacement `k` : rangée `k / 2`, colonne `k % 2` ; décalage latéral +2 m (colonne 0, gauche, ISO +Y) / −2 m ; station du centre = `StartStation − 10 m − rangée · 8 m` (bouclée). Le joueur prend l'emplacement `playerSlot`, les adversaires les autres dans l'ordre. Hauteur et orientation comme `GridSpawns.Behind`.

## Départ (`src/RacingGame.Session/Race/RaceStart.cs`)

États `RacePhase : byte { None = 0, Grid = 1, Lights = 2, Racing = 3, Checkered = 4, Finished = 5 }`. Grille 3 s de temps simulé, puis 5 feux allumés un par seconde (`LightsOn` 1..5), puis extinction après `0,5 + 2,0 · DriverRandom(Seed).NextFloat()` s → `Racing` (instant du vert = `GreenSeconds`). Avant le vert, toute commande de voiture a `Brake = max(Brake, 1)` (joueur compris).

## Suivi (`src/RacingGame.Session/Race/RaceTracker.cs`)

- Station par voiture : `RoadAlignment.ProjectNear(Vector2 point, float hintStation, float windowMeters)` (nouveau, recherche locale ±`windowMeters` autour de l'indice de `hintStation`, boucle comprise ; même résultat que `Project` quand la vraie station est dans la fenêtre) ; fenêtre 40 m.
- Tour : franchissement de `FinishStation` vers l'avant après plus de la moitié du tour parcourue depuis le précédent. Le premier franchissement après le vert ouvre le tour 1. Distance de course `D = tours · L + (station − FinishStation) mod L`.
- Classement : arrivés (par heure d'arrivée), puis en course et abandonnés derrière, par `D` décroissante.
- Écart au premier : échantillons (distance, temps) du premier tous les 10 m, tableau préalloué `⌈(Laps + 1) · L / 10⌉` ; `gap = t − T_premier(D)`. Tours de retard : `⌊(D_premier − D) / L⌋`.
- Damier quand le premier boucle `Laps` tours ; chaque voiture finit au franchissement suivant ; `Finished` quand toutes sont arrivées ou abandonnées, ou 120 s après le damier (les autres classées par distance).
- Abandon : moins de 10 m de progression en 30 s de course.
- Sortie, publiée avec le pas (`PublishedStep.Race`, `RaceStatus` struct à taille fixe, 32 voitures, sans allocation) : `Phase`, `LightsOn`, `RaceSeconds`, `Laps`, `CarCount`, et par voiture classée `CarIndex`, `Status` (0 en course, 1 arrivée, 2 abandon), `LapsCompleted`, `LastLapSeconds`, `BestLapSeconds`, `TotalSeconds`, `GapToLeaderSeconds` (−1 non défini), `LapsBehindLeader`, `StationMeters`, `LateralMeters`.
