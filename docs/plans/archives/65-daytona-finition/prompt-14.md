# Prompt 14 — Preuves, performance et revue

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : tenir au moins 60 images/s en Haut et relire le chantier.
- Ajouter à `tools/godot/capture_track_views.json` (`daytona`) les vues du contrat, puis une capture `dy-fin`. Ne pas ouvrir les images : lire les `gpu_ms` seulement.
- Vue au-dessus de 16,7 ms : `./tools/godot/perf-ablation.ps1 -Stage daytona -State sec -Quality Haut`, agir sur les postes les plus chers (appels de dessin, portée des petits objets, ombres, végétation, personnages des tribunes, lumières des mâts) ; Ultra ne perd rien. Deux itérations au plus ; cible hors d'atteinte : coût par poste, sans bloquer.
- Revue de `git diff main...HEAD` limitée aux données de Daytona, au C#, aux shaders et aux générateurs : déterminisme, clé absente qui changerait un autre circuit, frontière client, signe et unités des vibreurs (banking de 31°), `obstacles.json` et `terrain.bin` intacts, licences. Scénarios et seuils intouchables.
- Contrôles si le code change : `RG_ONLY=dents :|json|frontière|architecture`, `verify_trackside.gd`, tests Python.
- Critère de sortie : tableau `gpu_ms` et défauts dans « Acquis ».
