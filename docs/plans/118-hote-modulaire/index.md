# Chantier « hote-modulaire » — index

Orchestrateur : Haiku, thinking low

Objectif : chaque fonctionnalité de présentation de l'hôte devient un module `IHostFeature` d'une liste unique ordonnée (`HostFeatures.All`), avec un écrivain unique par bloc de `FrameView`, rien de composé quand elle est éteinte, un budget mesuré et une entrée de registre vérifiée ; `FrameView` identique au bit sur une séquence de référence.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 118-hote-modulaire

## Règles communes

- À lancer avant le plan 117 (contrat et données), qui dépend de ce plan et le vérifie à son prompt 01.- Intouchables une fois écrits : `HoteReferenceScenarios.cs`, `testdata/hote-reference.txt` et son masque (prompt 01), `EcrivainUniqueScenarios.cs`, `FonctionnalitesDesactiveesScenarios.cs` ; un écart = `Bloqué (échec : …)`.
- Aucun changement de `FrameView`, de `Host.Contract`, de l'API C, du client Unreal ni du solveur ; 0 octet par `Tick`.
- Validation : exception à `AGENTS.md` ; `RG_ONLY` avec « hôte : vue rejouée identique » à chaque prompt, suite complète, banc et `verify-quick` au dernier.

## Contrats figés

- [contrat-reference.md](contrat-reference.md) : séquence, empreintes par bloc, fichier de référence, masque, mesures initiales.
- [contrat-interface.md](contrat-interface.md) : `IHostFeature`, capacités facultatives, `HostFeatureEntry`, `HostFeatures.All`, pseudo-écrivains.
- [contrat-ecrivains.md](contrat-ecrivains.md) : quatre blocs à écrivain unique, scénario d'écrivain unique, tableau des fonctionnalités éteintes.
- [contrat-registre.md](contrat-registre.md) : budgets par formule, registre, verrou des partiels de `GameHost`.

## Acquis

