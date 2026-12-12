# Cadrage : affinité de thread vérifiée (et séparation de la présentation)

**Statut** : décidé (C1 : assertions en Debug ; séparation de `Presentation/` abandonnée)
**Date** : 2026-12-12

Fiche C d'un ensemble de trois, indépendante de A (`cadrage-hote-modulaire.md`) et B (`cadrage-contrat-et-donnees.md`). Peut se faire après A pour poser les assertions sur les modules définitifs.

## Symptôme

Prévention. La règle « un seul écrivain par état partagé » et « API Godot seulement sur le thread principal » n'est garantie que par des commentaires. Plus de fonctionnalités (publieurs, travailleurs des adversaires, lien, FFB) multiplient les points où une méthode du thread principal peut être appelée depuis la simulation, ou l'inverse, sans que rien ne le signale.

## Réussi si

- Scénario / mesure :
  - Assertions d'affinité (principal, simulation, FFB, DirectInput, DSP) aux points d'entrée de chaque thread et des modules de l'hôte ; actives en Debug et dans la suite headless, absentes en Release (aucun coût dans `Step` ni dans le `Tick` publié, empreinte inchangée).
  - Un scénario « threads : affinité » appelle volontairement un point d'entrée depuis le mauvais thread et attend l'échec.
  - La suite headless complète passe avec les assertions actives.
- Essai en jeu : partie en Debug sans assertion déclenchée (rejeu, pause, launcher lié, FFB branché).

## Priorité et hors périmètre

Priorité : refonte d'abord. Hors périmètre : client Unreal, solveur (aucun appel dans le pas : les assertions sont à l'entrée du thread, pas dans `Step`), analyseur de compilation (`RG2012`, option C2 écartée), séparation de `RacingGame.Physics/Presentation` et `Dashboard` en projet (point 8 abandonné, voir options).

## Contraintes dures

Aucune allocation ni coût en Release ; 0 octet par pas et par `Tick` conservé ; fréquences temps réel intactes (banc si la boucle est touchée). Code de diagnostic conforme à `docs/regles-agents.md` (« Sorties de diagnostic »).

## État existant

- Aucun attribut ni assertion d'affinité ; commentaires dans `GameHost.Link`, `GameHost.Recording`, `Presentation/IFramePublisher`, `Session/Replay/ReplayRecorder`, `Session/OpponentWorkers`, `Controls/DeviceSampleBank`.
- Threads : principal (`GameHost.Tick`, `ControlsHost`), simulation (`RealtimePhysicsLoop` → `PhysicsSession`), travailleurs des adversaires (`OpponentWorkers`), lien (`LinkEndpoint`, file `ConcurrentQueue` vidée dans `GameHost.Tick`), FFB (`ForceFeedbackRuntime`), DirectInput (`DirectInputWheelService`, découverte), DSP FMOD.
- Scénario existant lié : `RealtimeAllocationScenarios.SimulationThread`.
- Analyseurs (`src/RacingGame.Analyzers`, un par fichier) : `ContractLogicAnalyzer` (`RG1005`), `DeterminismAnalyzer` (`RG2009`), `NativeParityAnalyzer` (`RG1003`, `RG1004`), `PhysicsDirectionAnalyzer` (`RG2003` solveur → présentation, `RG2004` présentation → solveur), `SimpleRulesAnalyzer`, `SourceTextAnalyzer` (`RG2001`, `RG2002`, `RG2005` à `RG2008`, `RG2010`, `RG2011`).
- `Physics/Presentation` (7 fichiers : `TireDeformationVisualizer`, `TireHudProfile`, `VehicleBodyMotion`, `WiperSystem`, `WiperDynamics`, `HoodMountDynamics`, `KeychainPendulumSettings`) et `Physics/Dashboard` (6 fichiers) : utilisés par `Host`, `Session`, `Controls` ; direction verrouillée par `RG2003` et `RG2004`, testés par `GardeFousScenarios.Physique`.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| **C1 assertions en Debug** | Tous ; détection à l'exécution dans la suite headless | 2-3, Sonnet | Chemins non couverts par la suite non vérifiés | Non |
| C2 attributs et analyseur `RG2012` (comme `@MainThread` / `@WorkerThread` d'Android) | Détection au build | 4-5, Sonnet | Faux positifs (délégués, `TripleBuffer`, files SPSC) | Non, écartée (coût et bruit) |
| Point 8 : projet `RacingGame.Physics.Presentation` | Direction vérifiée par le graphe au lieu de l'analyseur | 2-3 | Garantie déjà donnée par `RG2003`/`RG2004` | Abandonné (gain nul) |

## Option retenue et pourquoi

C1. Coût faible, aucun coût en Release, et la suite headless exerce déjà la plupart des chemins (rejeu, pause, lien, adversaires). Une identité de thread par rôle est enregistrée au démarrage de chaque thread ; les points d'entrée l'affirment. Ordre : utilitaire d'affinité et scénario négatif ; assertions aux entrées (hôte et modules de la fiche A, session, FFB, DirectInput, lien) ; doc (« Règles de threads ») et finalisation.

## Mesures préalables

Aucune : le problème est préventif. Vérifier au premier prompt que la suite headless exerce chaque thread nommé (sinon le noter comme limite).

## Pré-mortem : causes et contre-mesures

- Assertions jamais déclenchées parce que la suite ne passe pas par le mauvais chemin → scénario négatif obligatoire par rôle de thread.
- Assertions laissées en Release par erreur, coût dans le `Tick` → méthodes conditionnelles (`Conditional("DEBUG")`) ; contrôle d'allocations et banc inchangés.
- Le DSP FMOD et DirectInput ne tournent pas en headless → assertions posées, couverture déclarée comme limite ; — essai en jeu en Debug avec FFB et FMOD.
- Travailleurs des adversaires : un même code tourne sur simulation et travailleurs → rôle « simulation ou travailleur » explicite plutôt qu'un thread unique.

## Questions ouvertes

- Faut-il, après C1, revenir à un analyseur ciblé sur la seule API Godot ? À décider sur constat.
