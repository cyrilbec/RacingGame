# Prompt 19 — Généralisation : intégration et vent

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-donnees.md](contrat-donnees.md), [contrat-frontiere.md](contrat-frontiere.md).

- `git merge main` (arbre propre). Les cinq circuits : chargement et publication vérifiés par un scénario « oiseaux : circuits » (`--stage` ou boucle sur `content/stages`), espèces conformes au tableau, modèles présents.
- Vent : si le plan 63 est dans la branche (`WeatherView` publie un vent), passer à `BirdWorld.Step` le vent du même modèle évalué au temps de l'échantillon, en repère physique, avec un scénario (vent fort : envols tournés face au vent). Sinon : laisser nul et le dire dans « Acquis ».
- Godot : import des nouveaux modèles, `verify_wildlife.gd` sur les cinq circuits. Unreal : `prepare.ps1` sans rien d'absent.
- Fichiers de départ : `Host/GameHost.Tick.cs` (appel de `BirdWorld.Step`), `Host/Wildlife/`.
- Contrôles : `RG_ONLY=oiseaux|trafic|frontière|architecture`, banc compris ; `verify_wildlife.gd`.
- Critère de sortie : verts sur les cinq circuits.
