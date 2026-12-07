# Prompt 07 — Émissions, gerbes, herbe écrasée et ornières

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-socle.md](contrat-socle.md), [contrat-vues.md](contrat-vues.md), [contrat-cas.md](contrat-cas.md).

- Objectif : `EffectsPublisher` remplit `FrameView.Effects` (particules à émettre par roue et par type, avec `EmissionParticleBudget`, styles de sol, bouffées de gerbe) et tient les champs d'herbe écrasée et d'ornières, publiés dans `HostBuffers.GrassDamage` et `SoilRuts` avec leur révision. Godot émet ce qui est publié et lit les textures.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleTireEmissions.cs` (27-49, 168-296), `Vehicle/VehicleTireEmissions.Grass.cs`, `Track/GrassDamageField.cs` (13-19, 50-114), `Track/SoilRutField.cs` (59, 86), `Gameplay/SprayView.cs` (142-219) ; `src/RacingGame.Host/EmissionParticleBudget.cs` (`Take` ~26), `SprayPublisher.cs` (~43), `HostBuffers.cs`.
- Les textures se recalculent dans le `Tick`, sans allocation (tampons du constructeur) ; recentrage du champ autour de la voiture comme `Recentre`.
- Ne pas modifier `FrontierePresentationScenarios.cs` ; une valeur attendue fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=équivalence émissions|équivalence pneus|champs consommés|client factice` ; build du client Godot.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, plus de `StyleOf` ni de champ au sol dans le client. Essai en jeu à lister : fumée en glisse, sortie dans l'herbe et le gravier (traces et ornières), gerbes sous la pluie.
