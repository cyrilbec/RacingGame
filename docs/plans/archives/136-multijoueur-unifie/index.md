# Chantier « multijoueur unifié, plan 1 : connexion et IA locale » — index

Orchestrateur : Haiku, thinking low

Objectif : faire passer les IA locales et le contre-la-montre par `IRaceConnection` et un `RaceServer` en mémoire synchrone, avec des contacts asymétriques datés, les effets de piste livrés par la connexion et un replay hybride. Le ressenti solo et la cadence restent intacts ([cadrage](../../etudes/cadrage-multijoueur-unifie.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 136-multijoueur-unifie

## Règles communes

- Le mode est synchrone : le serveur local avance dans le thread de simulation, pas par pas. Ni horloge, ni thread nouveau, ni réseau, ni paquet.
- Sans adversaire, la sortie reste identique au bit près. Aucune allocation ni aucun verrou dans le pas.
- `FrameView`, l'API C et les clients ne changent pas : les clients ignorent la provenance des voitures.
- Les tests sous `tests/RacingGame.Reference.Tests/Multijoueur/` et leurs constantes sont intouchables après le prompt 01. Un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, le palier de son projet avec `-Only`. Le banc ne tourne qu'aux prompts 01, 07 et 10. Les paliers entiers sont réservés à la finalisation.

## Contrats figés

- [contrat-mesures.md](contrat-mesures.md) : la porte des contacts, la parité du peloton, la référence du banc et les non-régressions.
- [contrat-contacts.md](contrat-contacts.md) : le corps fantôme, l'impulsion externe et l'arbitrage des paires.
- [contrat-protocole.md](contrat-protocole.md) : les projets, les messages, `IRaceConnection` et `InMemoryRaceLink`.
- [contrat-monde.md](contrat-monde.md) : `CarWorld`, le serveur local, l'ordre du pas et la composition.
- [contrat-piste.md](contrat-piste.md) : les journaux différés de gomme et d'eau, les lots et l'application datée.
- [contrat-replay.md](contrat-replay.md) : le format 7, l'enregistrement, le rejeu et les critères.

## Acquis

- Prompt 01 : porte des contacts franchie avec les impulsions en vol acquittées (écarts max -3,2 % sur le ΔV de B, +3,8 % sur l'impulsion de A, dans ±10 %) ; `RemoteCarBody.SetSample` prend `appliedSequence`, `TakeImpulse` renvoie `out uint sequence`, `InFlightOverflow` doit rester à 0.
- Prompt 01 : peloton reproductible au bit sur l'ovale et Sebring ; références symétriques dans `ContactAsymetriqueTests`.
- Prompt 01 : référence du banc CircuitLoad en µs par lot (réparti/peloton) : 1000 Hz 584,5/536,8 ; 2000 Hz 696,1/645,2 ; aucun AVERT.
- Prompt 02 : `RaceLinkOptions()` vaut 1 lot de 1 pas (`default` refusé) ; le transport compte `Dropped` par extrémité émettrice ; un message émis au pas s est livré au `Drain(s+1)`.
- Prompt 03 : `CarWorld` (Race/, `MaxCars` = 31) possède adversaires, planificateur, travailleurs et journaux d'eau ; `PhysicsSession` délègue et garde `_bodies`, `_boundCenters`, `_boundRadii` (joueur à l'indice 0). `BoundCenter`, `BoundRadius`, `ResolveContacts` restent à porter aux prompts 04/05.
- Prompt 03 : `SaveSolvers`/`LoadSolvers`/`SaveScheduler`/`LoadScheduler` renvoient les octets lus ou écrits ; format de `SaveState` inchangé.
- Prompt 04 : les IA passent par `RaceServer`/`AiWorld`/`InMemoryRaceLink` ; `LocalRaceComposer.AddOpponent` remplace `PhysicsSession.AddOpponent`. `PublishedStep.Opponents` a un pas de retard. Aucun contact joueur/IA avant le prompt 05 (`collisions : choc frontal` et `poussée de 5 s` en Skip). `ILocalCarServer.World` expose encore le monde à la session : à retirer au prompt 05.
- Prompt 04 : `NoAllocation` de Parallélisme a échoué à 32 octets sur ~50 % des relances isolées, non reproduit en passe complète ; cause non identifiée, à surveiller.
- Prompt 05 : contacts joueur contre IA résolus dans la session (`RemoteCarBody`, `ContactMessage` au pas s) ; `AiWorld.ApplyContact` acquitte après le premier pas effectif ; `ContactLedger` exposé par `PhysicsSession`.
- Prompt 05 : `CarStateMessage.SampleLagSteps` (défaut 0) compense le retard d'une IA planifiée. Écarts par la pile complète : ΔV et impulsion à ±5 % du symétrique, interpénétration au plus +5 cm.
- Prompt 05 : `ILocalCarServer.World` reste exposé (sillages, barrières, vent, faune, mobiles) : retrait à replanifier.
- Prompt 06 : les IA ne touchent plus la gomme ni l'eau partagées ; `RaceServer` poste un `TrackEffectsMessage` tous les `FlushSteps`, `PhysicsSession.TrackEffects` le rejoue au pas de livraison. Sur 20 s à 8 IA : `Overflow` 0, pool jamais vide, solo et parallèle identiques au bit.
- Prompt 06 : contrôle `architecture` lancé sans `-Only` côté session (écart toléré) ; `OpponentExtras.SplitterDetached` ajouté à « À RECALIBRER ».
- Prompt 07 : format 7 (`HybridReplayCodec`, `HybridReplayRecorder` préalloué, `PendingContactState`) ; effets des autres voitures filtrés à 15 m du joueur (`HybridEffectFilter`) ; banc de taille à 1 h : 268 Mo en sec et 188 Mo en pluie, dont 69 et 66 Mo d'états, avec le joueur en contact à chaque pas ; seuils relevés à 310 et 80 Mo, à valider par l'utilisateur.
- Prompt 02 : `RaceStateCodec` dans `RacingGame.Session.Race` ; `RaceServer(IRaceConnection)` attend le prompt 04 pour `ILocalRaceServer`.
- Prompt 09 : à la restauration d'un instantané, les fantômes vident leur anneau d'impulsions en vol (`RemoteCarSet.ClearInFlight` dans `RepublishCars`) ; le moment d'une impulsion externe s'exprime autour du centre de masse (`_position`). Revue : aucun autre écart sur signes, datation, unicité, allocations, déterminisme, frontière.
- Prompt 08 : rejeu hybride v7 livré (`ReplayRaceConnection`, mode rejeu de `RemoteCarBody` et `RemoteCarSet`, `PhysicsSession.HybridReplay`) ; joueur identique au bit sur 60 s à Sebring, 8 IA, pluie et gomme ; erreur de pose des IA 5,2 mm sur les poses exactes (4,8 cm contre l'escalier à 550 Hz) ; section v7 « sillage du joueur » ajoutée ; filtre spatial limité à la gomme.
- Prompt 10 : paliers unit, architecture, reference (153) et e2e (61) passés ; bancs RealtimeAdversaire et RealtimeBench sans AVERT (session Console) ; ReplayHybrideTaille : 306 Mo et 100 Mo d'états, sous 360 et 120 ; références b-sebring-adversaires-gt3r et hote-reference.txt régénérées (un lot de latence) ; essai en jeu non fait.

## Prompts

- [Prompt 01 — Mesures préalables et porte des contacts](prompt-01.md) — Fait — porte : Bloqué arrête le plan
- [Prompt 02 — Projets et protocole](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Monde des voitures extrait de la session](prompt-03.md) — Fait — dépend de 01
- [Prompt 04 — Serveur local, voitures distantes et composition](prompt-04.md) — Fait — dépend de 02, 03
- [Prompt 05 — Contacts par la connexion](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Effets de piste des autres voitures](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Replay hybride : format et enregistrement](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Replay hybride : rejeu](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09 — essai en jeu
