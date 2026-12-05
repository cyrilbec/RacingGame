# Prompt 15 — Finalisation et essai en jeu

Modèle : Haiku, thinking low

- Documentation : `docs/ARCHITECTURE.md` (section utile), README de `Track`, `content/vegetation`, client Unreal, `Physics.Headless`.
- Validation de fin de plan selon `AGENTS.md` : suite headless complète, `./tools/verify-quick.ps1 -Client all -ImportAssets`, banc `--bench` (cadence et coût du pas ; tout `AVERT` est signalé).
- Échec : corriger ; code délicat confié à un sous-agent `sonnet`.
- `./tools/unreal/prepare.ps1` sans rien d'absent avant de proposer l'essai.
- Essai à demander (Sebring, Godot puis Unreal) : Orage puis Calme ; rafales, branches, cartes au sol, haie au passage d'un peloton, voiture poussée au volant ; couper chaque interrupteur ; images par seconde en Haut avec tout actif.
- Après accord : copier les GLB régénérés vers le dossier des ressources (procédure de `content/vegetation/README.md`), puis checklist de fin de plan de `docs/plans/README.md`.
