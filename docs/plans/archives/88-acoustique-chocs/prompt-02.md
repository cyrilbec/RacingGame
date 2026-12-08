# Prompt 02 — Détecteur de chocs de carrosserie et de frottement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-evenements.md](contrat-evenements.md), [contrat-detecteur-carrosserie.md](contrat-detecteur-carrosserie.md).

- Objectif : remplacer l'émission d'`Impact` à chaque pas par `ChassisImpactDetector` (un événement par choc, frottement continu séparé), avec les types de `contrat-evenements.md`.
- Fichiers de départ : `src/RacingGame.Session/PhysicsSession.cs` (types l.10-11 ; émission ~l.398-400 ; `ReadPlayerFrame` ~l.433 ; `ImpactForce` ~l.444 **à garder intacte**, testée par « Dégâts : … force audio ») ; `PublishedStep` (même fichier ou voisin, construit ~l.424) ; `src/RacingGame.Physics/Contracts/PhysicsTelemetry.cs` (l.19-21) ; `src/RacingGame.Physics/Contracts/DamageSpecs.cs` (`DamageZone` l.9) ; `src/RacingGame.Audio/AudioContracts.cs` (l.9-40) et `AudioRuntime.cs` (`Update` ~l.55-67, `Map` ~l.74-98).
- Nouveau fichier `src/RacingGame.Session/ChassisImpactDetector.cs`. État dans des champs, aucune collection allouée après construction. Reset dans le chemin de remise à zéro de tentative déjà suivi par `_lastGear` et `_skidEmitter`.
- `AudioRuntime` recopie `Detail` dans `AudioDiscreteEvent` et `Scrape` dans `AudioVehicleState` (le son vient au prompt 06).
- Aucun changement dans `RacingGame.Physics`. Banc non lancé ici (prompt 12).
- Scénarios : `ChassisImpactScenarios.cs`, `Run("chocs de carrosserie : fenêtre, réfractaire, frottement, zones, 400 et 1000 Hz, allocations", …)` dans `Program.cs` près de ~l.498 ; les 8 cas du contrat en appelant le détecteur avec des entrées synthétiques, plus, si un scénario existant fait toucher un mur (grep `ChassisContactCount` dans `src/RacingGame.Physics.Headless`), un contrôle de bout en bout sur sa session : au plus 3 Impacts sur 2 s de contact. Sinon, le noter dans les Acquis sans en créer.
- Itération : `RG_ONLY=chocs de carrosserie|conditionnement audio|FMOD Studio|Dégâts`.
- Critère de sortie : scénarios verts ; empreintes physiques existantes inchangées (même `RG_ONLY` complété de `rg-only-from-diff.ps1`).
