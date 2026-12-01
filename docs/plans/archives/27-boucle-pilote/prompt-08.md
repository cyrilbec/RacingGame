# Prompt 08 — Enregistrement des tours du joueur

Modèle : Sonnet, thinking high (0 allocation, échange entre threads)

Contrats à lire : [contrat-enregistrement.md](contrat-enregistrement.md).

- **Objectif et périmètre** : enregistreur par blocs avec réserve et remise des essais finis, branchement dans `SessionComposer` et écriture par `GameHost`. Pas de liste des rejeux dans le menu.
- **Fichiers de départ** :
  - `src/RacingGame.Session/Replay/ReplayRecorder.cs` (entier, ~60 lignes) ; `ReplayFile.cs` : constructeur l.33, `Save` l.61 ; `ReplayHeader.cs` l.23-45 ;
  - `src/RacingGame.Session/Hosting/SessionComposer.cs` : requête l.10-14, résultat l.16-18, choix de la source l.45-47 ;
  - `src/RacingGame.Session/PhysicsSession.cs` : `AttemptRubber` l.84-88 (gomme au début de l'essai) ;
  - `src/RacingGame.Host/GameHost.Compose.cs` l.51 et `Start` l.88-121 ; `GameHost.Tick.cs` l.63-115 ; `src/RacingGame.Host/HostContent.cs` l.17 ;
  - modèle d'en-tête complet : `src/RacingGame.Physics.Headless/ReplayScenarios.cs` ~l.404-435 et `RecordLap` ~l.476-510.
- Les scénarios de rejeu existants ne changent pas ; `ToFile(header, spawn)` reste disponible.
- **Scénarios d'itération** : `RG_ONLY=enregistrement|Replay|frontière : équivalence rejeu` ; fin de prompt : headless complet.
- **Critère de sortie** : les trois scénarios du contrat sont verts ; le fichier écrit se recharge par `ReplayFile.Load` avec un verdict `Exact`.
