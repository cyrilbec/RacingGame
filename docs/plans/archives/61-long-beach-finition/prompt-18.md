# Prompt 18 — Preuves et performance

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : tenir au moins 60 images/s en Haut et relire le chantier.
- Ajouter à `tools/godot/capture_track_views.json` (long_beach) les vues du contrat, puis une capture `lb-fin` (sec). Ne pas ouvrir les images : lire les `gpu_ms` seulement.
- Vue au-dessus de 16,7 ms : `./tools/godot/perf-ablation.ps1 -Stage long_beach -State sec -Quality Haut`, agir sur les postes les plus chers (appels de dessin, portée des petits objets, ombres, végétation, lumières) ; Ultra ne perd rien. Deux itérations au plus ; cible hors d'atteinte : coût par poste, sans bloquer.
- Revue de `git diff main...HEAD` limitée aux fichiers Long Beach, C#, shaders et générateurs : déterminisme, clés absentes qui changeraient un autre circuit, frontière client, `obstacles.json` et `terrain.bin` intacts, licences.
- Si 15 ou 16 sont `Fait` : relancer chaîne et import avant la capture.
- Contrôles si le code change : `RG_ONLY=dents :|json|frontière|architecture`, `verify_trackside.gd`.
- Critère de sortie : tableau `gpu_ms` et défauts dans « Acquis ».
