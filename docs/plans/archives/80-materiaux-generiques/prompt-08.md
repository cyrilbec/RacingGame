# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Documentation : `docs/ARCHITECTURE.md` (vocabulaire de description, garde-fou d'énumérations), README des clients, historique des versions d'API (v20), skill `import-circuit`.
- Validation : suite headless complète, `./tools/verify-quick.ps1 -HeadlessOnly`, `./tools/unreal/build.ps1`. Pas de Godot (campagne). Échec : sous-agent `sonnet` demandé explicitement, scénarios intouchables.
- Essai final (fin de campagne, `artifacts/campagne/clients/essai-final.md`) : sous Godot puis Unreal (`./tools/unreal/prepare.ps1` d'abord), les 5 spéciales : coulures et dalles (sebring), murs et affiches (imola, road_atlanta, daytona, long_beach), sols et herbe, eau, jets et luminaires (long_beach), drapeaux, ombres sous les ouvrages, végétation.
- Archivage selon `docs/plans/README.md`.
