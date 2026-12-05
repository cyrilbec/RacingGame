# Prompt 11 — Godot : souffle des voitures

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-souffle.md](contrat-souffle.md).

- Objectif : tout le contrat côté Godot : arbres 3D, cartes AC, herbe.
- Fichiers de départ : `Track/Wind.gdshaderinc`, `RacingGameRoot.cs` (présentation ~l.359-373), `src/RacingGame.Host/SprayPublisher.cs` (remplissage de `SprayCars`, vitesse et axes), `project.godot`.
- Vérifier que `SprayCars` porte position et vitesse par temps sec et en rejeu ; sinon compléter l'hôte (contrat de frontière) avec un scénario `vent : souffle`.
- Mise à jour de la texture sans allocation par image côté C# (tampon réutilisé).
- Contrôle : build ; script Godot ou headless vérifiant le choix des 8 voitures et le compte nul à l'arrêt.
- Critère de sortie : vert. — essai en jeu : peloton le long d'une haie, caméra TV.
