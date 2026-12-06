# Prompt 01 — Modèle de vent et ses scénarios

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-vent.md](contrat-vent.md).

- Objectif : écrire `WindModel` (section « Modèle » seule) et le scénario `vent : modèle` avec tous les cas du contrat, plus reproductibilité au bit et 0 allocation sur 10 000 évaluations.
- Fichiers de départ : `src/RacingGame.Physics/Weather/WeatherTimeline.cs`, `WeatherPresets.cs` ; enregistrement des scénarios dans `src/RacingGame.Physics.Headless/Program.cs` (appels `Run(...)`, ~l.330-460) ; modèle de scénario : `FrontiereMeteoScenarios.cs`.
- Nouveaux : `Weather/WindModel.cs`, `Physics.Headless/WindScenarios.cs`. Ajouter à `tools/rg-only-map.txt` une règle `**/*Wind*` → `vent :` placée avant les règles générales.
- Ne rien brancher sur le solveur ni l'hôte.
- Scénarios d'itération : `RG_ONLY=vent :|architecture`.
- Critère de sortie : ces scénarios verts.
