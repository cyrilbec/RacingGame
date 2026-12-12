# Cadrage : hôte modulaire (fonctionnalités, écrivain unique, désactivation, budgets, registre)

**Statut** : décidé (A2 : `IHostFeature` et liste unique)
**Date** : 2026-12-12

Fiche A d'un ensemble de trois : B `cadrage-contrat-et-donnees.md` (dépend de la liste des blocs produite ici), C `cadrage-affinite-threads.md` (indépendante).

## Symptôme

Prévention : rien n'est cassé, mais l'hôte croît par accumulation. `GameHost` compte 12 fichiers partiels ; ajouter une fonctionnalité touche `Compose`, `Tick` et `DisposeCore` ; 9 publieurs sur 21 sont appelés à la main hors de `BuildFramePublishers` ; 4 blocs de `FrameView` ont plusieurs écrivains ; plusieurs fonctionnalités éteintes restent composées et publiées à vide. Sans règle, chaque ajout augmente le couplage et le coût du suivant.

## Réussi si

- Scénario / mesure :
  - « architecture : partiels de GameHost » : liste fermée ; ajouter une fonctionnalité ne crée aucun partiel ni champ dans `GameHost` (une ligne d'enregistrement).
  - « frontière : écrivain unique » : chaque bloc de premier niveau de `FrameView` a un seul écrivain déclaré ; un second écrivain fait échouer le scénario. Zéro exception à la fin du plan.
  - « fonctionnalités : désactivées » : session avec chaque fonctionnalité facultative éteinte ; aucun module correspondant composé, 0 octet par `Tick`, empreinte du solveur inchangée.
  - Budget : temps par module sur le thread principal mesuré en headless, `AVERT` au-delà du budget ; 0 octet par `Tick`, `ControlsService.RefreshSamples` compris.
  - Registre : « fonctionnalités complètes » vérifie pour chaque entrée données, module, bloc, lecture Godot (ou dérogation nommée), scénario, doc.
  - Non-régression : `FrameView` sur une séquence rejouée identique avant et après refonte (comparaison champ à champ, au bit près hors champs d'horloge réelle).
- Essai en jeu : une spéciale avec adversaires, pluie et oiseaux, puis la même tout éteint ; rendu, HUD, caméras (dont photo et rejeu), essuie-glaces identiques à l'avant-refonte.

## Priorité et hors périmètre

Priorité : refonte du code d'abord, verrouillage ensuite. Hors périmètre : client Unreal (aucune modification C++ ni import ; la parité de lecture reste vérifiée par les scénarios existants), solveur (empreinte inchangée), launcher, nouvelles fonctionnalités.

## Contraintes dures

Contrat d'hôte inchangé vu des clients (pas de changement de `FrameView` ni de l'API C dans ce plan, sauf déplacement d'écrivain interne). Fréquences temps réel par défaut intactes ; banc si le coût du `Tick` change. Règles de `docs/ARCHITECTURE.md` (frontière, thread unique de l'API Godot).

## État existant

- `GameHost` (`src/RacingGame.Host/`) : `GameHost.cs` (création, verrou `UserDataLock`, `DisposeCore`), `.Compose` (`Compose`, `Start` : contrôles, `SessionComposer`, audio, `ConfigureSkidMarks`, boucle, `SessionInfoBuilder`, ciel, saisons, `BuildFramePublishers`, oiseaux), `.Tick` (`Tick`, `BuildFramePublishers`, `UpdateCamera`, `UpdateAudio`, copie gomme/eau, `DrainSkidMarks`), `.Link`, `.ClientRelay`, `.Options`, `.Info`, `.HostComputed`, `.Presentation` (`FillControlsPresentation` : FFB, cadences), `.Commands`, `.Recording`, `.Photo`, `.Rehearsals`.
- `IFramePublisher` (`Presentation/IFramePublisher.cs`, interne : `Reset`, `Publish(in FrameContext, ref FrameView)`) ; `FrameContext` (ref struct : `Previous`, `Latest`, `Blend`, `DeltaSeconds`, `Coordinates`, `ReplayActive`, `Built`, `Player`, `AdvancedSeconds`, `StepSeconds`).
- Liste : `TyresPublisher` (si `_tires`), `OpponentPublisher`, `SprayPublisher`, `WeatherPublisher`, `SurfacePublisher`, `HudPublisher`, `DashboardPublisher`, `WeatherFxPublisher`, `EffectsPublisher`, `SkyPublisher`, `SeasonPublisher`, `LampsPublisher`. Hors liste : `ParticlePublisher`, `VergePublisher`, `ScatterPublisher`, `CameraDirector`, photo, `BirdPublisher`, `WakePublisher`, `DriverPublisher`, `WindscreenBuffer.Step`.
- `FrameViewBuilder.Fill` écrit `Body`, `Inputs`, `Stage`, `Ground`, `Health`, `Wheels`, `Dynamics`, `Damage`, `Dashboard`, `Tyres`, `Wipers` ; `GameHost.Tick` écrit `Camera`, `Replay`, `BodyAnchors`, `PauseState`, `ResumeCountdown`, `SteeringLockRad`, `Scatter`, `TracksideObjectCount`.
- Écrivains multiples : `Camera` (`FrameViewBuilder.FillCamera`, `CameraDirector`, `GameHost.Photo`), `Tyres` (`FillTyres`, `TyresPublisher`), `Wipers` (`FillWipers`, `GameHost.Tick` en répétition), `DashScreen` (`DashboardPublisher`, `GameHost.Tick` en répétition).
- Désactivables, propres : oiseaux (`HostBirdDensity.None` ou `WildlifeData.TryLoad` échoue → rien composé), lien (`HostOptions.LinkName` vide), déformation des pneus (`Visual.TireDeformation` absent → pas de `TyresPublisher`), essuie-glaces (`Visual.Wipers`).
- Désactivables mais composés ou publiés à vide : adversaires (`HostOptions.Opponents` vide, `OpponentPublisher` publié), météo et eau (`Composed.Water` null, `WeatherPublisher`/`WeatherFxPublisher` publiés), gomme (`Composed.Rubber` null), saisons (`HostRenderEffect.Seasons`, `SeasonPublisher` inactif publié), `Scatter` (rayon 0, publieur créé), bas-côtés (`VergePublisher.Configure(null)`), audio (`HostOptions.Audio` None → `NullAudioBackend`, `UpdateAudio` appelé), dégâts (`HostDamageMode.Off`, `_damageMaxCrush` calculé), rejeu (`HostOptions.ReplayPath`). Non désactivable : traces de pneus (`ConfigureSkidMarks` inconditionnel).
- Effets de rendu (`HostRenderEffect` vent, herbe, SDFGI…) : transmis au client par la table de rendu, l'hôte ne les compose pas.
- Mesures : « 0 octet par Tick » dans `ContratHoteScenarios.Composition` et `ControlsHostScenarios` (ne couvre pas `ControlsService.RefreshSamples`, qui crée dictionnaire, listes et tableaux à chaque appel, écart connu dans `docs/ARCHITECTURE.md`) ; temps de `rg_host_tick` en µs par `tools/native/run-bench.ps1` (`rg_bench.cpp`) ; aucun temps par publieur.
- Parité clients : `ClientRegistry` (`All`, `NotRead`), `FrontiereVueCommuneScenarios.VerifyBothClients`, `FrontiereCouvertureScenarios` : base du registre de fonctionnalités.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| A1 contrôles seuls | Verrouille, sans réduire le couplage ; 4 écrivains multiples en dette | 3-4, Sonnet | Faible | Non, écartée par la priorité « refonte d'abord » |
| **A2 `IHostFeature` + liste unique** | Tous les critères | 8-10, Sonnet (Opus pour l'interface si deux échecs) | Ordre du `Tick` modifié : régression visuelle ; couvert par la comparaison de `FrameView` | Non |
| A3 ordonnanceur de systèmes (ECS : Bevy, Unity DOTS) | Tous, plus dépendances déclarées | 12+ | Surdimensionné pour ~25 modules | Non, écartée (coût) |

## Option retenue et pourquoi

A2. Un module de fonctionnalité porte composition, réinitialisation, publication, budget et libération ; `GameHost` ne garde que le cycle de vie et une liste ordonnée explicite. Ordre d'exécution : mesure et référence, interface et migration des publieurs de la liste, migration des publieurs hors liste, résolution des quatre blocs à écrivains multiples, désactivation (ne pas composer, traces de pneus désactivables), `RefreshSamples` sans allocation, registre, verrouillage (scénarios et `docs/ARCHITECTURE.md`).

## Mesures préalables (premier prompt)

Capture de référence de `FrameView` sur un rejeu fixe (adversaires, pluie, oiseaux) ; temps et allocations par publieur et par appel hors liste ; allocations de `RefreshSamples` par image. Ces chiffres fixent les budgets (pas d'estimation au jugé).

## Pré-mortem : causes et contre-mesures

- Ordre du `Tick` changé, une donnée est lue avant d'être écrite (caméra après photo, pare-brise après projections) → la liste unique reprend l'ordre actuel à l'identique ; comparaison de `FrameView` au bit près à chaque prompt de migration.
- L'interface devient fourre-tout (méthodes vides dans la moitié des modules) → interface minimale, capacités facultatives séparées ; critère : aucune méthode vide obligatoire.
- Une fonctionnalité non composée laisse le client sans bloc attendu → bloc à sa valeur par défaut, documentée ; scénario « désactivées » relit la vue avec le client factice.
- Budgets mesurés sur une machine rapide, `AVERT` jamais vu → budgets relatifs (part du `Tick`) et absolus, confirmés au repos comme le banc.
- Registre déclaratif qui dérive du code → registre construit depuis les modules enregistrés, pas une liste écrite à côté.
- `Photo` et `Rehearsals` mal classés (mode, pas fonctionnalité) → les traiter explicitement au prompt de migration hors liste ; — essai en jeu du mode photo.

## Questions ouvertes

- Budget par défaut d'un module : à fixer après la mesure (prompt 1).
- Faut-il que l'interface vive dans `Host` (interne) ou dans un projet dédié ? Par défaut interne à `Host` ; un projet seulement si la fiche C ou un futur besoin l'exige.
