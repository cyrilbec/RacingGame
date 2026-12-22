# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Objectif : banc, documentation, validation complète, archivage. Pas de nouvelle fonctionnalité.
- Banc obligatoire (hôte modifié) : commande de la section « Validation » d'`AGENTS.md` avec `--bench`, un contrôle à la fois ; signaler tout `AVERT` de cadence.
- Documentation : `src/clients/RacingGame.Client.Unreal/README.md` (une ligne par fonction portée, ses interrupteurs, retrait des « non porté ») ; `src/RacingGame.Host/README.md` (FrameView 13, API 17, 33 exports : déjà mis à jour par le prompt 11, vérifier) ; `docs/portage-moteur.md` (version d'API, shaders portés) ; matrice de parité de `docs/plans/archives/clients-affichage-seuls.html` si elle est versionnée.
- Validation : `./tools/unreal/prepare.ps1` sans rien d'absent, puis suite headless complète et `./tools/verify-quick.ps1 -Client all` depuis la racine du worktree. Une correction délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : liste des essais en jeu restants par fonction (Unreal : Porsche 992 Cup et Mercedes-AMG GT3, Imola, Sebring et Long Beach, sec et pluie), et les lignes classées « sans objet » avec leur raison.
