# Prompt 04 — Arbres 3D

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-arbres.md](contrat-arbres.md).

- Objectif : produire `content/stages/long_beach/vegetation.json` qui remplace les seuls arbres en cartes (section « Production » du contrat), avec les essences existantes ; les palmiers et pins 3D du mod restent. Aucune essence nouvelle, aucun travail Blender.
- Préalable : règle `R2` dans les « Acquis » du prompt 03 et chaque matériau de `cardMaterials` présent dans la table « Matériaux en cartes » ; sinon `Bloqué` avec l'inventaire, sans changement.
- Code (`extract` ~216) : les trois clés `weldCards`, `cardSpecies` à `null`, `clearanceM` du contrat, sans effet quand elles sont absentes ; `clearanceM` écrit dans `vegetation.json` seulement s'il est dans la config.
- Config `tools/content/assetto_corsa/vegetation/long_beach.json` : copie exacte du contrat. Lancer avec `--report artifacts/vegetation/long_beach/report.json --sheet artifacts/vegetation/long_beach/sheet.png`, regarder la planche une fois (feuillus de l'atlas mixte en chênes, palmiers en `washingtonia`/`sabal`). Écart de plus de 5 % au « Résultat attendu » du contrat : chercher la cause avant de continuer.
- `tools/godot/verify_vegetation.gd` (~60) : demi-largeur du couloir = `clearanceM` de `vegetation.json` s'il existe, sinon celle de `rubber`.
- Ajouter le job `verify_vegetation.gd` de `long_beach` dans `tools/verify.ps1` (~401), sur le modèle de celui de Daytona.
- Tests ajoutés : étoile de cartes soudée en un arbre avec `weldCards` (deux sans) ; `cardSpecies` à `null` classé par `thresholds` ; `clearanceM` garde un arbre que la demi-largeur de `rubber` retirerait et apparaît dans `vegetation.json` (absent sans la clé).
- Sortie de Sebring identique (régénérer dans `artifacts/`, comparer octet à octet au blob git : `git show HEAD:content/stages/sebring/vegetation.json`). Daytona : échec préexistant du contrôle d'asphalte (contrat), à signaler seulement.
- Documentation : `content/stages/README.md` « Arbres 3D » (~32-41) : champ facultatif `clearanceM` et une phrase sur les trois clés de config.
- Scénarios d'itération : tests Python `test_extract_card_trees.py` ; `verify_vegetation.gd` pour `sebring` et `long_beach` (console Godot du dépôt principal, `RACINGGAME_GODOT`).
- Critère de sortie : contrôles verts, aucune couronne dans le couloir. « Acquis » : nombre d'arbres par essence, arbres retirés, `rMaxM` < 2,5 m, ligne `VEGETATION` de `long_beach`.
