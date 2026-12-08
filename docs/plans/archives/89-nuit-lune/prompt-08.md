# Prompt 08 — Godot : ciel de nuit, lune et étoiles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vue-nuit.md](contrat-vue-nuit.md), [contrat-ciel-contenu.md](contrat-ciel-contenu.md).

- Objectif : dans `Assembly/SkyShader.gdshader` et `Assembly/SkyDriver.cs` (client Godot), ajouter les étoiles (texture tournée par `CelestialRotation`, × `StarVisibility`, derrière les nuages), le disque lunaire éclairé par `SunDirection`, une seconde `DirectionalLight3D` « Moon » (énergie = énergie sèche du soleil × `MoonIlluminanceRel`, couleur `MoonColor`, ombres actives seulement si le soleil est sous l'horizon), la lueur du ciel nocturne (bleu sombre × `SkyIlluminanceRel`), et la lune dans la marche des nuages (`CloudField` : direction de l'astre dominant).
- Préréglage Bas : étoiles et lune sans nuages. Mode 0 : rien ne change.
- Ne pas toucher au brouillard volumétrique, à la LUT, au post-traitement.
- Scénarios : aucun ; compilation C# du projet Godot.
- Critère de sortie : compilation verte. Essai (après le plan) : Sebring, pleine lune 2026-03-03 23:00, puis nouvelle lune 2026-03-19 23:00 ; ciel nuageux.
