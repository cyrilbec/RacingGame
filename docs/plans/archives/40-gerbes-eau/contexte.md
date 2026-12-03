# Chantier « gerbes-eau » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-03)

- **Symptôme** : sous la pluie, seule la voiture du joueur émet des nuages de gerbe, depuis le point de contact (`VehicleTireEmissions`, émetteur `TireSpray`, 0,9 s). Aucune gerbe chez les adversaires, aucun nuage de traîne, et le pare-brise du suiveur ne reçoit que la pluie (`WindscreenRain.cs` ~150 passe `0f` comme gerbe).
- **Réussi si** : scénarios « gerbe : … » verts (répartition, bouffées, concentration, pare-brise, publication des adversaires) ; en jeu, Porsche 992 sous forte pluie (Imola, 10 adversaires) : derrière une voiture à 2–10 m, le nuage de traîne réduit nettement la visibilité et mouille le pare-brise au point de rendre les balais nécessaires ; à 50 m, gêne faible ; ralenti ou vue extérieure : vague d'étrave aux roues avant, jet arrière qui retombe en moins d'une seconde.
- **Priorité** : visibilité réaliste ; coût GPU borné (512 bouffées publiées, niveau de détail à la distance).
- **Hors périmètre** : rendu Unreal (les données sont publiées pour lui, l'en-tête natif est régénéré) ; brouillard sur la piste, buée ; projection d'eau sur la carrosserie ; son de la gerbe adverse.

## Faits établis (2026-12-03)

- Physique : `TireEmissionModel.Step` calcule la gerbe `ρ_w·h·l·V` par roue (`TireEmissionRates.WaterSprayKgPerS`) ; profondeur par roue dans `WheelTelemetry.WaterDepthMeters` (`VehicleSimulator.cs` ~408). Joueur : cumuls dans `FrameView.Tyres.Emissions` (bit 7 de `Presence`).
- Adversaires : `PhysicsSession.CollectOpponents` (~294) → `OpponentState.From(VehicleStepResult)` ; `VehicleStepResult` (`IVehicleStepSource.cs` ~26) ne porte aucune émission. `OpponentPublisher` (Host) n'écrit que caisse et roues.
- Host : `GameHost.Tick.cs` ~112 appelle `_opponentPublisher.Fill`, ~116 `_weatherPublisher.Fill`. Procédure d'ajout de champ : `src/RacingGame.Host/README.md`, « Ajouter un champ à FrameView » (version, en-tête natif, « champs consommés »).
- Pare-brise : `WindscreenWater.Step(..., sprayKgPerM2PerS)` et `WindscreenDrops.Step` acceptent déjà une gerbe en kg/m²/s ; personne ne la fournit.
- Pas de niveau de détail ni de réglage « particules » dans le client ; `EmissionParticleBudget.MaxPerFrame = 48`.
- Branche `feature/vapeur-pluie` (correctif de la vapeur, non fusionnée au 2026-12-03) modifie `VehicleTireEmissions.cs` (émetteur `TireSteam`) : à fusionner avant le prompt 04.

## Option retenue : panache calculé par l'hôte

L'hôte répartit la gerbe de chaque roue en trois composantes et suit le nuage de traîne en bouffées gaussiennes ; Godot affiche, le pare-brise lit la concentration au droit du pare-brise.

- Répartition : l'eau que les rainures évacuent (capacité `q_g`, m²/s) part dans le jet de bande ; l'excédent `h·V − q_g` forme la vague d'étrave et les vagues latérales ; une fraction fine, croissante avec le nombre de Weber aérodynamique des gouttes (fragmentation au-delà de `We ≈ 12`), devient brume entraînée par le sillage. Mécanismes : A. P. Gaylard, K. Kirwan, D. A. Lockerby, « Surface contamination of cars: A review », Proc. IMechE Part D, 2017 (étrave, vagues latérales, arrachement par la bande, brume du sillage). Capacité de drainage : ordre de grandeur des pneus pluie de course (plusieurs dizaines de L/s par pneu à haute vitesse).
- Traîne : bouffées gaussiennes (dérive freinée, diffusion turbulente, retombée exponentielle) ; profondeur optique par l'extinction de gouttes de 50 µm (`3·Q_ext/(4·ρ_w·r)`, `Q_ext = 2` → 30 m²/kg).
- Le solveur n'est pas touché : la répartition est de la présentation (règle « calcul de présentation fait par l'hôte et publié »). Seuls `VehicleStepResult` et `OpponentState` gagnent deux `Vector4` en lecture.

## Options écartées

- **A. Proportions fixes dans Godot** : rapide, mais le pare-brise du suiveur (demandé) n'a pas de concentration à lire, et Unreal devrait recopier le calcul.
- **C. Gouttes lagrangiennes dans le sillage** (méthode des études CFD, Kabanovs, Gaylard) : hors budget temps réel pour 32 voitures.

## Pré-mortem

- Nuage trop dense ou trop léger : constantes regroupées dans `SprayPlumeSettings` (contrat), réglage en jeu en finalisation avec valeurs à transmettre.
- Coût GPU à 20 adversaires : 512 bouffées publiées au plus, 3 sprites par bouffée, rien au-delà de 150 m (Godot).
- « frontière : champs consommés » : les champs de gerbe valent 0 au sec dans la session factice → exceptions listées dans le contrat de frontière.
- Empreinte du solveur : `VehicleStepResult` n'est qu'une lecture ; « empreinte » doit rester verte sans régénération.

## Décisions

- 2026-12-03 : joueur et adversaires ; pare-brise du suiveur inclus ; Godot seul, données publiées pour Unreal ; priorité visibilité réaliste (utilisateur).
- 2026-12-03 : pas de prompt « Revue » : le plan ne modifie ni le solveur ni le FFB.

## Suite

- Rendu Niagara côté Unreal à partir de `FrameView.SprayPuffs`.
- `q_g` par gomme (slick, intermédiaire, pluie) quand le manifeste portera le type de pneu.
