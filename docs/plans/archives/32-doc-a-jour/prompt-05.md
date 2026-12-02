# Prompt 05 — README du banc headless : prose par domaine et catalogue

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-redaction.md](contrat-redaction.md), [contrat-catalogue.md](contrat-catalogue.md).

- **Objectif** : `src/RacingGame.Physics.Headless/README.md` passe de 14 100 à 6 000 mots au plus. Plus aucune section ne dépasse 800 mots.
- **Ce qui reste** : « Exécuter et diagnostiquer » (avec `RG_LIST` et `CATALOGUE.md`), puis une section par domaine. Chaque domaine garde ce que le libellé d'un contrôle ne dit pas : seuils et leur raison, scénarios de référence, traces produites. Chaque section renvoie à `CATALOGUE.md`.
- **Ce qui part** : les tableaux qui reprennent un contrôle par ligne avec son libellé (le catalogue les remplace), l'historique (« retiré », « supprimée », plans, prompts) et les doublons de la doc des modules (on garde un lien vers la section source).
- **Seuils** : une valeur de seuil n'est pas perdue. Le décompte des nombres suit le contrat, mais on accepte la baisse due aux libellés retirés s'ils figurent dans `CATALOGUE.md`. Le compte rendu donne le nombre de valeurs retrouvées dans le catalogue.
- **Liens entrants** : `check_docs.py` signale les ancres de ce README devenues absentes ; les corriger dans les fichiers qui les visent.
- **Validation** : `python -I tools/check_docs.py` sort à 0, sans avertissement `section` pour ce fichier. Pas de build.
- **Compte rendu** : mots avant et après, plus grosse section, liens entrants corrigés.
- **Critère de sortie** : commit `docs(plan 32): prompt 05 README du banc`.
