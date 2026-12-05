# Prompt 10 — Intégration de la vague 1

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-comportement.md](contrat-comportement.md).

- Fusionner (`--no-ff`) `feature/oiseaux-comportement`, `-session`, `-godot`, `-option`, puis retirer les quatre sous-worktrees (arbres propres).
- Brancher : `Host/Wildlife/BirdPublisher.cs` ; `GameHost.Compose` (chargement, `ConfigureWildlifeTraffic`, `BirdSpecies`, capacité des tampons) ; `GameHost.Tick` (vider la file, `Step` avec pluie de la chronologie au temps de l'échantillon et vent nul, `Reset` au changement d'essai, `Evaluate` au temps présenté, point de vue caméra). Retirer les exceptions temporaires de « champs consommés ».
- Désactivation totale (section du contrat) : à appliquer à la lettre.
- Fichiers de départ : `Host/GameHost.Compose.cs` (~90-105), `GameHost.Tick.cs` (~95-135), `OpponentPublisher.cs`, `Physics.Headless/GameHostScenarios.cs`.
- Scénarios « oiseaux : hôte » (Sebring : oiseaux publiés, 0 allocation par `Tick`), « oiseaux : désactivés » (`None` et circuit sans fichier : pas de file, tampon de capacité 0, liste vide, empreinte identique au bit), « oiseaux : rejeu » (deux rejeux, cadences d'image différentes : mêmes envols aux mêmes ticks).
- Contrôles : `RG_ONLY=oiseaux|trafic|frontière|options|host :|natif|architecture` ; banc de ces fragments ; `verify_wildlife.gd`.
- Critère de sortie : verts.
