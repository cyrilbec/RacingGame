# Prompt 03 — Surface du véhicule et film d'eau

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-socle.md](contrat-socle.md), [contrat-vues.md](contrat-vues.md), [contrat-cas.md](contrat-cas.md).

- Objectif : `SurfacePublisher` remplit `FrameView.Surface` par transcription fidèle de `VehicleSurfaceState` (intégrations, rayure, lueur des disques) et de `WaterFilm.Step` ; le client Godot applique `view.Surface` et supprime ses calculs.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleSurfaceState.cs` (55-68, 74-82, 84-164), `Vehicle/WaterFilm.cs` (9-12, 43-60) ; publieur dans `src/RacingGame.Host/Presentation/SurfacePublisher.cs`.
- Godot garde `_materials.ApplySurfaceState`, `SetDiscGlow` et l'écriture des paramètres de shader, avec les valeurs lues dans la vue. Retirer les champs `Surface.*` de `PendingPlan68`.
- Ne pas modifier `FrontierePresentationScenarios.cs` ni ses valeurs ; une valeur attendue fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=équivalence surface|champs consommés|client factice|frontière : accès directs` ; build du client Godot.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, aucune constante de gain de surface dans le client. Essai en jeu à lister : saleté, mouillé et disques sous Godot.
