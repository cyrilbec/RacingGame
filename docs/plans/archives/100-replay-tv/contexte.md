# Chantier « replay TV » — contexte

Conception du plan. Jamais lu par un prompt.

## Fiche de cadrage (09/12/2026)

- Symptôme : le montage du replay est répétitif et prévisible (cycle fixe TV 8 s, poursuite 6 s, embarquée 6 s).
- Réussi si : les plans changent selon l'action et la voiture reste cadrée (scénarios headless « replay tv ») ; essai en jeu : un replay complet se regarde comme une retransmission.
- Priorité : réalisme, avant le spectacle.
- Hors périmètre : physique, FFB, son, notation des plans et occlusion par les arbres.

## Faits établis

- `CameraDirector` (hôte, interne) porte tout : cycle dans `ShotAt`, postes tous les 250 m à 18 m, 5 m de haut.
- Godot (`--replay-cams`) et Unreal (`-rgreplaycams=1`) appliquent la pose publiée ; `ShowsInterior` n'est vrai que pour les plans 0 et 3, un nouveau plan est donc extérieur sans changement.
- `FrontierePresentationScenarios.Cameras` fixe le cycle actuel sur un `CameraDirector` sans route.

## Décisions

- Option retenue : nouveaux plans (ras du sol, hélicoptère, roue), postes placés aux virages, montage selon l'action.
- Écartées : montage seul (les trois mêmes plans lassent) ; réalisateur à notation (environ 10 prompts, risque élevé, réversible plus tard : le montage est isolé dans `ReplayEditor`).
- La logique va dans `RacingGame.Frontend` (pure, testable) ; l'hôte ne fait que la brancher.
- Sans route ou sans poste, l'ancien cycle reste : les scénarios existants ne changent pas.
- Montage fonction de la suite des échantillons (temps du rejeu), sans aléa ; un saut de temps réinitialise.

## Pré-mortem

- Poste masqué par le relief : `ReplayVisibility` relève la caméra (scénario).
- Poste masqué par les arbres : non traité ; postes rapprochés (14 m et 7 m au lieu de 18 m) ; essai en jeu en forêt.
- Montage trop haché : plan d'au moins 3 s sauf saut (scénario).
- Caméra de roue dans la carrosserie sur certaines voitures : essai en jeu avec deux véhicules.
