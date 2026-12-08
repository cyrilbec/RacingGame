# Prompt 14 — HUD de course et résultats (Godot)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-vue-course.md](contrat-vue-course.md).

- Objectif : feux, position et tour, tableau des positions, écran de résultats dans Godot, à partir de `FrameView.Race` et `SessionInfo.Race` seuls ; retirer les attentes `plan 96, prompt 14` de `ClientRegistry.NotRead`.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs` (`Present` ~254, ligne de chrono ~269). Nouveau `Gameplay/RaceHud.cs` (même style que `MinimalHud`, créé à côté de lui). Aucune règle dans le client : ni tri, ni calcul d'écart.
- Scénarios : « frontière : champs consommés (Godot) », « frontière : accès directs », « frontière : client image seule », « frontière : client Godot sans fichier de contenu ».
- Scénarios d'itération : `RG_ONLY=frontière`.
- Critère de sortie : scénarios verts, projet Godot compilé. Essai en jeu à lister : feux, tableau, résultats sur une course de 2 tours.
