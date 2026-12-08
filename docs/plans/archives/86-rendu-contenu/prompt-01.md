# Prompt 01 — Sondes : tessellation et Poly Haven

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-sondes.md](contrat-sondes.md).

- Préalable : le plan 82 doit être intégré à `racinggame-github/main` (`docs/plans/archives/82-reglages-graphiques` présent) ; sinon `Bloqué (information manquante : plan 82 non intégré)`. Fusionner `racinggame-github/main` dans la branche du plan (`--no-ff`), puis préparer le worktree : `tools/content/link-content.ps1`, `tools/content/sync-assets.ps1 -Target <worktree>`, `tools/unreal/prepare.ps1` (doit finir sans rien d'absent).
- Objectif : remplir S5 et S6 de `contrat-sondes.md` (résultat, preuve, noms exacts). Rien d'autre n'est modifié dans l'arbre suivi.
- S5 : script Python d'éditeur dans `artifacts/plan86-sondes/` (`UnrealEditor-Cmd -run=pythonscript`) qui crée dans `/Game/Developers/Plan86/` un plan Nanite subdivisé, un matériau Substrate avec déplacement par texture de bruit, puis capture par `tools/unreal/capture-track-render.ps1` ou un niveau de test (`-ExecCmds`) avec et sans la variable d'activation ; noter les noms de propriétés Python exacts (matériau et `StaticMesh`). Supprimer `/Game/Developers/Plan86/` à la fin.
- S6 : requêtes HTTP sans identifiant ni en-tête personnel (agent générique) ; noter la forme des réponses `/assets`, `/files/<id>` (clés des cartes et des résolutions).
- Exclusif : fenêtre.
- Scénarios d'itération : aucun.
- Critère de sortie : S5 et S6 `positive` ou `négative` avec preuve ; commit de `contrat-sondes.md` seul.
