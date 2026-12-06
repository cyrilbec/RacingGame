# Prompt 01 — Inventaire mesuré : champs et commandes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-champs.md](contrat-champs.md).

- Objectif : remplir [contrat-champs.md](contrat-champs.md) pour chaque ligne « présentation » de contrat-decisions.md : lire l'implémentation (`src/RacingGame.Host/Presentation/*.cs`, `src/RacingGame.Host/PresentationServices.cs`) et l'appelant Godot, en déduire les sorties à publier (nom, type, unité, taille) et les entrées à transmettre (commande existante ou nouvelle).
- Lever les « à vérifier » du contrat (voyants et répétitions sous Unreal, herbe sous Unreal) par lecture de `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`.
- Pour chaque champ, choisir une valeur de référence relevable dans la session factice (`FrontiereClientScenarios`, `Play(ProbeScript)` du plan 78) et la relever en appelant l'ancienne fonction (programme jetable non commité).
- Aucun code commité hors du contrat.
- Critère de sortie : contrat-champs.md complet, sans « à vérifier », avec les valeurs de référence.
