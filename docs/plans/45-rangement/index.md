# Chantier « Rangement » — index

Orchestrateur : Haiku, thinking low

Objectif : contenu commun dans `content/`, clients dans `src/clients/`, outils rangés par moteur, `verify-quick -Client`, export Godot avec les données hors paquet ; aucun changement de comportement.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 45-rangement

## Règles communes

- Préalable : plans 25, 43 et 44 fusionnés dans `main` ; branche `feature/rangement` tirée de `main` à jour ; aucune branche de chantier ouverte sur les dossiers déplacés.
- Chaque déplacement : un commit de `git mv` pur, puis un commit de corrections de chemins qui corrige aussi `AGENTS.md`.
- Porte d'essai (prompt marqué « essai en jeu ») : le sous-agent prépare l'essai puis rend `Bloqué (information manquante : essai — commandes et attendus)` sans commit ; relancé avec la réponse de l'utilisateur, il conclut.
- Validation : exception au règlement de `AGENTS.md` : headless complet aux prompts 02 et 03 (tout chemin de données change) ; prompts 01 et 05 validés par leurs outils (Godot).

## Contrats figés

- [contrat-rangement.md](contrat-rangement.md) : arborescence cible, jonctions, chemins à corriger par déplacement, outils, export Godot.
- [contrat-documentation.md](contrat-documentation.md) : table des remplacements, documents à mettre à jour, recherches de fin.

## Acquis

- Prompt 01 : jonction acceptée (import Godot et `verify_dashboard_leds.gd` sur `porsche_992_gt3_cup` verts à travers une jonction `src/RacingGame.Client/vehicles` vers `content/vehicles`).
- Prompt 01 : dans un worktree neuf, compiler le C# (`dotnet build src/RacingGame.Client`) avant tout import Godot, sinon l'import plante (-1073741819).
- Consigne de l'utilisateur pour la suite du plan : ni `verify-quick` ni Godot avant la fin (exception unique : l'essai du prompt 01) ; contrôles reportés à décider en finalisation.

## Prompts

- [Prompt 01 — Essai de jonction](prompt-01.md) — Fait
- [Prompt 02 — Contenu commun dans content/](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Clients déplacés et renommés](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Outils rangés par moteur et vérification par client](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Export Godot : données hors paquet](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Documentation : chemins et arborescence](prompt-06.md) — À faire — dépend de 04
- [Prompt 07 — Finalisation](prompt-07.md) — À faire — dépend de 05, 06 — essai en jeu
