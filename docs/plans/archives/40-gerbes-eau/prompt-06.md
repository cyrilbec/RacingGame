# Prompt 06 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète avec Godot, archivage. Aucune fonctionnalité nouvelle.
- Documentation :
  - `docs/ARCHITECTURE.md`, « Chemins de présentation » : ligne « Gerbe d'eau » (solveur → `OpponentState`/télémétrie → `SprayPublisher`/`SprayPlume` → `FrameView.SprayCars`, `SprayPuffs`, `WindscreenSprayKgPerM2PerS` → `SprayView`, `WindscreenRain`) ; corriger la phrase sur les émetteurs de `VehicleTireEmissions` (plus de gerbe).
  - `src/RacingGame.Host/README.md`, « Présentation (Host/Presentation) » : paragraphe `SprayPlume` (trois composantes, bouffées, pare-brise) et renvoi à `docs/plans/archives/40-gerbes-eau/contexte.md` pour les sources.
  - `docs/tire-model.md`, « Émissions » : une phrase : la gerbe publiée est répartie par l'hôte (`SprayPlume`).
- Validation : `./tools/verify-quick.ps1` complet. Échec dans le code du plan : correction confiée à un sous-agent `sonnet` ; échec préexistant (vérifier sur `main`) : le signaler sans le corriger.
- Archivage : procédure de `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Compte rendu : essais en jeu restants (prompts 04 et 05) et constantes de `SprayPlumeSettings` à régler selon le ressenti (`MistFractionMax`, `MassDecaySeconds`, `ExtinctionM2PerKg`).
