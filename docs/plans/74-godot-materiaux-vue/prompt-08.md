# Prompt 08 — Godot lit les valeurs de la description (lots 05 et 06)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-description.md](contrat-description.md), [contrat-inventaire.md](contrat-inventaire.md) (lots 05 et 06, classes R).

- Objectif : le client Godot lit `view.StageScene.Values` au lieu de `materials_look.json` : `grass.*`, `soil.overrides`, `walls` (réglages), `streaks.strength`, `familiesMinQuality`, `roadLook`, `multilayer`, `slabs`, `fountainJets`, `lights`, `vegetation.alphaFloor`. Mêmes bornes et mêmes défauts qu'avant (déjà appliqués par l'hôte ; ne pas les recalculer). Supprimer `ReadLookObject`, `ReadGrassValue`, `ReadGrassTint`, `ReadGrassStyle`, `ReadRoadLook`, `ReadMultilayerOverrides` (partie `materials_look.json`), `ReadAlphaFloor` et leurs jetons.
- Clés R de l'inventaire : leurs lectures restent dans leur fichier, avec le jeton inscrit dans `RenduGodotPur` du scénario A (une seule lecture centralisée, un commentaire d'une ligne qui renvoie à la raison). Ne pas modifier la table du scénario : un jeton hors table est une lecture à supprimer.
- Fichiers de départ : `Track/StageMaterials.Grass.cs`, `StageMaterials.Walls.cs`, `StageMaterials.Road.cs`, `StageMaterials.cs` (~200-290, la partie `materials.json` reste O), `StageMaterials.Slabs.cs`, `StageMaterials.Water.cs`, `SurfaceFamilies.cs`, `VegetationField.Look.cs`, `Assembly/WorldEnvironmentBuilder.cs`, `Track/StageCatalog.cs` (`LoadVisual`).
- Aucun test Godot : build du client seulement. Ne pas toucher aux scénarios.
- Scénarios d'itération : `RG_ONLY=Godot ne lit pas materials_look|client factice|frontière|architecture` ; build du client (commande du prompt 07).
- Critère de sortie : A vert (plus aucune lecture hors table, chaque propriété de `Roles` et `Values` lue par Godot) ; build vert. Essai en jeu à lister : Godot, Imola, Sebring, Road Atlanta (herbe, teinte du sol, murs), Long Beach (fontaines, lumières), Daytona (route).
