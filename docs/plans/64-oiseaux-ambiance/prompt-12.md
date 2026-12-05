# Prompt 12 — Revue, Unreal et préparation de l'essai

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md), [contrat-comportement.md](contrat-comportement.md), [contrat-rendu.md](contrat-rendu.md).

- Revue de `git diff main...HEAD` : signes et repères (fuite, roulis, conversion des orientations, formules des shaders Godot et Unreal), SPSC, 0 allocation, désactivation totale. Corriger ou signaler ; scénarios intouchables.
- Unreal : `tools/unreal/prepare.ps1` doit finir sans rien d'absent (import des oiseaux et contrôle d'axes compris) ; `test.ps1`.
- Contrôles : `RG_ONLY=oiseaux|trafic|frontière|natif|architecture` ; `verify_wildlife.gd`.
- Critère de sortie : verts ; « Acquis » : commandes exactes pour lancer l'essai Godot et Unreal.
