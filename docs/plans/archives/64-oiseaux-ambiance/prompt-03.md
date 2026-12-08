# Prompt 03 — Comportement des oiseaux

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-comportement.md](contrat-comportement.md), [contrat-donnees.md](contrat-donnees.md).

- Objectif : implémenter `BirdWorld` (partiels `Host/Wildlife/BirdWorld*.cs` : menace, plans de vol, pose), fonction pure du temps pour la pose, tableaux préalloués par groupe et par oiseau.
- Ne pas modifier `BirdScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- Fichiers de départ : la coquille `Host/Wildlife/BirdWorld`, les types de définition de `Frontend/Wildlife/`.
- Scénarios d'itération : `RG_ONLY=oiseaux|architecture`, puis `--bench` avec `RG_ONLY=oiseaux` (relever le temps par image).
- Critère de sortie : scénarios `oiseaux :` verts, 0 allocation ; temps du banc dans « Acquis ».
