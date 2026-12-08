# Prompt 04 — Godot : afficher les bandes

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-format.md](contrat-format.md), [contrat-aspect.md](contrat-aspect.md).

- Objectif et périmètre : types `wallfoot` et `wallbase` dans Godot.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/RoadRibbons.cs` (`KindNames` ~15, `Build`, `AddRibbon`, `Material`) ; `Track/RoadRibbons.gdshader` (`rb_noise`).
- Nouveau shader `Track/WallFoot.gdshader` pour ces deux types : mêmes modes de rendu que les rubans **sans** `shadows_disabled`, même rapprochement le long du rayon de vue.
- Ces bandes suivent les mêmes conditions d'activation que les rubans existants.
- Scénarios d'itération : aucun `RG_ONLY` ; build du client et `verify_ribbons.gd` (l'étendre aux deux types).
- Critère de sortie : contrôle vert, comptes par type dans le journal `RUBANS`. Ni capture ni PNG.
