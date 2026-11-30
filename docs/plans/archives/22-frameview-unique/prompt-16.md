# Prompt 16 — Simulations de présentation

Modèle : Sonnet, thinking medium (transcriptions fidèles de formules existantes ; équivalence au bit près vérifiée par scénario)

Contrats à lire : [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : transcrire côté hôte les simulations de `Physics/Presentation`, `Dashboard` et `Track` que le client utilise encore.
  - Types : `DriverBodyDynamics`, `KeychainPendulumDynamics`, `WindowNetDynamics`, `WindscreenWater`, `WindscreenDrops`, `DashboardLightsEngine`, `SkidMarkQueue`, `TrackRubberState` et leurs dépendances.
  - Transcription fidèle : mêmes formules, même ordre, mêmes unités. Le résultat est publié par l'hôte (`FrameView`, `HostBuffers`) ou, si le type ne dépend que de types de `Host`, calculé dans le client.
  - Tests d'abord : « frontière : équivalence simulations » : une trajectoire par simulation, égale au bit près aux valeurs relevées avant déplacement puis figées en constantes.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleDriverMotion.cs`, `Vehicle/VehicleKeychain.cs`, `Track/RubberOverlay.cs` ; trouver les autres par grep des types ci-dessus dans `src/RacingGame.Client`.
- Ne pas toucher au solveur `RacingGame.Physics` ni à `fingerprints/solver.json`.
- Cliquet : retirer les lignes de ces types ; il ne doit jamais augmenter.
- Scénarios d'itération : `RG_ONLY=frontière|simulations` ; fin de prompt : headless complet, build client.
- Critère de sortie : ces lignes disparaissent du cliquet, scénarios verts, empreinte inchangée, 0 octet par `Tick`.
