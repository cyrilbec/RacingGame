# Prompt 09 — Gel de l'ancienne suite

Modèle : Haiku, thinking medium

- **Objectif** : empêcher la suite headless de grossir d'ici les plans 2 et 3.
  - Créer `src/RacingGame.Physics.Headless/gel.txt`. Il commence par deux lignes de commentaire `#` (« Suite gelée par le plan 125 : un contrôle ajouté exige sa ligne ici et une justification dans le commit ; les nouveaux tests vont dans tests/ dès le plan 2. »), puis contient la liste `RG_LIST=1` actuelle, suite et banc confondus, triée en ordre ordinal, un libellé par ligne.
  - `CheckRegistry.Add` lit ce fichier une fois (chemin par `[CallerFilePath]` comme `TunedCheck.MarkerPath` le faisait, sinon à côté du binaire), et lève `InvalidOperationException("contrôle hors gel (gel.txt) : <libellé>")` pour un libellé absent. Fichier absent : aucune vérification.
  - Ajouter `c.Run("gel : gel.txt égal au registre", …)` dans `Registres/OptionsAndLinkChecks.cs`. Il échoue en listant les lignes de `gel.txt` qui ne sont plus enregistrées. Ce contrôle est lui-même dans `gel.txt`.
  - `gel.txt` est copié à côté du binaire (élément `None` du csproj).
- **Docs** :
  - `docs/regles-agents.md`, « Scénarios et seuils », première puce : « La suite headless est gelée (`gel.txt`) : un comportement nouveau ou corrigé se prouve d'abord par un contrôle existant ; un ajout exige sa ligne dans `gel.txt` et une justification dans le commit. » ;
  - `docs/plans/README.md`, section « Conventions » : une puce « Preuve d'un prompt : contrôles existants d'abord ; un nouveau contrôle n'est admis que pour un comportement non couvert, sous les règles du gel. »
- **Validation** :
  - build Release ;
  - `RG_LIST=1` passe ;
  - un libellé temporaire ajouté puis retiré dans un registre provoque l'exception (le dire, sans le commiter) ;
  - `RG_ONLY="gel :"` ;
  - `python -I tools/check_docs.py` ;
  - `python -I tools/check_plans.py`.
- **Critère de sortie** : commit `test(plan 125): gel de la suite headless`.
