# Prompt 01 — Inventaire mesuré des clés lues par Godot

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-description.md](contrat-description.md).

- Préalable : `git rebase <branche de campagne>` ; le plan 71 doit y être intégré (`tools/unreal/rg_scene.py` présent, `RG_API_VERSION` 16), sinon `Bloqué (dépendance : plan 71)`. Aucune version d'API n'est utilisée par ce plan.
- Objectif : remplacer le tableau de `contrat-inventaire.md` par la liste mesurée, une ligne par clé (classes P, V, R, D, O de `contrat-regles.md`, lot, équivalent Unreal), puis ajuster `contrat-description.md` (retirer les clés R et O, ajouter une clé trouvée en plus, garder les noms existants). Aucun code du dépôt n'est modifié.
- Mesure par scripts jetables (dossier d'agent, rien de commité ; un script qui lit un `.glb` n'affiche que les noms retenus) : (1) clés et sous-clés de chaque `content/stages/*/materials_look.json` (`python -I`) ; (2) lectures de Godot : grep `materials_look|SurfaceFamilies.FileName|ReadLookObject|new Regex|PackageDirectory` dans `src/clients/RacingGame.Client.Godot/{Track,Assembly,Vehicle}` hors `obj/` et `bin/`, une ligne par lecture (section « Lectures hors table ») ; (3) pour chaque clé V ou R : le paramètre équivalent côté Unreal (grep dans `tools/unreal/rg_*materials.py`, `rg_grass.py`, `import_content.py`, `src/clients/RacingGame.Client.Unreal/Source`), fichier et fonction, ou « aucun » ; (4) pour `hiddenNodes` et `flagNodes` de chaque circuit : noms de nœuds avec maillage du GLB retenus par l'expression, et présence des caractères `. : / @ " %` que l'import assainit (section « Noms de nœuds »).
- Arbitrage : appliquer la grille de `contrat-regles.md` ; une clé R porte une raison d'une ligne ; plus de 8 champs dans un lot : déplacer l'excédent au lot suivant ; lot vide : l'écrire.
- Compte rendu (5 lignes) : nombre de lignes par classe et par lot, clés R avec raison, noms de nœuds assainis (nombre), clés O, questions ouvertes pour l'utilisateur.
- Critère de sortie : chaque clé de chaque `materials_look.json` apparaît une fois dans l'inventaire ; `python -I tools/check_plans.py` sans erreur ; commit des seuls `contrat-inventaire.md` et `contrat-description.md`.
