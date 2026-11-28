# Prompt 09 — Validation complète et cohérence

Modèle : Haiku, thinking low

1. Sur `feature/gomme-piste` fusionnée : `./tools/verify-quick.ps1` complet (`AGENTS.md`, « Validation » ; `-ImportAssets` si de nouvelles ressources sont à importer), puis filtrer le journal sur `FAIL|error`.
2. En cas d'échec : vérifier s'il est préexistant (`git stash` ou branche `main`), sinon rendre compte du scénario et de l'erreur, sans corriger.
3. Vérifier que chaque doc citée dans les prompts a bien été modifiée (`git diff --stat main`) et que `tools/README.md` liste l'outil du prompt 03.
4. Compte rendu : résultats, échecs, essais en jeu restants (traces au freinage bloqué, ABS, dérive, sur vibreur ; gomme visible ; sensation d'adhérence sur la trajectoire et sur les billes ; pluie).
5. Fin de prompt : passer ce prompt à `Fait` dans l'index, commit, puis déplacer le dossier du plan avec `git mv` vers `docs/plans/archives/`, corriger les liens, et commit (`docs/plans/README.md`, « Fin de prompt et fin de plan »).
