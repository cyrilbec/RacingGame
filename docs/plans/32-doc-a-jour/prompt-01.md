# Prompt 01 — Contrôle des docs (`tools/check_docs.py`)

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-check-docs.md](contrat-check-docs.md).

- **Objectif** : écrire `tools/check_docs.py` et `tools/check_docs_exceptions.txt` exactement selon le contrat. Ne pas encore le brancher dans `verify.ps1` (le prompt 02 s'en charge, une fois la doc corrigée).
- **Fichiers de départ** : `tools/check_plans.py`, à suivre comme modèle de style (en-tête d'usage, `main()`, codes de retour). Aucun autre fichier à lire.
- **Fonctions** : `collect_markdown(root)`, `collect_code_words(root)`, `slug(title)`, `anchors(md_text)`, `check_file(path, ctx) -> (errors, warnings)`, `main(argv)`. Il n'y a pas de dépendance externe.
- **Exceptions** : les motifs du fichier d'exceptions s'appliquent par code (`chemin`, `symbole`…). Une ligne d'exception mal formée est une erreur du script, avec un code de retour 2.
- **Vérification** : lancer `python -I tools/check_docs.py` sur l'arbre. Le résultat doit contenir chacun des « Cas de référence » du contrat (erreurs attendues présentes, aucune erreur sur les trois cas « pas d'erreur »). Copier le total des erreurs et des avertissements par code dans le compte rendu : le prompt 02 part de ces chiffres. Le code de retour est 1, ce qui est normal à ce stade.
- **Faux positifs** : un faux positif avéré (nom externe au dépôt) entraîne l'ajout d'une exception commentée. Une vraie dérive n'est jamais mise en exception.
- **Hors périmètre** : ne modifier aucun `.md` à part `tools/README.md` (une entrée d'index pour `check_docs.py`).
- **Validation** : pas de build. `python -I tools/check_plans.py` suffit.
- **Critère de sortie** : cas de référence conformes, totaux par code rapportés, commit `feat(plan 32): prompt 01 check_docs`.
