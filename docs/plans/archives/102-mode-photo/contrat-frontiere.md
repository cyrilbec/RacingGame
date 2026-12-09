# Contrat — frontière et comportement

Lu par les prompts 03, 04, 05.

## Frontière

Nouveau bloc `FrameView.Photo` (`PhotoView`, `Pack = 4`) : `byte Active; uint CaptureSerial; float FocalMm, FNumber, ExposureEv, FocusMeters, NearSharpMeters, FarSharpMeters;` (`FarSharpMeters` 0 = infini). Incrémenter `FrameView.CurrentVersion`, régénérer l'en-tête.

## Touches (codes `HostKeys`, positions physiques)

F10 entrer ou sortir ; actif : Entrée capture ; 1 / 2 focale −/+ ; 3 / 4 ouverture −/+ ; 5 / 6 exposition −/+. Échap sort du mode photo (sans autre effet). Inactif, ces touches (sauf F10) gardent leur usage.

## Hôte

- Entrer : lever `PauseReason.Photo` (nouvelle raison), activer la caméra libre en orbite, mettre le replay en pause s'il y en a un.
- Actif : FOV de `view.Camera` = `VerticalFovDegrees(FocalMm)` ; `CameraDirector` ne publie rien (`ReplayShot = 0`) ; `FocusMeters` = distance caméra → centre de la caisse.
- Sortir : tout rétablir (pause, vue, caméra libre, pause du replay) à l'état d'avant.

## Clients (`Photo.Active != 0`)

- HUD entièrement masqué ; seule une ligne en bas : `Photo · 35 mm · f/5.6 · +0.0 IL — Entrée : capturer · F10 : quitter`.
- Profondeur de champ remplacée : mise au point `FocusMeters`, ouverture `FNumber`, capteur 36×24 mm ; netteté entre `NearSharpMeters` et `FarSharpMeters`.
- Exposition : décalage de `ExposureEv` IL ajouté à l'existant.
- `CaptureSerial` changé : masquer la ligne, capturer l'image suivante en PNG dans `<Images>/RacingGame/racinggame-AAAAMMJJ-HHMMSS.png`, puis réafficher la ligne avec « Enregistré » 2 s.
