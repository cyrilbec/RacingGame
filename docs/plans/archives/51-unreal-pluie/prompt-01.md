# Prompt 01 — Bassin de particules sans état

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-particules.md](contrat-particules.md).

- Objectif et périmètre : test `RacingGame.Particles.Ballistic` écrit d'abord, `RacingParticles::Position`, `FRacingParticlePool`, quad `SM_RgQuad` et fonction `MF_RgParticle` générés par script, matériau d'essai `M_RgParticleDebug` (opaque, blanc) ; acteur d'essai émis par `-rgparticletest=1` : 1 000 particules par seconde en fontaine devant la caméra de la vue `depart`.
- Fichiers de départ : `tools/unreal/rg_materials.py`, `tools/unreal/build_materials.py`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingGameMode.cpp` (`StartPlay`), `RacingCapture.cpp` (options de ligne de commande), `Tests/`.
- Ne pas modifier les valeurs du test écrites d'après le contrat ; une valeur fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `build.ps1`, `test.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p01 -State sec -Exec ""` avec `-rgparticletest=1` (ajouter au script un paramètre `-Extra` qui passe des arguments au client).
- Critère de sortie : test vert ; contrôle à l'œil : fontaine visible et en arc sur `depart`.
