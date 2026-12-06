# Prompt 06 — Godot lit la description

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scene.md](contrat-scene.md) (section « Ajouts du prompt 06 » comprise : `GrassInfo`, `SceneRules`, liste de ce qui reste dans Godot).

- Objectif : le client Godot prend familles (clé `families`), aspect, passages couverts, constantes d'herbe (`StageScene.Grass`), hachages et carte des bas-côtés (`SceneRules`), plantes, bord de piste et rubans (listes et constantes de `StageScene` / `SceneRules`) dans `SessionInfo.StageScene`, et l'œil et le pivot du volant dans `VehicleInfo.Scene`. Il supprime ses copies de ces règles et garde seulement la création des nœuds. Positions et directions de l'hôte en ISO : `CoordinateConverter` du client les passe en repère Godot (exact, permutation et signes).
- Hors périmètre, reste dans le client (rendu propre à Godot, décision d'arbitrage du plan) : `opaque`, `road`, `hiddenNodes`, `flagNodes`, `familiesMinQuality`, `streaks`, `underpassCasters`, `lights`, `lodMeters` par objet, piles et empilements de pneus, budgets d'exécution, LOD, vent et matériaux de la végétation. Ne pas les déplacer ni les ajouter à `StageSceneInfo`.
- Fichiers à modifier : `Track/SurfaceFamilies.cs` (garder la seule application des familles), `Assembly/StageLook.cs` (`Apply` seul), `Assembly/WorldEnvironmentBuilder.cs` (~136-225), `Track/GrassBlades.cs` (constantes et `Hash`), `Track/RoadScatter.cs` (`Hash`, `HashChunk`), `Track/VegetationField.cs` (choix et pose), `Track/TracksideField.cs`, `Track/RoadRibbons.cs`, `Track/VergeField.cs` (`Build`). Tous sous `src/clients/RacingGame.Client.Godot/`. Fichiers de départ côté hôte (lecture seule, ne pas modifier) : `src/RacingGame.Host/SceneInfo.cs`, `src/RacingGame.Host/SceneRules.cs`.
- Rappel frontière : le client ne lit que `RacingGame.Host` (aucun jeton `Frontend`).
- Scénarios d'itération : `RG_ONLY=frontière|architecture` ; build du client Godot.
- Critère de sortie : plus aucune regex de la clé `families`, constante de placement d'herbe (pavé, rayon, densités, estompage, pente, revêtement), hachage ni algorithme de carte des bas-côtés dans le client (les éléments listés « hors périmètre » restent) ; scénarios verts ; build Godot vert. Essai en jeu à lister : Imola et Sebring identiques à l'œil (herbe, arbres, bord de piste, passages couverts).
