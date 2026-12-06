# Prompt 15 — Finalisation

Modèle : Haiku, thinking low.

- Documentation : ligne `check_flore.py` et règle « essences du lieu réel » dans `content/vegetation/README.md` (liste des 8 essences ajoutées et leur lieu) ; `tools/content/blender/vegetation/README.md` si ce n'est pas fait ; `content/stages/README.md` (essences de chaque circuit).
- Skill `import-circuit` : citer `python -I tools/content/check_flore.py --stage <id>` dans la porte V6 de `.claude/skills/import-circuit/portes.md` et au critère de réussite de `modele-plan/prompt-05.md`, et préciser que le prompt 05 de l'import ajoute son circuit à la table de `check_flore.py`.
- Validation : suite headless complète (`AGENTS.md`), `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si des ressources restent à importer), `python -I tools/check_plans.py`. Échec : sous-agent `sonnet` pour corriger.
- Archivage : `git mv` du plan vers `docs/plans/archives/`, liens corrigés, commit.
- Signaler la collision de rang de `species.json` avec le plan 66 si elle s'est produite, et la liste des essais en jeu : Long Beach (palmiers, ficus, eucalyptus, jacaranda, absence d'essences de Floride), Road Atlanta (pins à encens, tulipiers, liquidambars, caryers), Sebring et Daytona (sabals).
