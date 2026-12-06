# Prompt 16 — Registre des rangs

Modèle : Haiku, thinking medium (données seules ; Sonnet si `verify-vegetation` exige une tolérance).

Contrats à lire : [contrat-essences.md](contrat-essences.md).

- Objectif : inscrire d'un coup, à la fin de `content/vegetation/species.json`, les 8 essences dans l'ordre `canary_palm` (`palm`, `fronds.png`, `fronds_n.png`), `ficus`, `jacaranda`, `eucalyptus`, `loblolly_pine`, `tulip_poplar`, `sweetgum`, `hickory` (`broadleaf`, `leaves.png`, `leaves_n.png`), toutes avec `"fixedCardNormals": true` et `"alphaMipScale": 0.04`. Les rangs sont ainsi figés pour les prompts parallèles.
- Fichiers de départ : `content/vegetation/species.json`, `tools/godot/verify_vegetation.gd` (contrôle des essences et des `.import`, ~l. 22-31), `tools/content/blender/vegetation/build.py` (`SPECIES`, `KINDS`).
- Si `verify-vegetation.ps1` ou un lecteur du registre échoue parce qu'une essence inscrite n'a pas encore de dossier, le faire ignorer ces essences tant qu'aucun arbre de `vegetation.json` ne les utilise (condition : dossier `content/vegetation/<id>/` absent), sans affaiblir le contrôle des essences présentes.
- Scénarios d'itération : `python -I tools/check_plans.py` ; contrôle : `./tools/godot/verify-vegetation.ps1 -Stages sebring` (importé et GLB présents) ; sinon l'indiquer.
- Critère de sortie : registre à 16 entrées, rangs 8 à 15 dans l'ordre ci-dessus ; commit.
