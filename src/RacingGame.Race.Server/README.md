# RacingGame.Race.Server

Racine de composition du serveur de course (catégorie `serveur`) : seul projet avec `Host` à référencer à la fois `Session` et `AI`. Il dépend de `AI`, `Physics`, `Race.Protocol` et `Session`.

- `AiWorld` : possède le `CarWorld` des IA (identifiant = indice + 1). `Advance(step)` fait avancer les voitures puis résout les contacts entre elles ; `PostStates` envoie un `CarStateMessage` par IA et par pas.
- `RaceDirector` : participants (au plus 32), `Joined` à l'arrivée, `Started` au premier pas.
- `RaceServer` : `ILocalCarServer`, avancé par la session après le pas du joueur. `AdvanceStep(s)` vide la file, avance le monde des IA, puis publie les états. Il avance aussi sans IA (contre-la-montre). `Reset` et `Republish` publient l'état des voitures pour qu'il soit livré au pas 0.
- `LocalRaceComposer.Attach(RaceCompositionContext)` : transport en mémoire synchrone (`InMemoryRaceLink`, latence d'un pas), monde des IA, directeur et serveur ; passé à `SessionCompositionRequest.Race` (l'hôte le passe toujours). `AddOpponent(session, solver, driver, spawn)` sert aux contrôles et aux bancs qui fournissent un solveur déjà construit.

Mode synchrone : le serveur tourne dans le thread de simulation, sans horloge, thread ni verrou. Le joueur voit les IA avec un pas de retard. Les contacts joueur contre IA se résolvent dans la session (fantôme `RemoteCarBody`) ; le serveur applique le `ContactMessage` reçu (`AiWorld.ApplyContact`) au pas de livraison, avant le pas des IA, et acquitte le numéro dans `AppliedContactSequence` après le premier pas effectif de la voiture. Une IA planifiée qui saute un tick publie son état avec `SampleLagSteps`.
