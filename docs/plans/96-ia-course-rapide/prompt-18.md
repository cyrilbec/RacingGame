# Prompt 18 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Aucune nouvelle fonctionnalité.
- Docs : `src/RacingGame.AI/README.md` (données précalculées, persona, couche tactique, commande `--ai-precompute`), `src/RacingGame.Launcher/README.md` (section « Course rapide », « Force de l'IA »), `src/RacingGame.Host/README.md` (vue de course), `docs/contrat-client.md` (`RaceView`, `RaceInfo`), `docs/ARCHITECTURE.md` si une règle a changé, `content/stages/README.md` (dossier `ai/`).
- Validation : suite headless complète puis `./tools/verify-quick.ps1 -Client all` depuis la racine. Échec de code délicat : sous-agent `sonnet` demandé explicitement.
- Archivage et liste d'essais en jeu selon `docs/plans/README.md` (fin de plan). Essais : Mercedes AMG GT3 / Sebring, course rapide 5 tours contre 11 IA de forces 80 à 100 %, dans Godot puis Unreal (`./tools/unreal/prepare.ps1` d'abord) : feux, départ, dépassements, défense, dégâts des IA, classement, résultats ; pratique avec adversaires à la force globale.
- Critère de sortie : tout vert, plan archivé.
