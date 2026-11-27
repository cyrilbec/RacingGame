# Prompt 05 — Rendu : projections et poussière par surface

Modèle : Haiku, thinking low

Contrats à lire : [contrat-types.md](contrat-types.md).

`src/RacingGame.Client/Vehicle/VehicleView.cs` (l. 738 et suivantes, `dustWeight`) : remplacer le poids de poussière unique par des émetteurs par surface (touffes et terre pour l'herbe, cailloux pour le gravier, nuage clair pour le sable, poussière brune pour la terre), pondérés par le glissement et la vitesse. Vérification Godot ciblée avec un script `tools/verify_*.gd` existant ou ajouté et indexé dans `tools/README.md`. Doc : section rendu concernée.
