# Prompt 01 — Scénario « client Unreal sans règle »

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md).

- Préalable : `git rebase <branche de campagne>` ; les plans 68 à 71 doivent y être intégrés (`RG_API_VERSION` 16), sinon `Bloqué (dépendance : plans 68 à 71)`.
- Objectif : écrire le scénario selon le contrat ; corriger les occurrences restantes trouvées dans le client Unreal ou l'import (suppression du code mort, ou déplacement vers l'hôte s'il reste une règle : alors `Bloqué (contrat : …)` plutôt que d'écrire la règle ailleurs).
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (scénario « accès directs » comme modèle de parcours de fichiers), `Program.cs` (enregistrement).
- Scénarios d'itération : `RG_ONLY=frontière|architecture`.
- Critère de sortie : scénario vert sur la branche ; le compte rendu donne le nombre d'occurrences sur le code d'avant le plan 70.
