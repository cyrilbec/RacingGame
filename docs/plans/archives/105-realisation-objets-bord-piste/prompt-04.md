# Prompt 04 — Publication des poses et des états

Modèle : Haiku, thinking medium

- Précondition : prompts 02 et 03 Faits.
- Publier via `RacingGame.Host.Contract` les identifiants et liaisons visuelles, les poses, la compression des segments et l'état intact ou cassé des panneaux avec leurs pièces actives.
- Fichiers de départ : `src/RacingGame.Host.Contract/` (types `FrameView`, `HostBuffers`, `SessionInfo`) et `src/RacingGame.Host/` (construction de frame), à confirmer par les symboles précis validés par les scénarios 02/03.
- Définir les données de session et celles de frame, leurs unités, la durée de lecture des buffers et les identifiants parent/pièce. Publier les poses et états du même pas. Chaque membre d'interface publique reçoit `[NativeExport]`. La logique reste dans le cœur.
- Scénarios : pose identique entre voitures dans une frame, ordre stable, absence d'objet dynamique pour les circuits non configurés, reset et réutilisation des buffers sans allocation dans le pas.
- Garder tous les scénarios de frontière et garde-fous intacts. `RG1003`, `RG1005`, G1-G7 doivent rester satisfaits.
- Scénarios d'itération : `RG_ONLY=<fragments du diff>` ; fin de prompt : headless ciblé via `./tools/rg-only-from-diff.ps1`.
- Critère de sortie : les poses sont disponibles uniquement par le contrat public, sans violation frontière ni allocation temps réel nouvelle.
