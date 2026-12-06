# Prompt 14 — Preuves, performance et revue

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : tenir au moins 60 images/s en Haut et relire le chantier.
- Ajouter à `tools/godot/capture_track_views.json` (`imola_2024`) les vues du contrat, puis une capture `im-fin`. Ne pas ouvrir les images : lire les `gpu_ms` seulement.
- Vue au-dessus de 16,7 ms : `./tools/godot/perf-ablation.ps1 -Stage imola_2024 -State sec -Quality Haut`, agir sur les postes les plus chers (appels de dessin, portée des petits objets, ombres, végétation, personnages, lumières) ; Ultra ne perd rien. Deux itérations au plus ; cible hors d'atteinte : coût par poste, sans bloquer.
- Revue de `git diff main...HEAD` limitée aux données d'Imola, au C#, aux shaders et aux générateurs : déterminisme, clé absente qui changerait un autre circuit, frontière client, signe et unités des vibreurs, `obstacles.json` et `terrain.bin` intacts, licences et attribution CC-BY. Scénarios et seuils intouchables.
- Contrôles si le code change : `RG_ONLY=dents :|json|frontière|architecture`, `verify_trackside.gd`, tests Python.
- Critère de sortie : tableau `gpu_ms` et défauts dans « Acquis ».
