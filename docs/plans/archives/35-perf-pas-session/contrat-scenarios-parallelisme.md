# Contrat — scénarios du parallélisme

Lu par le prompt 05 (qui les écrit). Les prompts 06 à 08 les font passer sans les modifier.

Fichier `src/RacingGame.Physics.Headless/ParallelismeScenarios.cs`, enregistré après les scénarios `adversaires :` de `Program.cs` (~l.595). Les scénarios échouent tant que les prompts 06 et 07 manquent.

1. `grappes : règle de fusion (six cas numériques)` : tableau « Cas numériques » de `contrat-grappes.md`.
2. `gomme et eau : portée d'accès (aucune cellule modifiée au-delà de AccessReachMeters)` :
   - appels `DepositFromWheel`, `DepositDebris`, `ThrowDebris` et `ApplyWheelPass` à plusieurs stations, décalages et largeurs, y compris au bord de la grille et au bouclage ;
   - comparaison des grilles avant et après chaque appel ;
   - toute cellule modifiée doit être à `AccessReachMeters` ou moins du point en coordonnées de route.
3. `adversaires parallèles : identiques au bit à la série (31 adversaires IA, circuit, gomme et eau sous pluie, 2 000 Hz, 3 s)` :
   - composition comme `AdversairesScenarios.AiGrid` (~l.198-215) ; poses par `GridSpawns.Behind`, en peloton ;
   - 10 adversaires en plus, répartis par `RoadAlignment.At(station)` tous les 150 m, dont un de part et d'autre de la station 0 et un à 30 m hors de la route ;
   - deux sessions, `ConfigureOpponentWorkers(0)` et `(4)` ;
   - comparer chaque publication (méthode du prompt 03), `water.Budget` et le hachage des grilles de gomme en fin de parcours ;
   - exiger `ParallelOpponentSteps > 0` et `SerialOpponentSteps > 0` (l'adversaire hors route force la série).
4. `adversaires parallèles : 0 octet par lot (31 adversaires, 4 travailleurs)`.
5. `adversaires parallèles : défaillance au plus petit indice (adversaires 7 et 3 non finis, même message qu'en série)` : décorateur sur le modèle de `SimulationFaultScenarios.WatchingSolver` (~l.161).
