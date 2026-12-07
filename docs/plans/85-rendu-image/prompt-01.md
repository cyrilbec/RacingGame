# Prompt 01 — Sondes Unreal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-sondes.md](contrat-sondes.md).

- Préalable : le plan 82 doit être intégré à `racinggame-github/main` (`docs/plans/archives/82-reglages-graphiques` présent, `RacingRenderSettings.cpp` présent) ; sinon `Bloqué (information manquante : plan 82 non intégré)`. Fusionner `racinggame-github/main` dans la branche du plan (`--no-ff`), puis préparer le worktree : `tools/content/link-content.ps1`, `tools/content/sync-assets.ps1 -Target <worktree>`, `tools/unreal/prepare.ps1` (doit finir sans rien d'absent).
- Objectif : remplir les quatre lignes de `contrat-sondes.md` (résultat, preuve, noms exacts). Rien d'autre n'est modifié dans l'arbre suivi ; essais (scripts Python d'éditeur, `-ExecCmds`, captures) dans `artifacts/plan85-sondes/`.
- Moyens : `tools/unreal/capture-track-render.ps1 -Quality Haut -State sec` (une vue suffit) avec variables console passées par son option d'extra ou `-ExecCmds` ; `gpu.txt` pour `gpu_ms` (deux passages avec, deux sans) ; journal de l'éditeur (`UnrealEditor-Cmd -run=pythonscript`) pour S2 ; `r.NGX.DLSS.*` listés par `-ListCVars` ou `DumpConsoleCommands`.
- S2 : ne pas modifier `NS_RgParticles` du dépôt ; créer un système de test dans `/Game/Developers/Plan85/` et le supprimer à la fin.
- Exclusif : fenêtre (une seule fenêtre Unreal ou Godot à la fois).
- Scénarios d'itération : aucun.
- Critère de sortie : quatre lignes `positive` ou `négative` avec preuve ; commit de `contrat-sondes.md` seul. Acquis proposés : résultat et noms exacts de chaque sonde.
