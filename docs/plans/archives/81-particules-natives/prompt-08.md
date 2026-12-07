# Prompt 08 — L'hôte place les gerbes de proue et de jet

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md), [contrat-placement.md](contrat-placement.md).

- Objectif : `ParticlePublisher` publie aussi `SprayBow` et `SprayJet` pour toutes les voitures (section « Gerbes » de contrat-placement), après les pneus du joueur ; scénarios étendus d'abord, code ensuite.
- Fichiers de départ :
  - `src/RacingGame.Host/Presentation/ParticlePublisher.cs` (prompt 04).
  - Nombres : `EffectsPublisher.PublishSpray` l.203 (`fx.SprayBowSpawns`, `SprayJetSpawns`, index `4c + w`) ; ne pas les changer.
  - Centres de roue des adversaires en repère moteur : là où l'hôte pose `FrameView.Opponents[i].Body` (`OpponentPublisher`, liste des publieurs `GameHost.Tick.cs` l.28) ; s'il n'a que la caisse, centre de caisse + ancrages de roue de la description du véhicule (ce que lit `rg_host_vehicle_visual`) ; rayons : `Configure(car, …)` depuis `SessionInfo` à la composition (adversaires compris).
  - Caméra : position de caméra de la vue (`FrameView.Camera`), portée 80 m ; `SprayCarView.Velocity` l.136 de `FrameView.cs` (m/s, axes moteur).
  - Modèle à recopier : `src/clients/RacingGame.Client.Godot/Gameplay/SprayView.cs` l.137-178.
- Scénarios : dans `ParticuleScenarios.cs`, nouveau `Gerbes` — « particules : gerbes (proue et jet, toutes voitures, portée) » : deux voitures (joueur, un adversaire) dont une à 100 m de la caméra (aucune particule pour elle), nombres = `SprayBowSpawns`/`SprayJetSpawns` ; origines exactes à 1e-4 m (formules du contrat), `|V - k·base|` borné par `0,15·|base|·√3·0,5` et `k ∈ [0,85 ; 1,15]` ; `SprayPuffSpawn == 0` → aucune gerbe ; et dans `Reperes`, un cas de gerbe Godot contre Unreal. Écrire ces cas avant le code ; ne pas modifier les cas existants ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=particules :|gerbe|natif : particules` ; fin de prompt : suite headless complète.
- Critère de sortie : cinq « particules : » verts, suite complète verte ; aucun client modifié.
