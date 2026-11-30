# Prompt 07 — Défaut visible et échecs du menu

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-defaut.md](contrat-defaut.md).

- **Objectif et périmètre** : section « Client » du contrat. Bandeau de défaut, et `catch` élargis du menu.
- **Fichiers de départ** :
  - `src/RacingGame.Client/RacingGameRoot.cs` : `_Process` l.215-255, vidage des événements ~l.227 ;
  - `src/RacingGame.Client/Gameplay/MinimalHud.cs` : `PresentHud` ~l.304 ;
  - `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs` : ~l.285-303 et ~l.305-335.
- Retirer de `ReadElsewhere` dans `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` ce que le prompt 06 y a ajouté pour `Health`.
- Le bandeau n'alloue pas par image : texte composé une seule fois, à la réception.
- **Scénarios d'itération** : `RG_ONLY=frontière` ; fin de prompt : headless complet, puis `dotnet build src/RacingGame.Client -c Release` (code de retour seul).
- **Critère de sortie** : scénarios verts ; client compilé.
