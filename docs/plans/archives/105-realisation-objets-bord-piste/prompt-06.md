# Prompt 06 — Revue physique et déterministe

Modèle : Sonnet, thinking high (revue croisée des signes, unités, déterminisme et coût de la physique)

Contrats à lire : [contrat-realisations.md](contrat-realisations.md).

- Précondition : prompts 02 à 05 Faits.
- Revoir `git diff main...HEAD` pour les changements du plan. Corriger les erreurs prouvées de signe, unités, traversée, ordre des contacts, état au repos/réveil, identité et reset ; sinon signaler précisément les écarts.
- Ne modifier aucun scénario existant ni seuil. Les scénarios introduits aux prompts 02 à 04 sont intouchables ; s'ils contredisent la mesure, `Bloqué (échec : …)`.
- Vérifier la stabilité déterministe, y compris le rejeu à deux cadences d'affichage, et les allocations dans le pas. Mesurer à 1 000 et 2 000 Hz avec référence sans objets, charge pilote, plusieurs voitures, réveils groupés et panneaux qui cassent. Un contrôle à la fois sur machine au repos. Fixer la capacité du pilote d'après les mesures et rapporter tout AVERT sans changer les seuils.
- Validation ciblée : tous les scénarios `RG_ONLY` issus du diff et contrôle architecture. Le rapport sépare échecs identiques à la base et régressions.
- Critère de sortie : revue sans défaut physique/déterministe critique, coût conforme au contrat, corrections documentées.
