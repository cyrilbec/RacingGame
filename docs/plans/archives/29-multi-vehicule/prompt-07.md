# Prompt 07 — Grille d'adversaires IA

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-adversaires.md](contrat-adversaires.md).

- **Objectif et périmètre** : section « IA » du contrat : `GridSpawns.Behind`, un `AiDriver` par adversaire sans pilote, et le scénario « grille IA ». Pas d'évitement.
- **Fichiers de départ** :
  - `src/RacingGame.AI/AiDriver.cs` : constructeur l.12-31, `GetCommand` l.80 ;
  - construction existante d'un `AiDriver` dans `src/RacingGame.Physics.Headless/ReplayScenarios.cs` (`RecordLap` ~l.476-510) ;
  - `src/RacingGame.Session/Hosting/SessionComposer.cs`.
  - Le parcours et la pose de départ viennent de `StageSetup`. Chercher dans `src/RacingGame.Session/Hosting/` la propriété qui donne le couloir.
- **Scénarios d'itération** : `RG_ONLY=adversaires|collisions|AI` ; fin de prompt : headless complet.
- **Critère de sortie** : « adversaires : grille IA » vert.
