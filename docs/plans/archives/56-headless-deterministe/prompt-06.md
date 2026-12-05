# Prompt 06 — Efficacité : chemin critique et réglages du lanceur

Modèle : Sonnet, thinking medium (découpage de contrôles longs sans perte d'assertion, mesures)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-audit.md](contrat-audit.md), [contrat-lanceur.md](contrat-lanceur.md).

- Objectif : durée murale de la suite bloquante complète (une commande, au repos, rien d'autre sur la machine) au plus 317 s (référence séquentielle 950 s ÷ 3) ; déjà 204 s au prompt 01 : viser 150 s ou moins en raccourcissant le chemin critique (en parallèle, `calibrage réel : porsche_992_gt3_cup : wet` prend 130 s, `IA mouillée` 111 s, `adversaires parallèles : identiques au bit` 104 s, `pneus pluie` 82 s).
- Mesurer d'abord : deux passes complètes, durées par contrôle (`headless-runs/last.tsv`) et durée murale (ligne `DUREE`). Avec 16 processus, la durée murale tend vers le plus long contrôle : agir sur la section « Prompt 06 » de `contrat-audit.md`, dans l'ordre des durées mesurées.
- Leviers permis : scinder un contrôle en contrôles indépendants dont l'union garde **toutes** les assertions et tous les seuils (par véhicule, par surface, par cas) ; charger une fois par processus ce qui sert plusieurs fois (`Lazy`) ; supprimer un calcul refait à l'identique dans le même contrôle. Interdits : raccourcir une simulation qui change la grandeur vérifiée, retirer un véhicule ou un cas, cache entre passes.
- Chaque scission ou fusion : une ligne du tableau « Correspondance des contrôles » à ajouter en fin de `docs/plans/archives/56-headless-deterministe/contexte.md` (ancien libellé → nouveaux libellés, assertions conservées).
- Réglages à mesurer (deux passes chacun, retenir le plus rapide à verdicts et empreintes identiques) : `RG_JOBS` par défaut (`ProcessorCount`, `ProcessorCount/2`, `ProcessorCount*3/4`) ; `DOTNET_TieredCompilation=0` posé par le lanceur dans l'environnement des processus de contrôle (pas du banc) : le retenir si la durée murale ne croît pas de plus de 10 % ou si une mesure d'allocation variait (compte rendu du prompt 02). Valeur retenue codée dans `SuiteRunner` (commentaire avec les chiffres).
- Scénarios d'itération : `RG_ONLY` sur les contrôles scindés (anciens fragments, vérifier par `RG_LIST=1`) ; fin de prompt : une passe complète pour la durée.
- Critère de sortie : durée murale relevée avant/après, cible atteinte ou profil des contrôles restants et de ce qu'il faudrait sacrifier (sans le sacrifier) ; aucun seuil changé.
