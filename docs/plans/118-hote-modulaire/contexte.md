# Chantier « hote-modulaire » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Fiche d'origine (statut décidé, A2 : `IHostFeature` et liste unique) : [../archives/etudes/cadrage-hote-modulaire.md](../archives/etudes/cadrage-hote-modulaire.md). Son « État existant » n'est pas recopié ici.

## Faits établis (2026-12-12)

- `GameHost.Tick` (`GameHost.Tick.cs`), ordre actuel après `FrameViewBuilder.Fill` : `PublishTrackside`, `FillCamera`, `FillReplay`, répétition des balais, écritures directes (`BodyAnchors`, `PauseState`, `ResumeCountdown`, `SteeringLockRad`), `FillControlsPresentation`, `FrameContext`, boucle `_framePublishers`, répétition du tableau de bord, `EffectsPublisher.CopyTextures`, `ParticlePublisher.Publish(in view, coordinates, buffers)`, `VergePublisher.Update`, `ScatterPublisher.Update` puis `view.Scatter`, `CameraDirector` (suspendu en photo), `FillPhoto`, `BirdPublisher`, `WakePublisher`, `DriverPublisher` (si réglages), `WindscreenBuffer.Step`. Réinitialisations au changement d'essai : liste plus 9 appels à la main.
- `BuildFramePublishers` relie aussi des sources croisées (`WeatherPublisher.Sources`, `FogScaleSource`, `SunHazeSource`, `SeasonPublisher.DayNumberSource`) : dépendances entre modules à garder explicites.
- Machinerie headless réutilisable : `FrontiereClientScenarios` (`Play`, `Drive`, `Options`, `SteppedHost`, `ProbeScript` dont `Rain`), `OiseauxHoteScenarios` (`HostRun`, `HostBirdDensity.Normal`), mesures « 0 octet par Tick » dans `ControlsHostScenarios` (`GC.GetAllocatedBytesForCurrentThread`), `ClientRegistry.NotRead`.
- `ScatterPublisher` et `VergePublisher` calculent sur un `BackgroundWorker` : leurs résultats peuvent arriver à une image différente d'un passage à l'autre.

## Décisions

- Ordre des fiches : ce plan (A) passe avant le plan 117 (B, contrat et données), qui en dépend et le vérifie à son prompt 01. Le plan 116 (C, affinité de threads) est indépendant ; s'il passe après, il pose l'assertion `Main` dans la boucle des modules.
- Référence de non-régression : empreintes FNV-1a 64 bits par bloc de premier niveau de `FrameView` et par image (fichier texte suivi), capturées au prompt 01 sur le code inchangé. Les blocs qui diffèrent entre deux passages identiques (travailleurs d'arrière-plan, horloge réelle) forment une liste fermée masquée, constatée et non supposée.
- Mesure par module déplacée au prompt 07 (budgets) : avant l'interface, il n'y a pas de point unique où chronométrer sans instrumenter chaque appel. Le prompt 01 mesure le `Tick` total et les allocations de `RefreshSamples`. Écart de découpage par rapport à l'ordre de la fiche.
- Budgets par formule, pas au jugé : absolu = 2 × p99 mesuré arrondi aux 5 µs supérieurs (au moins 5 µs) ; relatif = 2 × part moyenne du `Tick`, arrondie au pour cent supérieur.
- `Photo` : mode de la caméra, intégré au module caméra. `Rehearsals` (répétitions des balais et du tableau de bord) : entrées des modules essuie-glaces et tableau de bord ; les commandes de `GameHost.Rehearsals.cs` leur délèguent.
- Écritures directes de `GameHost.Tick` (`BodyAnchors`, `PauseState`, `ResumeCountdown`, `SteeringLockRad`, `Replay`, `TracksideObjectCount`) : écrivain déclaré « hôte » ; `FrameViewBuilder.Fill` : écrivain « constructeur ». Chacun compte comme un écrivain unique.
- Traces de pneus désactivables : `HostOptions.SkidMarks` (vrai par défaut), interne à l'hôte, sans changement du contrat de frontière.
- Interface interne à `RacingGame.Host` (question ouverte de la fiche, réponse par défaut).
- Pré-mortem → couverture : ordre (référence au bit à chaque prompt de migration, revue) ; interface fourre-tout (capacités facultatives, aucune méthode vide obligatoire, vérifié en revue) ; bloc absent (valeur par défaut documentée, scénario « désactivées » relu par le client factice) ; budgets (formule, confirmation au repos) ; registre qui dérive (construit depuis la liste d'enregistrement) ; photo — essai en jeu.
