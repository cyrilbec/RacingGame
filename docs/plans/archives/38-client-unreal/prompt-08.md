# Prompt 08 — Hôte dans Unreal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-unreal.md](contrat-unreal.md), [contrat-api-c.md](contrat-api-c.md).

- Objectif : `URacingHostSettings`, `FRacingHostApi`, `URacingHostSubsystem`, `ARacingGameMode` (création et démarrage de l'hôte, sans voiture visible). Script `tools/unreal/test.ps1` et test `RacingGame.Host.Lifecycle`.
- Fichiers de départ :
  - `src/RacingGame.Unreal/` (prompt 07 : `RacingGame.Build.cs`, `Config/DefaultGame.ini`, `README.md`) ;
  - `src/RacingGame.Host.Native/include/rg_host.h`, `rg_keys.h`, `rg_frame_view.h` ; `tools/native/bench/rg_win_keys.h` et `rg_bench.cpp` (prompt 06 : chargement des exports et boucle à imiter) ;
  - `tools/native/publish-host.ps1` (la DLL doit exister : la publier si `artifacts/native/bin` est vide).
- `FRacingHostApi` : résout le chemin de la DLL relativement au `.uproject` (`FPaths::ProjectDir()`). Il appelle `SetDllDirectory` sur son dossier avant `LoadLibrary`, pour que les DLL FMOD voisines soient trouvées. Échec : `UE_LOG` Error avec le chemin, et la partie continue sans hôte (pas de plantage).
- Journal de l'hôte : le rappel `log` peut venir d'un autre thread. Il pousse dans une file protégée, vidée sur le thread du jeu à chaque tick, où se fait le `UE_LOG`.
- Arrêt : `DestroyHost` dans `EndPlay` du mode de jeu et dans `Deinitialize`, une seule fois.
- `ARacingGameMode` : options `engine = 1`, `audio = 1` (0 si `FApp::CanEverRender()` est faux), `content_root` et identifiants depuis `URacingHostSettings`.
- Scénarios d'itération : aucun ; boucle : `build.ps1`, puis `test.ps1` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie :
  - `RacingGame.Host.Lifecycle` en « Success » ;
  - lancement `UnrealEditor.exe <uproject> -game -log` pendant 20 s par l'agent : le journal montre la création, le démarrage et des ticks, sans erreur, et la fermeture propre (tuer le processus après 20 s si besoin, et le noter).
- Acquis à proposer : nom des scripts ; durée de construction ; journal de démarrage résumé en une ligne.
