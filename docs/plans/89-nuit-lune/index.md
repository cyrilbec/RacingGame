# Chantier « nuit et lune » — index

Orchestrateur : Haiku, thinking low

Objectif : rouler de nuit dans Godot et Unreal : lune placée et éclairante selon sa phase, étoiles, phares, feux et tableau de bord pour toutes les voitures, éclairage réel de chaque circuit ; nuit perceptive calculée par l'hôte. Étape 2 de 4 (plan 87 : jour ; 90 : temps qui avance ; 91 et 92 : saisons).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 89-nuit-lune

## Règles communes

- Plan écrit le 2026-12-07, avant l'exécution des plans 85 et 87 : le prompt 01 vérifie ses hypothèses au démarrage ; s'il est `Bloqué`, mettre le plan à jour par `/write-plan 89` avant tout autre prompt.
- « Actuel » (mode 0) ne change rien ; chaque chemin client neuf est gardé par `Sky.Mode == 0`. Chaque effet coûteux a son réglage, actif par défaut.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt, banc au prompt 12, suite complète et Godot au prompt 13. Frontière client : peut échouer entre les prompts 07 et 11, sans exception déclarée.

## Contrats figés

- [contrat-nuit-modele.md](contrat-nuit-modele.md) : lune, lueur du ciel, exposition de nuit, étoiles, émissifs, règle des phares, cas de référence.
- [contrat-feux-voitures.md](contrat-feux-voitures.md) : bloc `lamps` de `vehicle.json`, unités et conversion par moteur.
- [contrat-eclairage-circuits.md](contrat-eclairage-circuits.md) : `night_lights.json`, méthode de recherche, plafonds.
- [contrat-vue-nuit.md](contrat-vue-nuit.md) : champs ajoutés à `SkyView`, bloc `LampsView`, réglages et options.
- [contrat-ciel-contenu.md](contrat-ciel-contenu.md) : textures des étoiles et de la lune, sources.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Vérification au démarrage](prompt-01.md) — À faire
- [Prompt 02 — Scénarios de la nuit](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Modèle de nuit dans l'hôte](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Feux des trois voitures](prompt-04.md) — À faire — dépend de 01 — vague 1, parallélisable avec 02, 03, 05, 06
- [Prompt 05 — Éclairage réel des circuits](prompt-05.md) — À faire — dépend de 01 — vague 1, parallélisable
- [Prompt 06 — Étoiles et lune : contenu](prompt-06.md) — À faire — dépend de 01 — vague 1, parallélisable
- [Prompt 07 — Vue, réglages et options de nuit](prompt-07.md) — À faire — dépend de 03, 04, 05
- [Prompt 08 — Godot : ciel de nuit, lune et étoiles](prompt-08.md) — À faire — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Godot : phares, feux, tableau de bord et circuit](prompt-09.md) — À faire — dépend de 08 — essai en jeu
- [Prompt 10 — Unreal : ciel de nuit, lune et étoiles](prompt-10.md) — À faire — dépend de 06, 07 — essai en jeu
- [Prompt 11 — Unreal : phares, feux, tableau de bord et circuit](prompt-11.md) — À faire — dépend de 10 — essai en jeu
- [Prompt 12 — Mesure des coûts de nuit](prompt-12.md) — À faire — dépend de 09, 11
- [Prompt 13 — Finalisation](prompt-13.md) — À faire — dépend de 12
