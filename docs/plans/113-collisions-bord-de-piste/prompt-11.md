# Prompt 11 — Particules de débris dans Godot

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md).

- Objectif : le client Godot rend les particules `Kind = Debris`, `Car = 255` par un émetteur monde unique.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleTireEmissions.cs` (`Advance` ~151, `Emit` ~182, table genre → émetteur ~186-191, `AddEmitter` ~233 : modèle à suivre pour l'émetteur et le maillage), `Vehicle/VehicleView.Wheels.cs:~94-100`, l'endroit qui distribue `ParticleSpawns` aux véhicules (le suivre depuis `VehicleTireEmissions.Advance`).
- Les particules `Car = 255` sont routées vers le nouvel émetteur (classe `TracksideDebris` dans `Track/`), jamais vers une voiture ; apparence lue dans le `ParticleLookView` du genre.
- Client : lecture du contrat seulement ; aucune règle de simulation.
- Scénarios d'itération : `RG_ONLY=frontière : particules|architecture` ; fin de prompt : validation `-Client godot`.
- Critère de sortie : validation verte. — essai en jeu : casser un panneau à Sebring, éclats visibles qui rebondissent puis disparaissent.
