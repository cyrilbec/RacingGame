# Prompt 10 — Preuves et réglages du lot

Modèle : Sonnet, thinking medium

- Objectif : démontrer les critères sur le lot et corriger les défauts visuels.
- Mesures : `build-trackside.ps1 -Stage sebring`, puis `capture-track-render.ps1 -Tag bord-apres -Stage sebring -State sec -Compare bord-avant`, et `-State mouille` (`-Tag bord-apres-mouille`). `gpu_ms` des vues `lot-*` : écart ≤ +1,0 ms par vue (valeurs « avant » : « Acquis » du prompt 01 ; refaire la mesure deux fois, garder la médiane, tenir compte du bruit relevé).
- Triangles du lot avant et après (originaux retirés, instances LOD0, vibreurs).
- Jugement sur images, vue par vue : vibreurs (dents, bords, peinture), pneus (couleur proche de l'original, pas de trou), glissière (continue, à hauteur), poteaux. Ajouter au besoin des vues `lot-*` proches. Corriger dans `tools/content/trackside/`, la bibliothèque ou `TracksideField.cs` (3 itérations au plus par défaut).
- Dépassement GPU : réduire dans cet ordre distances de niveaux, ombres, triangles LOD0.
- Ne pas modifier les scénarios « dents : » ni leurs seuils, ni les shaders de sol et `materials*.json`.
- Contrôles : `RG_ONLY=dents :|frontière|architecture`, `verify_trackside.gd`, `verify_wet_track.gd`.
- Critère de sortie : budget tenu et planche acceptable ; tableau court `gpu_ms` avant / après et triangles dans « Acquis ». Budget intenable : `Bloqué` avec la répartition du coût.
