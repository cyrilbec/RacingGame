# Chantier « découplage du client Godot » — plan par lots

Plan d'exécution destiné à des sous-agents peu coûteux. Chaque lot est un prompt autonome : l'orchestrateur copie la section du lot (avec « Règles communes » et « Contrats figés ») dans le prompt de l'agent.

## Objectif

Réduire `RacingGame.Client` à l'affichage et au raccordement Godot, pour que tout ce qui n'est pas du rendu soit testable en headless et réutilisable par un autre client (migration éventuelle vers un autre moteur). Aucune abstraction générique du moteur : on déplace de la logique, on n'enveloppe pas Godot.

1. **Périphériques et retour de force hors du client** : la pile DirectInput et `ForceFeedbackRuntime`, déjà sans Godot, passent dans un nouveau projet `RacingGame.Controls.DirectInput`.
2. **Calculs de présentation dans le cœur** : `VehicleBodyMotion` (sans Godot) rejoint `RacingGame.Physics/Presentation/`, à côté de `WiperDynamics`, `DriverBodyDynamics`, etc.
3. **Composition de session sans moteur** : le choix du solveur, de la source de commandes (rejeu, source injectée, `ConfiguredDriver`), le point de départ et la construction de `PhysicsSession`, aujourd'hui dans `RacingGameRoot._Ready`, passent dans `RacingGame.Session`. Le client et le headless utilisent le même chemin.
4. **Frontière documentée** : ce qu'un autre client doit fournir et consommer, et les couplages Godot restants.

**Comportement strictement inchangé** : aucune modification de physique, de FFB, d'audio, d'UI ni de format de fichier. Toutes les assertions existantes restent vertes sans ajustement de seuil.

Hors périmètre : interfaces enveloppant des nœuds, matériaux, caméras ou l'UI Godot ; NativeAOT / interface C ; refonte des menus ; `VehiclePackageLoader`, `StagePackage` visuel, écrans de tableau de bord et HUD (ils restent dans le client et sont listés comme couplages restants).

## Vagues et modèles

| Vague | Lot | Modèle | Dépend de | Parallélisable avec |
|---|---|---|---|---|
| 1 | L1 Projet `RacingGame.Controls.DirectInput` | haiku | — | L2, L3 |
| 1 | L2 `VehicleBodyMotion` dans `Physics/Presentation` | haiku | — | L1, L3 |
| 1 | L3 Composition de session dans `RacingGame.Session` | sonnet | — | L1, L2 |
| 2 | L4 Frontière documentée et validation complète | haiku | L1, L2, L3 | — |

