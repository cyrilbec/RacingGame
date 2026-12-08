# Chantier « saisons, autres circuits » — index

Orchestrateur : Haiku, thinking low

Objectif : étendre les saisons validées à Road Atlanta (plan 91) à Imola (platanes et peupliers nus et colorés), à la Floride et à Long Beach (changements discrets, floraison du jacaranda), ainsi qu'aux forêts et au terrain lointains, dans les deux moteurs. Étape 4 de 4, seconde partie.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 92-saisons-autres-circuits

## Règles communes

- Plan écrit le 2026-12-07, avant l'exécution du plan 91 et de son essai à Road Atlanta. Le prompt 01 vérifie ses hypothèses et les retours de cet essai au démarrage ; s'il est `Bloqué`, mettre le plan à jour par `/write-plan 92` avant tout autre prompt.
- Mêmes règles d'application que le plan 91 (contrat de contenu du plan 91, archivé) ; aucune nouvelle donnée de vue sans mise à jour du plan.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt, banc au prompt 07, suite complète et Godot au prompt 08.

## Contrats figés

- [contrat-contenu-autres.md](contrat-contenu-autres.md) : variantes nues et palettes d'Imola, floraison du jacaranda, forêts lointaines, bornes de discrétion.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Vérification au démarrage](prompt-01.md) — Fait (sans tests)
- [Prompt 02 — Imola : arbres nus et palettes d'automne](prompt-02.md) — Fait (sans tests ; GLB nus de plane_tree et lombardy_poplar NON cuits, à faire avant essai) — dépend de 01 — vague 1, parallélisable avec 03
- [Prompt 03 — Floraison du jacaranda](prompt-03.md) — Fait (sans tests ; floraison inerte côté clients tant que bloomTexture n'est pas câblé) — dépend de 01 — vague 1, parallélisable
- [Prompt 04 — Godot : floraison et forêts lointaines](prompt-04.md) — Fait (sans tests ; fleurs et forêts lointaines à juger en jeu) — dépend de 02, 03 — essai en jeu
- [Prompt 05 — Unreal : variantes d'Imola, floraison et forêts lointaines](prompt-05.md) — Fait (sans compilation ni prepare.ps1) — dépend de 04 — essai en jeu
- [Prompt 06 — Étalonnage par circuit](prompt-06.md) — Fait (sans tests ; dates de coloration des chênes et du jacaranda décalées globalement, à juger à Road Atlanta et Imola) — dépend de 05
- [Prompt 07 — Mesure des coûts des saisons à Imola](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07
