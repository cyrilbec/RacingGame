# Prompt 02 — Retraits validés

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-retraits.md](contrat-retraits.md).

- **Préalable** : si la première ligne de `docs/plans/125-refonte-tests-nettoyage/retraits.md` n'est pas `Validé : oui`, s'arrêter avec `Bloqué (attente de validation de retraits.md par l'utilisateur)`, sans rien modifier.
- **Objectif** : appliquer chaque ligne de `retraits.md`, dans l'ordre des tableaux, selon son Action :
  - `supprimer` : le fichier ou le membre, son enregistrement dans `Registres/` ou `Program.cs`, ses données, ses citations dans les `.md` (colonne « Docs à corriger ») et dans `tools/rg-only-map.txt` ;
  - `rebrancher` : un `c.Run` dans le registre du domaine (fichier de `Registres/` dont le nom correspond au thème), avec un libellé au format des voisins. S'il échoue, le retirer, passer la ligne en `supprimer` et le signaler ;
  - `corriger` :
    - `doc` : retirer ou remplacer le symbole absent ;
    - `stabilité` : utiliser `HeadlessEnvironment.UniqueName` ;
  - `brancher` et `garder` : rien dans ce prompt. Les tests Python à brancher sont seulement listés dans le compte rendu (prompt 08).
- **Fichiers de départ** : ceux que cite `retraits.md`, rien d'autre.
- **Validation** :
  - build Release de `src/RacingGame.Physics.Headless` ;
  - `RG_ONLY` sur les registres touchés (fragments des libellés voisins) ;
  - `python -I tools/check_docs.py` sans erreur ;
  - `./tools/rg-only-from-diff.ps1 -Check`.
- **Liste de référence** : écrire `controles-apres-retraits.txt` (même format que `controles-avant.txt`). Son écart avec `controles-avant.txt` doit être exactement les libellés supprimés ou rebranchés : le compte rendu donne les deux nombres.
- **Critère de sortie** : commit `test(plan 125): retraits validés`.
