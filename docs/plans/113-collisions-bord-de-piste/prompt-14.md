# Prompt 14 — Unreal : particules de débris

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md).

- Objectif : les particules `Kind = Debris`, `Car = 255` sont rendues par Niagara dans Unreal avec l'apparence du genre.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingNiagaraFeed.cpp` (`Init` ~22, `Push` ~69), `RacingTireEmissions.cpp:~54`, `RacingSpray.cpp:~193` (`CopyParticleSpawns`), `RacingTireSmoke.cpp:~70`, `Tests/ParticlesTest.cpp` (~10, ~27).
- Suivre comment un genre existant de forme maillage (`Clod`) est routé ; router `Car = 255` vers un flux monde sans voiture ni roue. Aucun filtre par voiture ne doit le rejeter.
- Test : étendre `ParticlesTest.cpp` d'un cas `Debris` monde (une particule poussée, une particule reçue par le flux).
- Scénarios d'itération : `tools/unreal/test.ps1` ; fin de prompt : validation `-Client unreal`.
- Critère de sortie : tests verts. — essai en jeu : Unreal, casser un panneau, éclats visibles qui rebondissent.