- Prompt 01 : masque = Ffb (horloge réelle du travailleur FFB) et Scatter (diffère dès l'image 463, cause non élucidée) ; 48 autres champs identiques. Référence : 600 images, Rain + 2 adversaires + oiseaux Normal, ResetAttempt à l'image 300.
- Prompt 01 : Tick moyen ~0,92-0,98 ms, p99 ~10 ms (sous charge), 0,0 octet par Tick ; ControlsService.Update (RefreshSamples) ~7,8 Ko par appel.
- Prompt 01 : réserve préexistante « frontière : champs consommés : écrits par l'hôte » (23 champs jamais écrits), identique sur l'origine ; non corrigée.
- Prompt 02 : modules `Name` = tyres (si déformation), opponents, spray, weather, surface, hud, dashboard, weather-fx, effects, sky, seasons, lamps ; `HostFeatures.All` et `HostFeatures.Build(ctx)` dans `src/RacingGame.Host/Features/HostFeatures.cs`.
- Prompt 02 : `GameHost` garde `_features` et `_resettable` et des références typées via `HostFeatureContext.Get<T>()` ; `SetRainOverride` mémorisé avant Compose ; `CoreWriters` pas encore créé.
- Prompt 02 : 8 échecs préexistants dans « frontière » (champs consommés ×3, client Unreal sans règle, rejeu refusé, équivalences, scène de véhicule Unreal), identiques sur l'origine (git stash).
- Prompt 03 : modules ajoutés dans `All` après `lamps` : effects-textures, particles, verge, scatter, camera (`SuspendedWhen`), photo (provisoire), birds, wake, driver, windscreen ; `GameHost.Feature<T>()` donne les modules typés sans allocation.
- Prompt 03 : `Tick` ne publie plus hors de la boucle des modules, sauf la ligne `DashScreen` de la répétition (prompt 04). Entrées `Registry` provisoires.
- Prompt 04 : `HostFeatures.CoreWriters` = « constructeur » (14 champs : Version, AttemptId, Tick, SimulatedSeconds, Body, Wheels, Dynamics, Dashboard, Stage, Damage, Inputs, Ground, Health, Powertrain) + « hôte » (10 champs : Replay, BodyAnchors, PauseState, ResumeCountdown, SteeringLockRad, TracksideObjectCount, TelemetryPanelVisible, Transmission, GearDiagnostic, Ffb).
- Prompt 04 : `FrameViewBuilder.Fill` n'écrit plus Camera, Wipers, Tyres, WeatherFx ; `camera` est placé avant `weather-fx` ; `wipers` juste avant `windscreen` ; `IFeatureProbe` sert à la vérification.
- Prompt 05 : modules éteignables : `opponents` (aucun adversaire), `spray` (Water null), `seasons` (Saisons coupé), `scatter` (rayon 0), `verge` (style d'herbe ≠ 2), `birds` (densité None) ; traces de pneus via `SkidMarks` faux ; bloc éteint = `default`.
- Prompt 05 : écarts au contrat à contrôler : `weather-fx` reste composé (écrit `HeatHaze01`) ; éteindre `seasons` publie `default` et les feuilles pourraient passer à 0 au lieu de 255 côté Godot (`SeasonLook.Present`), à vérifier en jeu ; gomme et `verge` non couverts par le scénario.
- Prompt 05 : échecs préexistants vérifiés par stash : « Dégâts : mode dans le rejeu v3 », « frontière : champs consommés » ; les autres « frontière » non revérifiés.
- Prompt 06 : `RefreshSamples` passe de ~7,1 Ko à 0 octet par appel (30 appels, 3 périphériques) ; `DetectDeviceChanges` aussi à 0.
- Prompt 08 : 22 entrées de registre ; liste fermée des partiels de `GameHost` = 13 fichiers ; aucun champ de type module (`_tires`, `_weatherPublisher`, `_dashboardPublisher` sont des propriétés `Feature<T>()`). Dérogations Godot : effects-textures, particles, verge, windscreen « sans bloc ».
- Prompt 09 : revue du diff ; correction de `WakePublisher` (`Reset()` vide retiré, `IResettableFeature` supprimé) ; ordre du Tick, `Host.Contract`, `FrameView` et API C inchangés.
- Prompt 09 à confirmer en jeu : `camera` avant `weather-fx` change la pose lue par `weather-fx`, `lamps` et `particles` avec caméras de rejeu actives ; hors référence.
- Prompt 08 : échecs préexistants (stash) : 8 « frontière », « l'hôte calcule : équivalence », « rendu : particules réglées par l'hôte ».
- Prompt 07 : banc « hôte : coût par module » PASS sans AVERT (machine partiellement chargée : autres applications actives, pas au repos strict) ; scatter p99 337 µs, part 0,8 %.
- Prompt 06 : `ControlsService.Update` alloue encore ~7 Ko par appel hors `RefreshSamples` (mappeur de commandes, `Cockpit.Selection`) ; à traiter avant tout budget « 0 octet par Update ». Balayage large (contrat véhicules, Porsche FFB, rejeu/codec, « l'hôte calcule », scène Unreal) non rattaché à la base.
- Prompt 04 : 4 échecs préexistants (« barrières pneus : manifeste et repli », « constantes physiques des pneus », « natif : description du véhicule », « équivalence dégâts ») vérifiés par stash ; l'écrivain unique et la vue rejouée passent.

## Prompts

- [Prompt 01 — Référence de la vue et mesures](prompt-01.md) — Fait
- [Prompt 02 — Interface et migration des publieurs de la liste](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Migration des publieurs hors liste](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Écrivain unique par bloc](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Fonctionnalités éteintes non composées](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — RefreshSamples sans allocation](prompt-06.md) — Fait — dépend de 01
- [Prompt 07 — Budgets par module](prompt-07.md) — Fait — dépend de 05, 06
- [Prompt 08 — Registre et verrous](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Revue du diff](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09 — essai en jeu
