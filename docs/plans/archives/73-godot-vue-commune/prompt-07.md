# Prompt 07 — Lot résiduel 2

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 07).

- Objectif : pour chaque champ du lot 07 de l'inventaire (classe T hors lots 03 à 05, au plus 8), Godot lit le champ dans la vue selon la grille de décision du contrat et l'entrée disparaît de sa table. Lot vide : ne rien changer, le dire au compte rendu, statut Fait.
- Fichiers de départ : ceux que la colonne « Lu par » et la ligne du lot désignent (sources de Godot sous `src/clients/RacingGame.Client.Godot/`) ; types dans `src/RacingGame.Host/FrameView*.cs`. Cas déjà connus, s'ils sont au lot : `Ground.SkidPointCount` (Godot lit la longueur de `HostBuffers.SkidPoints` dans `RacingGameRoot.cs` : lire le compteur de la vue), `Wheels.Hub` (placement des roues), `Camera.ReplayShot`.
- Un champ qui demande une fonction nouvelle de rendu ou d'interface : `Bloqué (décision : <champ>)` (grille, point 3) ; ne rien ajouter à l'hôte ni à la vue.
- Ne pas modifier `FrontiereVueCommuneScenarios.cs`, les scénarios d'équivalence ni leurs seuils ; retirer seulement les entrées du lot de `FrontiereClientScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=champs consommés|client factice|équivalence|architecture` (plus le scénario d'équivalence du domaine du champ) ; build du client Godot. A et B restent rouges pour les autres lots.
- Critère de sortie : les champs du lot absents de la liste de A et de B ; build et scénarios verts. Essai en jeu à lister : un par champ, comportement identique à avant sous Godot.
