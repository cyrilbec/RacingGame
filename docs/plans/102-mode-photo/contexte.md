# Chantier « mode photo » — contexte

Conception du plan. Jamais lu par un prompt.

## Fiche de cadrage (09/12/2026)

- Symptôme : impossible de faire une belle capture (HUD toujours présent, pas de capture, pas de réglage optique).
- Réussi si : pause, cadrage, réglages, image PNG sans HUD sur disque, dans Godot et Unreal ; optique conforme aux formules (scénarios « mode photo »).
- Priorité : réalisme (focale et ouverture d'un appareil 24×36).
- Hors périmètre : très haute résolution, filtres, menu graphique, réglage dans le launcher.

## Faits établis

- Caméra libre (`FreeCameraRig`) et pause (`PauseArbiter`, seul appelant de `SetPaused`) réutilisables.
- Aucun menu en jeu partagé : le réglage se fait au clavier, avec une ligne d'état dessinée par chaque client.
- Profondeur de champ : `UpdateDepthOfFieldTo` (Unreal), `DepthOfFieldView.Configure` (Godot). Capture : `FScreenshotRequest` côté Unreal, rien côté Godot.

## Décisions

- Option retenue : pause, HUD masqué, capture, focale, ouverture, exposition.
- Écartées : capture simple (pas de réglage, résultat banal) ; studio complet (haute résolution et filtres : plus tard).
- L'optique se calcule dans l'hôte (une seule source) ; les clients appliquent.
- Le client enregistre le PNG dans le dossier Images de Windows, sous-dossier `RacingGame` : pas de chemin à faire passer par la frontière.

## Pré-mortem

- Touches non transmises par un client (Unreal interroge une liste) : prompts clients, vérification explicite.
- Caméras de replay qui reprennent la main : `CameraDirector` s'efface en mode photo (scénario).
- Flou différent entre les deux clients : attendu (moteurs différents) ; les plans de netteté viennent de l'hôte ; essai en jeu côte à côte.
- Image capturée avec la ligne d'état : elle est masquée l'image de la capture.
