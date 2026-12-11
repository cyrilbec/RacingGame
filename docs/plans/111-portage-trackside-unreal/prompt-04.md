# Prompt 04 — Consommation par le client Unreal

Modèle : Haiku, thinking medium (lecture d'export et plomberie C++ guidée).

Contrats à lire : [contrat-trackside.md](contrat-trackside.md).

- Objectif : le client Unreal appelle `rg_host_trackside_bindings` et garde la table en mémoire ; il l'expose au HUD de débogage (lecture seule). Le rendu des objets n'est pas dans ce prompt.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostApi.cpp:51,107` (lecture et contrôle de taille) ; `RacingHostSubsystem.cpp` (où la table est tenue) ; `RacingViewReadout.cpp` (affichage de débogage existant, à n'utiliser que pour un compteur de liaisons).
- Déclarer la struct C++ d'après le contrat ; lire la table à chaque frame ou à la session, selon le modèle de l'export `rg_host_trackside_objects` côté adaptateur ; ne rien allouer par frame.
- `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests/RoadApiTest.cpp:13` : 23 → 25.
- Fin du prompt : compiler avec `./tools/unreal/build.ps1` (une seule build Unreal à la fois).
- Scénarios d'itération : `RG_ONLY=champs consommés (Unreal)` (doit passer) ; le contrôle d'appel de l'export est traité au prompt 05.
- Critère de sortie : build Unreal vert, le client appelle `rg_host_trackside_bindings`. Commit `feat(plan 111): consommation de la table de liaison côté Unreal`.
