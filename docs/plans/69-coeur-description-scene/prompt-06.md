# Prompt 06 — Godot lit la description

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-scene.md](contrat-scene.md).

- Objectif : le client Godot prend familles, aspect, passages couverts, constantes d'herbe, hachages, plantes, bord de piste, rubans et carte des bas-côtés dans `SessionInfo.StageScene`, et l'œil et le pivot du volant dans `VehicleInfo.Scene`. Il supprime ses copies de ces règles et garde seulement la création des nœuds.
- Fichiers à modifier : `Track/SurfaceFamilies.cs` (garder la seule application des familles), `Assembly/StageLook.cs` (`Apply` seul), `Assembly/WorldEnvironmentBuilder.cs` (~136-225), `Track/GrassBlades.cs` (constantes et `Hash`), `Track/RoadScatter.cs` (`Hash`, `HashChunk`), `Track/VegetationField.cs` (choix et pose), `Track/TracksideField.cs`, `Track/RoadRibbons.cs`, `Track/VergeField.cs` (`Build`). Tous sous `src/clients/RacingGame.Client.Godot/`.
- Rappel frontière : le client ne lit que `RacingGame.Host` (aucun jeton `Frontend`).
- Scénarios d'itération : `RG_ONLY=frontière|architecture` ; build du client Godot.
- Critère de sortie : plus aucune regex de classement, constante d'herbe ni hachage dans le client ; scénarios verts ; build Godot vert. Essai en jeu à lister : Imola et Sebring identiques à l'œil (herbe, arbres, bord de piste, passages couverts).
