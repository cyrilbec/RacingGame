# RacingGame.Race.Server

Racine de composition du serveur de course (catégorie `serveur`) : seul projet avec `Host` à référencer à la fois `Session` et `AI`. Il dépend de `AI`, `Physics`, `Race.Protocol` et `Session`.

- `AiWorld` : possède le `CarWorld` des IA (identifiant = indice + 1). `Advance(step)` fait avancer les voitures puis résout les contacts entre elles ; `PostStates` envoie un `CarStateMessage` par IA et par pas.
- `RaceDirector` : participants (au plus 32), `Joined` à l'arrivée, `Started` au premier pas.
- `RaceServer` : `ILocalCarServer`, avancé par la session après le pas du joueur. `AdvanceStep(s)` vide la file, avance le monde des IA, puis publie les états. Il avance aussi sans IA (contre-la-montre). `Reset` et `Republish` publient l'état des voitures pour qu'il soit livré au pas 0.
- `LocalRaceComposer.Attach(RaceCompositionContext)` : transport en mémoire synchrone (`InMemoryRaceLink`, latence d'un pas), monde des IA, directeur et serveur ; passé à `SessionCompositionRequest.Race` (l'hôte le passe toujours). `AddOpponent(session, solver, driver, spawn)` sert aux contrôles et aux bancs qui fournissent un solveur déjà construit.

Mode synchrone : le serveur tourne dans le thread de simulation, sans horloge, thread ni verrou. Le joueur voit les IA avec un pas de retard ; jusqu'au prompt 05 du plan 136, il n'y a aucun contact entre le joueur et une IA.
