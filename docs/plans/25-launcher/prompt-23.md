# Prompt 23 — Documentation et contraintes d'architecture

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-documentation.md](contrat-documentation.md).

- Objectif et périmètre : tout le contrat : règles de `docs/ARCHITECTURE.md` réécrites avec leur contrôle ; nouveaux contrôles (« frontière : client image seule » dans `FrontiereScenarios.cs` ; un seul appelant de `SetPaused` dans `ArchitectureScenarios.cs`) ; puis mise à jour de chaque document de la liste.
  - Un nouveau contrôle doit échouer sur un essai volontaire (jeton `Input.IsKeyPressed` ajouté dans un fichier du client hors `ControlsHost.cs` ; second appel à `SetPaused` dans `Host` ; essais non commités) puis réussir.
  - Aucun changement de comportement du jeu.
- Fichiers de départ : `docs/ARCHITECTURE.md` (« Modules » ~5, « Règles » ~27, « Frontière client » ~46, « Flux d'une commande » ~69, « Threads » ~84, « Chemins de présentation » ~94, « Points d'extension » ~109, « Couplages à surveiller » ~120), `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, `ArchitectureScenarios.cs`, puis les documents du contrat (titres par grep).
- Scénarios d'itération : `RG_ONLY=frontière|architecture` ; fin de prompt : `python -I tools/check_docs.py`, `RG_ONLY=frontière|architecture`, recherches de la section « Contrôles de fin de prompt » du contrat.
- Critère de sortie : contrôles verts et recherches vides ; liste des documents modifiés dans le compte rendu.
