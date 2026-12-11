# Prompt 07 — Liaison Godot générique des visuels mobiles

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-liaison.md](contrat-liaison.md).

- Objectif : le client Godot affiche tout objet mobile de tout circuit d'après ses clés `VisualBindings`, sans nom codé en dur.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/TracksideField.Dynamic.cs` (boucle de liaison ~10-45, `DetachCone`, `AddMovingObject`, `AddPiece` ~81-87, `TryBuildDynamicPlacement`, `Present` ~186-229), `TracksideField.cs`, `src/RacingGame.Physics.Headless/TracksideBindingScenarios.cs`.
- Généraliser `DetachCone` en détachement de tout nœud GLB `replace` ; `AddMovingObject` prend le modèle du champ `asset` de l'entrée source au lieu de `brake_board_300`.
- Scénario : ajouter à `TracksideBindingScenarios.cs` un cas qui vérifie, pour chaque circuit doté d'un manifeste, que chaque mobile racine a au moins une clé `replace` résoluble (fichier présent, index ou nœud existant).
- Client : lecture du contrat de frontière seulement (`AGENTS.md`). Ne pas modifier `BordDePisteScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=bordpiste|bord de piste|architecture` ; fin de prompt : validation `-Client godot`.
- Critère de sortie : plus aucune occurrence de `sebring` dans `TracksideField*.cs` ; scénarios verts. — essai en jeu : Sebring puis Road Atlanta, percuter un plot et un panneau à faible puis forte vitesse.
