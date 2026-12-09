# Prompt 03 — Application et branchement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mouvement.md](contrat-mouvement.md).

- Objectif : `CameraRig.Shake` appliqué selon le contrat ; l'hôte l'alimente.
- Fichiers de départ : `src/RacingGame.Frontend/Camera/CameraRig.cs` (`Update` l.165-252) ; `src/RacingGame.Host/GameHost.cs` (`_bodyMotion` ~l.61) ; `src/RacingGame.Host/GameHost.Tick.cs` (bloc de réinitialisation ~l.141-152, `_bodyMotion.Update` ~l.156, `UpdateCamera` ~l.197).
- Hôte : champ `CameraMotion` ; réinitialisé avec `_bodyMotion` ; avant `_camera.Update`, si `_bodyMotion.IsValid` : `Step(delta borné à 0,1, _bodyMotion.SpecificForce, (_userSettings?.ViewMotionPercent ?? 100)/100)`, puis `_camera.Shake = Current`.
- Scénarios à ajouter dans `CameraMotionScenarios.cs` (libellé « mouvement caméra : hôte ») : sur chaque vue, décalage de pose égal au contrat pour un `Shake` donné ; hôte sans affichage à vitesse stable sur terrain plat pendant 5 s : écart type de `Shake.CockpitOffsetIso` < 1 mm ; intensité 0 : pose identique au bit. S'il tremble au-delà, corriger l'entrée (source du bruit), jamais le seuil.
- Les contrôles « frontière » qui comparent l'hôte à un `CameraRig` direct doivent recevoir le même `Shake` ; leurs seuils ne changent pas.
- Scénarios d'itération : `RG_ONLY=mouvement caméra|frontend : caméra|équivalence caméra|frontière : entrées`.
- Critère de sortie : ces contrôles passent. Essai en jeu : gravier bosselé, un saut et un freinage appuyé, vues poursuite, capot, habitacle, puis réglage à 0.
