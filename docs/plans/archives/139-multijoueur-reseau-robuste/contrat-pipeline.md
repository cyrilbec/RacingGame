# Contrat — mode en pipeline du monde des IA

Repris de la fiche, « Variante en pipeline ». Critère de sortie : identique au bit près au mode synchrone séparé avec la même latence.

## 1. Option et composition

- Option générique `session.aiPipeline` (booléen, défaut faux), aide dans `OptionHelp.cs`, chaîne comme `session.netLatencyMs` jusqu'à `RaceCompositionContext.AiPipeline`.
- Avec l'option : mode réseau (piste du serveur séparée, effets et classement sérialisés, `contrat-piste.md`), **latence forcée à 2 lots au moins** (`LatencyBatches = max(2, demandé)`), transport `InMemoryRaceLink` en version sans verrou à un producteur et un consommateur (`threadSafe: true`) si les conditions réseau sont `None`, sinon `SimulatedNetwork` avec la même propriété.
- Sans adversaire, l'option est ignorée.

## 2. Files sans verrou

- Par sens, chaque file typée et la file d'ordre ont un index de tête (consommateur) et de queue (producteur) séparés ; le producteur écrit l'élément puis publie la queue par `Volatile.Write` ; le consommateur lit la queue par `Volatile.Read`, puis l'élément, puis publie la tête. L'entrée de la file d'ordre est publiée **après** l'élément typé. L'arène des charges utiles suit la même règle.
- Un seul thread produit par sens et un seul consomme : session → serveur produit par le thread de simulation, consommé par le thread du pipeline ; l'inverse pour serveur → session.

## 3. Ordonnancement

- `PipelinedLocalServer` (enveloppe du serveur local, mêmes interfaces que côté session) et un thread dédié « AI pipeline », réveillé comme les workers de `CarWorld.Workers`.
- `AdvanceStep(N)` appelé par la session après le pas N du joueur :
  1. attendre (attente active bornée, `SpinWait`) que le travail `N − 1` soit fini (`Volatile.Read(Completed) == N − 1`) ;
  2. publier le travail N (`Volatile.Write(Requested, N)`) et rendre la main.
- Le thread du pipeline exécute `RaceServer.AdvanceStep(N)` dès que `Requested == N`, puis publie `Completed = N`.
- Ainsi le monde des IA calcule N pendant que le joueur calcule N + 1 ; avec 2 lots de latence, la session au pas N + 2 lit des messages émis au plus tard au pas N, déjà publiés.
- `Reset`, `Republish`, `Dispose` : attendre la fin du travail en cours, puis exécuter en synchrone ; arrêt du thread au `Dispose`.
- **Aucune lecture par la session de l'état du serveur pendant un travail** : ni `CarWorld`, ni pools, ni `ContactLedger` partagé. Le registre des contacts est séparé par côté (envoyés : session ; appliqués : serveur), chacun écrit par un seul thread. Toute autre lecture trouvée (`grep` de `World`, `ILocalCarServer` dans la session) passe par un message ou s'exécute dans `Reset`/`Republish`, ou c'est `Bloqué (information manquante : …)`.

## 4. Scénario et banc

`src/RacingGame.Harness/PipelineScenarios.cs`, test `tests/RacingGame.Reference.Tests/Multijoueur/PipelineTests.cs` :
- Sebring, `2024_porsche_992_gt3_r`, joueur `AiDriver`, 8 IA, gomme activée, 1 000 Hz, 60 s ; une IA placée pour un contact avec le joueur dans les 10 premières secondes (grille resserrée, comme `ContactConnexionTests`).
- Course S : mode réseau synchrone, latence 2 lots, conditions `None`. Course P : même chose avec `AiPipeline`.
- Critère : états du joueur et de toutes les IA identiques au bit près à chaque pas ; classements identiques ; au moins un contact joueur–IA appliqué ; 0 octet alloué par pas après 5 s.
- Même scénario à 2 000 Hz.

Banc `tests/RacingGame.Bench/Ports/RealtimeAdversaireTests.cs` (nouveau cas, à côté de `AdversairesScenarios_CircuitLoad`) : 31 IA, 1 000 et 2 000 Hz, synchrone séparé contre pipeline ; rapport en µs par lot (moyenne, 99ᵉ centile) ; `AVERT` comme le banc existant. Le résultat se consigne dans le compte rendu ; aucune décision de mise en service par défaut.
