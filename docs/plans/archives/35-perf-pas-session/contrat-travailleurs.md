# Contrat — travailleurs des adversaires

Lu par les prompts 05 et 07.

## API (`RacingGame.Session`)

- `PhysicsSession.ConfigureOpponentWorkers(int workers)` : 0 donne le chemin série (comportement d'avant le plan). Appel avant le premier `Reset`, jamais pendant un lot. Il crée les threads une fois, avec la priorité du thread de simulation. Les threads sont libérés par `Dispose` de la session.
- Défaut de composition (`SessionComposer`, `GameHost`) : `Math.Clamp(Environment.ProcessorCount / 2 - 2, 0, 6)`. Valeur 0 si `opponents < 4`.
- `IDriverCommandSource.ReadsSharedTrackState` : membre d'interface par défaut, `true` (prudent). `AiDriver` le surcharge à `false` quand il n'a pas de `WetGripField`. `ManeuverDriver` et les sources scriptées du headless le surchargent à `false`.
- Compteurs de diagnostic, sans allocation : `PhysicsSession.ParallelOpponentSteps` (pas faits en parallèle) et `SerialOpponentSteps` (pas en série : configuration, `OffGrid`, grappe unique, écoute de calibrage).
- Nouveau fichier `Session/OpponentWorkers.cs` : `PhysicsSession.cs` reste sous 500 lignes.

## Ordonnancement d'un pas

1. Le thread de simulation fait avancer le joueur, sans changement.
2. Il forme les grappes ([contrat-grappes.md](contrat-grappes.md), prompt 06). Pour chaque grappe, la tâche est la suivante :
   - pour chaque adversaire de la grappe, par indice croissant : `GetCommand`, `Advance`, `ReadFootprint`, contrôle de finitude ;
   - en cas d'échec : message rangé dans un emplacement préalloué pour cet indice, puis passage à la grappe suivante.
3. Distribution : un compteur `Interlocked.Increment` sur l'indice de grappe. Le thread de simulation prend des grappes comme les travailleurs : un réveil tardif réduit le parallélisme sans rien bloquer. Il attend ensuite, en spin, le compteur de grappes terminées.
4. Après la phase : rejeu du journal `_wheel` dans l'ordre des indices. Ensuite, s'il y a des échecs, `SimulationFaultException` pour le plus petit indice en échec, avec le même message qu'en série. Une exception d'un autre type est capturée et relevée par `ExceptionDispatchInfo` (allocation seulement en cas d'échec). Enfin `ResolveCarContacts`, sans changement.
5. Travailleurs :
   - pendant un lot, ils attendent en spin entre les sous-pas ;
   - entre deux lots, ils attendent au plus 50 µs en spin, puis dorment sur un `ManualResetEventSlim` que le thread de simulation arme au début de `AdvanceBatch`.
   - Aucun verrou, 0 octet par pas.

## Règles du dépôt à amender (prompt 07, `docs/ARCHITECTURE.md`)

- Tableau « Threads » : ligne « Adversaires (travailleurs) ».
- Règle « Aucun verrou… ne pas en ajouter d'autres » : préciser que la phase des adversaires synchronise par compteurs `Interlocked` et un `ManualResetEventSlim` armé une fois par lot, et ne prend aucun verrou.
