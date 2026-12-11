# Prompt 04 — Générateur : classification mobile, profil panneau, mode mobile seul

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-generateur.md](contrat-generateur.md).

- Objectif : implémenter dans le générateur la classification par règles lexicales et de taille, le lien automatique des candidats retenus, le profil `sign-panel` et l'option `--families mobile`, avec le rapport de comptes du contrat.
- Fichiers de départ : `tools/content/trackside/pilot_inventory.py` (`family()` ~34-42, `associate()` ~173-208), `build_physics_pilot.py` (`cone()` ~68-84, `validate_profile()` ~152, `apply_corrections()` ~177-255, `main()` ~263-307), `tools/content/trackside/test_physics_pilot.py`, `lots/sebring_physics.json`.
- Tests : étendre `test_physics_pilot.py` : un cas par classe (retenu, rejeté par taille), mode mobile seul sans `rigid` ni `tireBarrier`, profil `sign-panel` validé.
- Non-régression : le lot Sebring actuel, sans `--families`, régénère un manifeste dont les 8 objets actuels sont inchangés (comparaison des champs physiques) ; seuls les nouveaux mobiles s'ajoutent.
- Ne pas écrire les manifestes des circuits (prompts 05 et 06).
- Scénarios d'itération : tests Python du dossier, `RG_ONLY=bord de piste|mobiles bord de piste`.
- Critère de sortie : tests Python verts ; Acquis : nom exact de l'option, des fonctions ajoutées et du profil.
