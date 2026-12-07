# Prompt 07 — Unreal : émissions des pneus par Niagara

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md), [contrat-niagara.md](contrat-niagara.md), [contrat-apparences.md](contrat-apparences.md).

- Objectif : `ARacingTireEmissions` pousse les particules de l'hôte (`rg_host_particle_spawns`, genres Smoke à Shred, `car == 0`) dans `NS_RgParticles` par `FRacingNiagaraFeed` ; plus aucun calcul de position ni de vitesse dans le client ; les sept genres sont rendus (nappes, mottes, herbe compris).
- Fichiers de départ (`src/clients/RacingGame.Client.Unreal/Source/RacingGame/`) :
  - Nouveaux `RacingNiagaraFeed.h/.cpp` (interface du contrat, voie d'alimentation du « Verdict »).
  - `RacingTireEmissions.h/.cpp` : `BeginPlay` l.54 (lire la table par `rg_host_particle_looks`, `Feed.Init`), `EmitWheel` l.118-173 (à supprimer), `Tick` l.175-225 (copie des particules dans un tableau membre réservé une fois à `RG_PARTICLE_SPAWN_CAPACITY`, puis `Feed.Push`), `PushCabinBox` l.93 (à garder si le matériau Niagara peut masquer l'habitacle, sinon noter l'écart).
  - Repli : `Feed.Init` faux (asset absent, verdict manuel) → bassins `FRacingParticlePool` actuels alimentés par les mêmes particules (position et vitesse reçues, durée de la table) ; verdicts scriptés : bassins des pneus et `RacingRender::MaxTireEmissions` ne sont plus utilisés par ce fichier (ne pas toucher `RacingRenderQuality.cpp`, plan 82).
  - `RacingViewReadout.cpp` l.36-66 : afficher aussi les champs que ce fichier cesse de lire (`effects.spawns` smoke, steam, dust, debris ; `tyres.emissions[].ejection_velocity`), pour « frontière : champs consommés (Unreal) » sans entrée dans `UnrealNotRead`.
  - `Tests/ParticlesTest.cpp` : ajouter `RacingGame.Particles.NiagaraFeed` (un lot de 3 particules de genres différents → nombres poussés par genre ; asset absent → `IsReady() == false` sans plantage).
- Unités : l'hôte rend des cm et cm/s pour Unreal ; la table est en mètres (× 100 au moment de poser les paramètres).
- Scénarios d'itération : `RG_ONLY=frontière : champs consommés (Unreal)|frontière : client Unreal|vocabulaire : deux clients` ; `tools/unreal/build.ps1`, `tools/unreal/test.ps1`.
- Critère de sortie : build et tests Unreal verts, scénarios ciblés verts, journal `RG_NIAGARA premier lot` (ou `RG_NIAGARA absent`, repli) dans `Saved/Logs/RacingGame.log` d'une partie lancée par `test.ps1` si elle en joue une. Essai en jeu à lister : burnout bitume, gravier, herbe (Porsche 992, Imola), comparer à Godot.
