# Prompt 10 — Garde-fou : frontière des particules

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md).

- Objectif : un scénario statique qui empêche un client de recalculer le placement des particules, et la règle écrite dans `docs/ARCHITECTURE.md`.
- Fichiers de départ : modèle `src/RacingGame.Physics.Headless/FrontiereUnrealScenarios.cs` (lecture des sources par `File.ReadAllText`, `Require`) ; enregistrement dans `Program.cs` après l.397.
- Scénario « frontière : particules (rendus des deux clients alimentés par ParticleSpawns seul) », `FrontiereParticulesScenarios.Verify` :
  - Fichiers de rendu : Godot `Vehicle/VehicleTireEmissions*.cs`, `Gameplay/SprayView.cs` ; Unreal `Source/RacingGame/RacingTireEmissions.cpp`, `RacingSpray.cpp`, `RacingNiagaraFeed.cpp`.
  - Jetons interdits dans ces fichiers : `EjectionVelocity`, `ejection_velocity`, `.Spawns[`, `spawns.items`, `.Styles[`, `styles.items`, `SprayBowSpawns`, `SprayJetSpawns`, `spray_bow_spawns`, `spray_jet_spawns`, `Throw(`, `Gauss(`.
  - Jetons requis : `ParticleSpawns` dans les deux fichiers Godot, `rg_host_particle_spawns` dans au moins un fichier Unreal, `ParticleLooks` (Godot) et `rg_host_particle_looks` (Unreal).
  - Message d'échec : fichier et jeton. Témoin : le scénario échoue sur une copie en mémoire d'un fichier à laquelle on ajoute `EjectionVelocity` (cas négatif dans la même méthode, comme les témoins de `GardeFousScenarios`).
- `docs/ARCHITECTURE.md`, section « Frontière client » (l.61-72) : une ligne « Particules (plan 81) : l'hôte publie chaque particule (`ParticleSpawns`, `rg_host_particle_spawns`) et la table d'apparences (`ParticleLooks`) ; Godot (`GpuParticles3D`) et Unreal (Niagara) ne font que les émettre (vérifié : « frontière : particules ») ». Pas d'autre retouche.
- Scénarios d'itération : `RG_ONLY=frontière : particules|frontière : champs consommés` ; fin de prompt : suite headless complète.
- Critère de sortie : scénario vert sur le code actuel, témoin négatif détecté, suite complète verte.
