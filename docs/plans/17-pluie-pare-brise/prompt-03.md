# Prompt 03 — Branchement client et uniformes

Modèle : Haiku, thinking low

Contrats à lire : [contrat-shader.md](contrat-shader.md), sections « Uniformes » et « Client » seulement.

- Objectif : faire passer au modèle la force spécifique, le vent et l'inclinaison réelle de la vitre, et pousser vers le shader les nouveaux uniformes. Le shader ne fait que les déclarer à ce stade.
- Fichiers de départ :
  - `src/RacingGame.Client/Vehicle/WindscreenRain.cs` (173 lignes, à lire en entier : `Create`, `Present`, `Step`, `Push`) ;
  - `src/RacingGame.Client/Vehicle/VehicleView.Cockpit.cs` (`SetRainRate` ~l. 64, `DriveWindscreen` ~l. 86-100) ;
  - `src/RacingGame.Client/Vehicle/WindscreenRain.gdshader` (uniformes l. 8-22 seulement).
  - Les noms des membres de `WindscreenWater` sont dans « Acquis » : ne pas lire le modèle.
- Shader : ajouter les déclarations d'uniformes du contrat et retirer `time_s` et `flow` de la déclaration et de `drop_layer`. Remplacer `time_s * slide` par `renew_phase * slide` pour que le shader compile. Pas d'autre changement de rendu.
- Pas de scénario headless (code Godot). Vérifier la compilation C# avec `dotnet build src/RacingGame.Client -c Release` (code de retour seulement). Fin de prompt : headless complet.
- Critère de sortie : le client compile, aucune allocation par image dans `Push` (les tableaux sont des champs), le headless complet est vert.
- Acquis à proposer : noms des uniformes poussés, `WindscreenRain.WindWorldMps`, `VehicleView.SetWind`.
