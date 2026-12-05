# Chantier « unreal-rejeux-hors-ligne » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Suite du plan 46 (« Suite », point 7), écrit le 2026-12-04 avec les plans 49 à 55, sans nouveau cadrage (rendu d'abord, texte seul).

## Fiche de cadrage

- **Symptôme** : un rejeu ne se regarde qu'en temps réel, à la qualité du préréglage, sans plan de caméra ; impossible d'en tirer une vidéo propre ou des images de qualité cinéma.
- **Réussi si** : `tools/unreal/render-replay.ps1 -Replay <fichier>` produit une séquence d'images à 60 i/s (et une vidéo si ffmpeg est présent), en qualité « cinéma » (Lumen poussé) ou « path tracer », avec caméras TV, poursuite et embarquée ; deux rendus du même rejeu donnent les mêmes poses de voiture. Essai : rejeu d'un tour d'Imola, vidéo regardée de bout en bout.
- **Priorité** : rendu d'abord ; le temps de calcul n'est pas une contrainte.
- **Hors périmètre** : Movie Render Queue (séquences de niveau à créer, non textuelles), montage, son.

## Faits établis (2026-12-04)

- Rejeu : `HostOptions.ReplayPath` (`src/RacingGame.Host/HostOptions.cs` l.56), chargé par `GameHost.cs` l.122 ; `rg_host_options.replay_path` (`rg_host.h` l.66) ; format `ReplayFile` (commandes indexées par pas, `docs/replay.md`) ; contrôle `ReplayDirector.cs` (pause, vitesse 0,05 à 8 via `RealtimePhysicsLoop.TimeScale`) ; aucun saut. `rg_replay_view` (actif, pause, fini, `latest_tick`, `simulation_seconds`).
- La simulation tourne sur la boucle temps réel `RealtimePhysicsLoop` (lots temps réel, l.199-209) : on ne sait pas si `rg_host_tick(real_dt)` avance la simulation de façon déterministe quand le rendu d'une image prend plusieurs secondes. **Inconnue décisive**, levée par le prompt 01.
- Godot n'a pas de caméras de rejeu.
- Unreal 5.8 installé : Movie Render Pipeline présent (greffon) ; path tracer intégré au moteur (`r.PathTracing`, réglage de projet « Support Path Tracing »).
- Le directeur de capture du plan 46 (`ARacingCaptureDirector`, `-rgcapture=`) sait poser une caméra, attendre des images et écrire des PNG.

## Options

| Option | Verdict |
|---|---|
| Movie Render Queue | Écartée pour ce plan : exige une séquence de niveau ; pas de création textuelle fiable |
| **Directeur de rendu propre (même modèle que la capture), simulation avancée à pas fixe, accumulation du path tracer par image** | Retenue |
| Capture vidéo en temps réel | Écartée : qualité limitée au préréglage, images perdues |

## Pré-mortem

- Simulation non déterministe hors temps réel → prompt 01 mesure, prompt 02 ajoute un mode hors ligne à pas fixe dans l'hôte (API version 5) si nécessaire.
- Path tracer bruité ou sans flou de mouvement → échantillons par image réglables, débruiteur du moteur ; flou absent en path tracer (écrit dans le README).
- Caméras TV mal placées (dans un mur) → poses calculées depuis le repère de route (`rg_host_road_frame`), décalage latéral et hauteur réglables, contrôle à l'œil.
- Rendu interminable → durée et estimation affichées au départ.
