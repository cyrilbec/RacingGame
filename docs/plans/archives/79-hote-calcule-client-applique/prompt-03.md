# Prompt 03 — Contrat du launcher séparé

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scission.md](contrat-scission.md).

- Objectif : projet `RacingGame.Host.Contract.Launcher`, types déplacés, `IHostFactory` scindé, `ProjectGraph.props` mis à jour ; launcher, composition et hôte rebranchés.
- Godot continue de compiler en ne voyant plus ces types : ce qui casse dans Godot est supprimé au prompt 04 ; pour tenir le build entre les deux, retirer ici les seuls usages Godot nécessaires et noter la liste.
- Dettes : retirer de `src/garde-fous-dettes.txt` les lignes que le déplacement rend sans objet (`RG1000` l'exige).
- Scénarios d'itération : `RG_ONLY=garde-fous|architecture|contrat d'hôte` ; build de la solution.
- Critère de sortie : solution verte ; Godot ne référence que le contrat des clients et le chargeur.
