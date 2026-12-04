# Chantier « Unreal lancé par le launcher » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Troisième des quatre plans issus du découpage du plan 25 (revue du 2026-12-04) : 25 (hôte et launcher), 43 (pause dans le launcher), **44** (ce plan), 45 (rangement). Il reprend la partie Unreal de l'ancien plan 25. Les changements 1 et 2 de la revue l'ont réduit : pause, lien, verrou et requête sont écrits une fois dans `Host` ; il ne reste qu'à les exposer par l'API C et à brancher le client.

## Fiche de cadrage

- **Symptôme** : le client Unreal démarre toujours la même voiture sur le même circuit (`DefaultGame.ini`), avec ses propres réglages (`Saved/RacingHost`), sans pause ni sortie propre ; sur un clavier AZERTY ses touches ne sont pas celles de Godot.
- **Réussi si** : (1) scénarios « natif : » et « options : moteur Unreal » verts, tests Unreal verts ; (2) en jeu : depuis le launcher, moteur Unreal, Porsche 911 GT3 Cup, Imola : la partie démarre avec le volant déjà lié et calibré (commandes copiées de Godot), les mêmes touches physiques qu'avec Godot, Échap ouvre le launcher, « Reprendre » rend la main, Maj+Échap quitte ; Godot et Unreal lancés en même temps, chacun sur son dossier.
- **Priorité** : parité de comportement avec Godot avant richesse de l'affichage Unreal.
- **Hors périmètre** : rendu Unreal (matériaux, météo, HUD complet), import d'autres contenus, Unity, paquet Unreal distribuable.

## Décisions

- **API C version 2, cassante** : un seul client (Unreal) ; `struct_size` et `RG_API_VERSION` refusent un client d'une autre version. Champs nouveaux en fin de structure ; `reserved0` devient `owns_user_data`.
- **`rg_session_resolve` sans hôte** : Unreal doit connaître le circuit avant d'ouvrir la carte, donc avant de créer l'hôte. Écarté : créer l'hôte, lire le circuit, le détruire et changer de carte (volant et verrou pris deux fois).
- **Clavier par position physique** : codes de balayage dans `rg_win_keys.h`. La décision du plan 25 (« le moteur transmet ») est tenue : le client lit le clavier pour l'hôte, sans donner de sens aux touches.
- **Dossier de réglages propre à Unreal**, amorcé par les commandes de Godot (décision de l'utilisateur, 2026-12-04) : les deux clients tournent en même temps (mémoire « Godot et Unreal simultanés »).
- **Contenu non importé** : message à l'écran, pas d'import automatique. Le launcher propose tout le catalogue même si Unreal ne l'a pas importé.

## Faits établis

- `NativeHost.Create` (~22-59) : `user_data_dir` NULL → dossier de Godot aujourd'hui ; le client Unreal passe `Saved/RacingHost` (`RacingHostSubsystem.cpp` ~62).
- `rg_host_options` actuel : 88 octets ; 104 avec deux pointeurs de plus.
- `RacingKeyboard.cpp` : `GetAsyncKeyState` sur `rg_win_key_table` (codes virtuels), une fois par `Tick` du pawn (`RacingCarPawn.cpp` ~376) ; focus par Slate (~146).
- `ARacingGameMode::StartPlay` (~62-73) crée l'hôte après le chargement de la carte ; carte par défaut `/Game/Maps/Imola` (`DefaultEngine.ini` ~2-3) ; `import_content.py` (`build_map` ~91-93) nomme la carte.
- `TickHost` (~120-124) journalise les événements sans les traiter ; `ARacingHud` n'affiche que la vitesse.
- `rg_frame_view.h` ne porte aucune constante d'énumération : le client compare à des nombres.
- Unreal 5.8 présent sous `%USERPROFILE%\Epic Games\UE_5.8` (2026-12-04).

## Pré-mortem

- Unreal ralentit ou cesse de tiquer en arrière-plan : `resume` jamais lu → essai du prompt 05 ; réglage `bThrottleCPUWhenNotForeground` à couper si besoin.
- `MapVirtualKeyW` rend 0 pour une touche étendue → références du scénario « natif : constantes », essai au clavier AZERTY (prompt 05).
- Volant pris par Godot quand Unreal démarre (les deux en même temps) : comportement de DirectInput exclusif, celui qui a le premier plan tient le volant → finalisation.
- Circuit ou véhicule non importé choisi dans le launcher → message à l'écran, prompt 04.

## Suite

- Launcher : griser le contenu non importé pour le moteur choisi.
- Paquet Unreal distribuable (exécutable au lieu de `UnrealEditor.exe -game`), avec le plan 45.
