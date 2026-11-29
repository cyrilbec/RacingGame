# Prompt 13 — Règles d'architecture de la frontière

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md).

- Objectif et périmètre : ajouter à `ArchitectureScenarios` trois vérifications, puis les décrire dans `docs/ARCHITECTURE.md`.
  1. **Client sans composition** : aucun fichier `.cs` de `src/RacingGame.Client` ne contient `SessionComposer`, `RealtimePhysicsLoop`, `StagePackage.Read`, `VehicleConfigLoader` ni `new AudioRuntime`. Recherche textuelle, sur le modèle de `VerifyCoordinateConversions` (~153). Message : `"<fichier> : composition hors de RacingGame.Host (<terme>)"`.
  2. **`ConfigFile`** seulement dans `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs`.
  3. **AOT** : vérification `.csproj` du contrat.
- `docs/ARCHITECTURE.md` :
  - « Règles », « Cœur et client » : une ligne par vérification, avec « (vérifié) ».
  - « Flux d'une commande » : insérer `GameHost.Tick` → `FrameView`.
  - « Points d'extension », « Autre client » : réécrire. Un client fournit `HostOptions` (`IContentStore`, dossier utilisateur, `EngineCoordinates`, fenêtre, fabriques audio et commandes), appelle `GameHost.Start`/`Tick`/`SendAction`/`Dispose` et applique `FrameView` et `HostBuffers`.
  - « Couplages à surveiller » : retirer ce qui n'est plus vrai (assemblage par `RacingGameRoot`).
  - Remplacer la règle « Conversion seulement à la frontière : `CoordinateConverter` … » par `EngineCoordinates` (préréglages Godot, Unreal, Unity).
- Fichiers de départ : `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`Verify` ~45, `VerifyCoordinateConversions` ~153, `VerifyProjects` ~58) ; `docs/ARCHITECTURE.md` (sections citées).
- Scénarios d'itération : `RG_ONLY=architecture` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert. Contrôle à faire puis à annuler : ajouter temporairement `SessionComposer` dans un commentaire d'un fichier client doit faire échouer le scénario ; retirer cet ajout avant le commit.
