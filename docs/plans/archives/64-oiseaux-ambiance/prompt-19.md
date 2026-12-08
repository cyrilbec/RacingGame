# Prompt 19 — Généralisation : intégration et vent

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-donnees.md](contrat-donnees.md), [contrat-frontiere.md](contrat-frontiere.md).

- `git merge main` (arbre propre). Les cinq circuits : chargement et publication vérifiés par un scénario « oiseaux : circuits » (`--stage` ou boucle sur `content/stages`), espèces conformes au tableau, modèles présents.
- Vent : déjà branché au prompt 10 (« oiseaux : vent ») ; vérifier qu'il reste vert sur les cinq circuits, rien à ajouter.
- Godot : import des nouveaux modèles, `verify_wildlife.gd` sur les cinq circuits. Unreal : `prepare.ps1` sans rien d'absent.
- Fichiers de départ : `Host/Wildlife/BirdPublisher.cs`, `Frontend/Wildlife/WildlifeData`, `Physics.Headless/BirdScenarios.cs`.
- Contrôles : `RG_ONLY=oiseaux|trafic|frontière|architecture`, banc compris ; `verify_wildlife.gd`.
- Critère de sortie : verts sur les cinq circuits.