Orchestration :
- Branche de travail `feature/decouplage-client`, créée depuis `main` une fois la branche courante fusionnée (décision de l'utilisateur).
- Les lots de la vague 1 tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur les fusionne dans `feature/decouplage-client` avant L4. Conflits attendus : `RacingGame.sln`, `RacingGame.Physics.Headless.csproj`, enregistrement des scénarios dans `Program.cs`, sections de `docs/ARCHITECTURE.md` et `using` de `RacingGameRoot.cs`. Les résoudre en gardant les deux côtés.
- Un seul `dotnet build` / Godot à la fois par worktree ; validation Godot complète une seule fois, dans L4.

## Règles communes (à inclure dans chaque prompt)

- Lire `CLAUDE.md` et `AGENTS.md` à la racine : ils font foi (périmètre de lecture, économie de tokens, documentation obligatoire, validation).
- Ne pas parcourir le dépôt : partir des fichiers cités dans le lot, chercher avec grep avant d'ouvrir, lire par plages.
- **Refactorisation à comportement constant** : déplacer le code tel quel (`git mv` pour garder l'historique), ne changer que l'espace de noms, la visibilité et les `using`. Pas de renommage ni de « nettoyage » opportuniste. Ne modifier aucune assertion ni aucun seuil existant.
- Visibilité : passer en `public` uniquement ce que le client ou le headless utilisent ; le reste reste `internal`. Pas d'`InternalsVisibleTo` vers le client.
- Itérer avec `./tools/verify.ps1 -HeadlessOnly` en filtrant la sortie (`| Select-String 'error|FAIL|PASS'`). Le client doit compiler : `dotnet build src/RacingGame.Client -v q`. Ne pas lancer Godot sauf dans L4.
- Nouveaux scénarios headless : dans un nouveau fichier `*Scenarios.cs` du lot, enregistrés par un appel `Run` avec un libellé `PASS`/`FAIL` explicite et inscrits au catalogue `src/RacingGame.Physics.Headless/README.md` (procédure : `docs/CONTRIBUTING.md`, section « Ajouter un scénario headless »).
- Documentation mise à jour par sections ciblées dans le même lot : corriger tous les liens vers les anciens chemins (`grep -rn "<NomDuFichier>" docs src --include=*.md`).
- Commit en fin de lot sur la branche du worktree, chemins explicites, message en français.
- Compte rendu final en moins de 15 lignes : fichiers déplacés ou modifiés, scénarios ajoutés, contrôles exécutés et résultats, points ouverts. Pas de code recopié.

## Contrats figés

Ces noms permettent aux lots parallèles de compiler indépendamment et à L4 de les documenter. Un lot peut ajouter des membres, pas renommer ni changer ceux-ci.

- **L1** : projet `src/RacingGame.Controls.DirectInput/RacingGame.Controls.DirectInput.csproj`, espace de noms `RacingGame.Controls.DirectInput`. Types publics au minimum : `ForceFeedbackRuntime` (constructeur et membres actuels inchangés), `DirectInputWheelService`, `UnavailableForceFeedbackOutput` si le client l'utilise.
- **L2** : `RacingGame.Physics.Presentation.VehicleBodyMotion`, public, API actuelle inchangée.
- **L3** : dans `src/RacingGame.Session/Hosting/` :

```csharp
namespace RacingGame.Session.Hosting;

public sealed record SessionCompositionRequest(
    VehicleConfiguration Configuration,
    VehicleSpecs Specs,
    StageSetup Stage,
    SimulationRate Rate,
    ReplayFile? Replay = null,                                   // rejeu : départ et commandes du fichier
    IDriverCommandSource? DriverOverride = null,                 // équivalent de RacingGameRoot.DriverCommandSource
    Func<SimulationSetup, IVehicleSimulation>? SimulationFactory = null,
    float? CabinVibrationHighPassHz = null);

public sealed record ComposedSession(
    PhysicsSession Session,
    IVehicleSimulation Solver,
    VehicleSpawn Spawn,
    float StaticSagMeters,
    ConfiguredDriver? Driver,                                    // null en rejeu ou avec DriverOverride
    ReplaySource? ReplaySource);

public static class SessionComposer
{
    public static ComposedSession Compose(SessionCompositionRequest request);
}
```

Les types `ReplayFile`, `SimulationRate`, etc. sont ceux qui existent déjà ; si l'un porte un autre nom, L3 utilise le nom existant et le signale dans son compte rendu.

## L1 — Projet `RacingGame.Controls.DirectInput` (haiku)

Fichiers à déplacer depuis `src/RacingGame.Client/Gameplay/` (aucun n'utilise Godot) :
`DirectInputDevices.cs`, `DirectInputDevices.ForceFeedback.cs`, `DirectInputWheelService.cs`, `WindowsWheelPlatform.cs`, `ForceFeedbackRuntime.cs` (avec `UnavailableForceFeedbackOutput`).

1. Créer le projet : `net10.0`, `LangVersion 14.0`, `Nullable`/`ImplicitUsings` comme les autres projets, `AllowUnsafeBlocks` si nécessaire, références `RacingGame.Controls`, `RacingGame.ForceFeedback`, `RacingGame.Session`. L'ajouter à `RacingGame.sln`.
2. `git mv` des fichiers, nouvel espace de noms, visibilité selon les règles communes et les contrats figés.
3. Référencer le projet depuis `RacingGame.Client` et `RacingGame.Physics.Headless` ; corriger les `using` côté client (`ControlsHost.cs`, `ForceFeedbackPanel.cs`, `ControlsScreen.*.cs` et tout autre appelant trouvé par grep).
4. Scénario headless minimal `DirectInputRuntimeScenarios.cs` : `ForceFeedbackRuntime` construit avec `native: false` (sans fenêtre ni périphérique) démarre son travailleur simulé à la cadence demandée, publie un statut et se libère proprement (`Dispose` sans exception ni thread restant). Si le runtime ne peut pas être alimenté sans Godot, s'en tenir à ce cycle de vie et le signaler.
5. Doc : `README.md` du nouveau projet (rôle, dépendances, spécifique Windows) ; `docs/ARCHITECTURE.md` (tableau « Modules », diagramme mermaid, tableau « Threads ») ; `docs/force-feedback.md` et `src/RacingGame.Controls/README.md` si les chemins y figurent.

## L2 — `VehicleBodyMotion` dans `Physics/Presentation` (haiku)

1. `git mv src/RacingGame.Client/Vehicle/VehicleBodyMotion.cs src/RacingGame.Physics/Presentation/`, espace de noms `RacingGame.Physics.Presentation`, classe `public`.
2. Corriger les appelants : `Vehicle/IVehicleVisualExtension.cs` (`VehiclePresentContext`), `Vehicle/VehicleView.cs`, et tout autre trouvé par grep.
3. Scénario headless `VehicleBodyMotionScenarios.cs` qui fige le comportement actuel : lire la classe, choisir une ou deux propriétés observables (par exemple convergence au repos, réponse bornée à une accélération constante) et les vérifier avec des tolérances liées à ce comportement.
4. Doc : `src/RacingGame.Physics/README.md` (section présentation), `src/RacingGame.Client/vehicles/README.md` si la classe y est citée.

## L3 — Composition de session dans `RacingGame.Session` (sonnet)

Source : `src/RacingGame.Client/RacingGameRoot.cs`, `_Ready` (lignes ~117-164) : spawn via `StageSetup.GetSpawn`, remplacement par le spawn du rejeu, `SimulationSetup`, solveur (fabrique ou `VehicleSimulator`), `ReplaySource` / `DriverCommandSource` / `ConfiguredDriver`, `PhysicsSession`, `ConfigureCabinVibration`.

1. Créer `SessionComposer` selon le contrat figé. Il lève une exception explicite si la fabrique rend `null` (message actuel conservé). Il ne journalise pas : le client garde ses `GD.Print`/`GD.PushError`.
2. Remplacer le bloc correspondant de `RacingGameRoot._Ready` par un appel à `SessionComposer.Compose`. Ordre d'exécution, gestion d'erreur (libération de `car` et du visuel de la piste, `Quit(1)`), audio, wipers, caméra, HUD et `PhysicsRunner` restent dans le client, inchangés.
3. Si des scénarios headless assemblent déjà une session de la même façon (grep `new PhysicsSession(` dans `RacingGame.Physics.Headless`), ne pas les réécrire ; ajouter seulement `SessionCompositionScenarios.cs` :
   - sans rejeu ni source injectée : `Driver` non nul, spawn identique à `StageSetup.GetSpawn` ;
   - avec une source injectée : elle est utilisée, `Driver` est `null` ;
   - avec un fichier de rejeu existant (réutiliser ce que fait `StageReplayScenarios.cs`) : spawn du fichier, et le premier pas reproduit la publication enregistrée ;
   - fabrique qui rend `null` : exception attendue.
4. Doc : `docs/ARCHITECTURE.md` (« Brancher un autre solveur », « Rejouer des commandes » : mentionner `SessionComposer`), `src/RacingGame.Session/README.md` s'il existe.

## L4 — Frontière documentée et validation complète (haiku, après fusion de la vague 1)

1. `docs/ARCHITECTURE.md`, nouvelle section « Écrire un autre client » (courte, liens vers les contrats) :
   - **entrées** : `IDriverCommandSource` / `IControlBackend`, `RacingGame.Controls.DirectInput` (Windows) ;
   - **composition** : `SessionComposer`, `RealtimePhysicsLoop` ;
   - **sorties** : `PublishedStep`, `VehicleFrame`, `VehicleRenderSnapshot`, interpolation, calculs de `Physics/Presentation`, contrats `RacingGame.Audio`, `IForceFeedbackOutput` ;
   - **repères** : ISO 8855 côté cœur, conversion seulement à la frontière (`CoordinateConverter` pour Godot).
2. Mettre à jour « Couplages à surveiller » avec ce qui reste lié à Godot : `RacingGameRoot` (assemblage des vues, audio FMOD, caméra/écouteur), `VehiclePackageLoader` (`.tscn`), visuel de la piste, écrans de tableau de bord, HUD, menus, shaders (`TireDeformation`, `AcMultilayer`, `TerrainSurface`).
3. Validation complète selon `CLAUDE.md` (commande `cmd /c ... verify.ps1 -GodotPath ...`), puis filtrer le journal sur `FAIL|error`. En cas d'échec : vérifier s'il est préexistant (`git stash` ou `main`), sinon rendre compte sans corriger.
4. Vérifier que les docs citées dans les lots ont été modifiées (`git diff --stat main`) et qu'aucun lien ne pointe vers un ancien chemin.
5. Compte rendu : résultats, échecs, et **essais en jeu restants** : volant Moza détecté, retour de force actif et cadence affichée dans le panneau FFB inchangée, rejeu lancé depuis le menu, mouvements de caisse identiques.
