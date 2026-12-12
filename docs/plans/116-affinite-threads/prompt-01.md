# Prompt 01 — Utilitaire d'affinité, symbole et scénario de base

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-affinite.md](contrat-affinite.md), [contrat-points.md](contrat-points.md).

- Objectif et périmètre : symbole `RG_THREAD_CHECKS` et propriété `RgShippingBuild` selon le contrat ; `ThreadAffinity`, `ThreadRole`, `ThreadAffinityException` ; scénario « threads : affinité » avec les cas 1 et 2 seulement. Aucun point d'entrée n'est encore modifié.
- Fichiers de départ : `src/Directory.Build.props` ; `tools/native/publish-host.ps1` (appel `dotnet publish`) ; `src/RacingGame.Session/Threading/` (à créer) ; `src/RacingGame.Physics.Headless/Program.cs` (ligne `Run("architecture : dépendances des projets", ArchitectureScenarios.Verify);` comme modèle d'enregistrement) ; `src/determinisme-adaptateurs.txt` si `RG2009` se déclenche.
- Inventaire (sans code) : par grep dans `src/RacingGame.Physics.Headless/`, dire quels threads réels la suite démarre (`RealtimePhysicsLoop.Start`, `OpponentWorkers`, `new ForceFeedbackRuntime`, `BackgroundWorker`, `new DirectInputWheelService`, `FmodCoreAudioBackend`) ; les rôles jamais exercés sont des limites à reporter.
- Vérifier que `dotnet build src/RacingGame.Session -c Release -p:RgShippingBuild=true` compile sans le symbole (par exemple `ChecksEnabled` faux via un `#if` lu dans le code, sans scénario de plus).
- Scénarios d'itération : `RG_ONLY=threads : affinité|architecture|garde-fous`. Pas de suite complète.
- Critère de sortie : build sans avertissement ; cas 1-2 verts. Acquis : chemin du fichier, rôles non exercés en headless, ligne ajoutée à `determinisme-adaptateurs.txt` ou « aucune ».
