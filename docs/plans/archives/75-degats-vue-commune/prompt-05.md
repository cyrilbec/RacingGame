# Prompt 05 — Dégâts des adversaires : constat documenté

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md) (« Dégâts des adversaires » et « Décisions utilisateur »).

- Objectif : faire passer le scénario E. Ajouter à `docs/degats.md` une section `## Adversaires` (5 lignes au plus) : « dégâts non calculés par la session » (champs mesurés de l'inventaire), `OpponentExtraView` ne porte que la surface, `DamageMode` ne vaut que pour le joueur, et « décision U2 » : calcul par la session (coût du pas, banc obligatoire, empreinte du solveur, version d'API pour publier `ZoneWeights` et `DetachedMask`), non engagé.
- Ajouter à `docs/ARCHITECTURE.md` (section « Frontière client », un seul point) : un champ publié est lu par les deux clients ou figure dans une liste de décisions utilisateur nommée (scénario « frontière : dégâts lus par les deux clients »). Vérifier `python -I tools/check_docs.py` s'il existe.
- Aucun code. Ne pas modifier les scénarios.
- Scénarios d'itération : `RG_ONLY=dégâts des adversaires|architecture`.
- Critère de sortie : E vert ; `check_docs.py` et `check_plans.py` sans erreur ; commit des deux fichiers de documentation.
