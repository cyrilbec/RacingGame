# Prompt 08 — Tête, mouvements de vue et rétroviseurs

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-portage.md](contrat-portage.md), [contrat-publication.md](contrat-publication.md).

- Objectif : `FRacingCarSoftParts` et `ARacingCarPawn` appliquent `view.driver` (torse, tête) et `view.view.view_motion_percent` au lieu des 100 % fixés ; `URacingMirrors` applique les réglages utilisateur de `view.view.mirrors`.
- Fichiers de départ : ligne « Tête et torse, mouvements de vue, rétroviseurs » du contrat ; `RacingCarSoftParts.cpp`, `RacingCarPawn.cpp` (vue intérieure ~805-824), `RacingMirrors.cpp` (~333-378).
- Validation : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1` (« RacingGame.Car.SoftParts »).
- Critère de sortie : build et tests verts ; plus de « 100 % » fixé dans le client. Essai en jeu à lister : mouvements de vue à 0 et 200 % réglés dans le launcher, rétroviseurs réglés.
