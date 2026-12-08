# Chantier « temps qui avance » — contexte

Jamais lu par un prompt. Conception du chantier : `docs/plans/87-heure-date-ciel/contexte.md` (ou son archive).

## Faits établis (2026-12-07, avant exécution des plans 87 et 89)

- `FrameView.SimulatedSeconds` (`FrameView.cs` l.177, posé par `FrameViewBuilder.cs` l.41) s'arrête en pause (`PauseState`, l.210).
- Le rejeu (`GameHost.Recording.cs`, `RacingGame.Session/Replay/ReplayFile.cs`) enregistre commandes et conditions, pas les vues ; `ReplayConditions.cs` l.57 garde les clés météo. Un instant de départ non enregistré serait perdu au rejeu.
- Unreal : ombres virtuelles (VSM) ; un soleil qui bouge à chaque image invalide leur cache, ce qui est coûteux. Godot : ciel procédural et SDFGI, radiance du ciel recalculée au changement.

## Décisions

- 2026-12-07 : instant = départ + `SimulatedSeconds` × multiplicateur ; pas d'horloge murale, donc pas d'avance en pause et un rejeu déterministe.
- 2026-12-07 : l'hôte publie le ciel par pas (0,05° de soleil ou 2 s de temps réel, le premier atteint) ; entre deux pas, les clients gardent les valeurs. Les caches d'ombres et de radiance ne sont invalidés qu'à chaque pas.
- 2026-12-07 : multiplicateurs 1, 2, 5, 10, 30, 60 ; heure qui passe minuit : date suivante ; changement d'heure légale pendant la séance : l'UTC est continu, l'heure affichée saute.
- 2026-12-07 : réglage F+21 « Ciel en temps réel » (recapture du ciel et des reflets à chaque pas) ; coupé : recapture toutes les 30 s.
