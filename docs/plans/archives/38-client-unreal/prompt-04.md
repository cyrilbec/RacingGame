# Prompt 04 — En-tête généré et empreinte du solveur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-entete.md](contrat-entete.md).

- Objectif : `rg_frame_view.h` généré et vérifié à jour ; `HostDiagnostics.SolverHash` et l'export `rg_diag_solver_hash`.
- Fichiers de départ :
  - `src/RacingGame.Host/FrameView*.cs` (structs `Pack = 4`, `InlineArray`), `src/RacingGame.Host/HostEvents.cs` (`HostEvent`, `Utf8Text64`) ;
  - `src/RacingGame.Physics.Headless/HeadlessOptions.cs` (options de ligne de commande, imiter `--update-fingerprints`) et `Program.cs` ;
  - `src/RacingGame.Session/Hosting/SessionComposer.cs` (`Compose` l.29), `src/RacingGame.Session/PhysicsSession.cs` (`Advance` l.300), `src/RacingGame.Session/IDriverCommandSource.cs` ;
  - `src/RacingGame.Host/GameHost.Compose.cs` (~l.21-100 : requête de composition à imiter) ;
  - `src/RacingGame.Host.Native/include/rg_host.h` (prompt 02 : remplacer les déclarations provisoires par `#include "rg_frame_view.h"`).
- `HostDiagnostics` est public dans `RacingGame.Host` : sa signature ne doit exposer aucun type de `Physics` ni de `Session` (scénario « frontière : surface de l'hôte »).
- Scénarios (`NativeHostScenarios.cs`) : « natif : en-tête à jour » et « natif : empreinte du solveur », tels que décrits au contrat. Lancer d'abord `--write-native-header`, versionner le fichier, puis le scénario doit passer.
- `src/RacingGame.Host/README.md`, « Ajouter un champ à FrameView » : ajouter l'étape `--write-native-header` (une ligne).
- Scénarios d'itération : `RG_ONLY="natif :|frontière : surface|architecture"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : en-tête compilable en C (vérification manuelle par lecture : aucun type C# inconnu, tous les `static_assert` présents) ; deux scénarios verts ; empreinte du solveur notée.
- Acquis à proposer : `sizeof(rg_frame_view)` ; nom des champs de pose de caisse, de roues, de caméra et de vitesse dans `rg_frame_view.h` ; empreinte à 20 000 pas.
