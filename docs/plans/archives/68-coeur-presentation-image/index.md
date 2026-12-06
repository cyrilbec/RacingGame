# Chantier « coeur-presentation-image » — index

Orchestrateur : Haiku, thinking low

Objectif : l'hôte calcule et publie à chaque image l'état de présentation que Godot calcule aujourd'hui (surface, HUD, écrans, météo, émissions, caméras) ; Godot ne fait plus qu'appliquer. `FrameView` 11, API C 14.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 68-coeur-presentation-image

## Règles communes

- Parallèle au plan 69 (fichiers distincts) ; ce plan s'intègre le premier dans la branche de campagne et prend la v14.
- Transcription fidèle depuis le client : mêmes formules, même ordre, mêmes constantes ; un écart voulu se signale, il ne se décide pas dans le prompt.
- Scénarios « frontière : équivalence » du prompt 02 intouchables ensuite. Publieurs sur le thread principal, jamais dans les boucles 1 000 Hz et 360 Hz.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; banc, suite complète et `verify-quick.ps1` au prompt 09.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71.
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; le plan 70 n'en change pas.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 72 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION`, `FrameView.CurrentVersion`) se vérifie sur elle.
- Une seule instance d'Unreal à la fois dans toute la campagne : les prompts Unreal des plans 69, 70 et 71 ne tournent jamais en parallèle entre eux.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.
## Contrats figés

- [contrat-socle.md](contrat-socle.md) : `IFramePublisher`, `FrameContext`, ordre dans `Tick`, versions, table `PendingPlan68`.
- [contrat-vues.md](contrat-vues.md) : sous-vues ajoutées à `FrameView`, textures et commandes nouvelles.
- [contrat-cas.md](contrat-cas.md) : règles à transcrire, sources et constantes.

## Acquis

- Prompt 01 : socle IFramePublisher/FrameContext, 6 publieurs vides, FrameView 11, API C 14 (rg_host_set_body_bounds, replay_cameras), PendingPlan68 par préfixes ; WaterFilmView = 8 floats (AccelXMps2, AccelYMps2, Dt, Wet, RainGain, FlowGain, MergeGain, ClearFilm) ; HudView.BandsPerTire = 3 ; DashSlot (18 valeurs) provisoire jusqu'au prompt 05.
- Prompt 02 : six scénarios « frontière : équivalence » (surface, HUD, écrans, météo de présentation, émissions, caméras) en échec par valeurs ; réglages internes de publieurs (FuelDensityKgPerLiter 0,745, ReplayDurationSeconds, ReplayVerdictMessage, CameraDirector.Enabled). À trancher au prompt concerné : chrono HUD de 42 octets tronqué par Utf8Text32 (élargir Stage/Weather au prompt 04 ?), Surface.Scratch = max des 4 rayures, Spawns.Debris = grains, Spawns.Grass = brins ; non couverts : plans TV, SprayPuffSpawn, GroundFieldOriginMeters, révisions herbe/ornières, carburant, Page/PageCount.
- Prompt 03 : SurfacePublisher transcrit VehicleSurfaceState et WaterFilm.Step ; Godot applique view.Surface ; Scratch = max des 4 rayures appliqué aux 4 directions (directionnalité perdue, à signaler à l'essai) ; "Surface." retiré de PendingPlan68 et 5 exceptions ZeroAllowed ajoutées dans FrontiereClientScenarios (DiscGlow RGB+Energy, WaterFilm.AccelXMps2).
- Prompt 04 : HudPublisher transcrit MinimalHud et ReplayController (0 octet par Tick) ; HudView.Stage et Weather en Utf8Text64 (HudView 588 octets, FrameView 21572, version 11) ; HostOptions.ReplayVerdictMessage ; "Hud." retiré de PendingPlan68 ; 4 exceptions ZeroAllowed (Hud.Replay*) et 6 ReadElsewhere (Dynamics.Gear, Tyres.Cells, Weather.Hud*, TireCompound) ajoutées ; températures moyennes, usure, plat, fenêtre optimale et aéro restent côté client.
- Prompt 05 : DashboardPublisher remplit DashScreen (Page/PageCount, 28 DashSlot, Delta, Wheels) ; Godot ne fait plus que dessiner ; FrameView 21844, version 11 ; page = état de l'hôte (DashboardPageNext/Previous) ; 3 ZeroAllowed (DashScreen.DeltaSeconds, DeltaPresent, Wheels.FlatSpot) et 10 ReadElsewhere ajoutés ; textes limités à 15 octets (libellé « Points de passage » reste client) ; voyants booléens lus encore côté client.
- Prompt 06 : WeatherFxPublisher transcrit CloudField, HeatHaze01, RainParticles et vitesse de caméra ; Godot applique WeatherFx ; ZeroAllowed WeatherFx.HeatHaze01 et ReadElsewhere Weather.AirTemperatureC ajoutés ; vitesse caméra utilise DeltaSeconds borné à 1/30 s (le client utilisait le delta brut) ; direction de la pluie reste calculée côté client.
- Prompt 07 : EffectsPublisher transcrit émissions de pneus, herbe écrasée, ornières et gerbes ; Godot lit EffectsView et GroundFieldTextures ; écarts au contrat : GrassDamage RGBA8 512², SoilRuts R8 1024² à 0,04 m, EffectsView 684 octets (Sheets, Clods, SprayBowSpawns, SprayJetSpawns), FrameView 22372, pool fixe de 192 tuiles par champ (la plus ancienne recyclée), pas borné à 1/30 s, filtre des gerbes à 80 m encore côté client ; 9 ReadElsewhere et 6 ZeroAllowed ajoutés ; tamponnage herbe/ornières sans scénario headless.
- Prompt 08 : CameraDirector (poursuite, postes TV tous les 250 m, embarquée) et CameraAnchorRules (capot et arrière déduits de SetBodyBounds) ; SetBodyBounds en ISO mètres dans le repère de la voiture (le contrat disait repère moteur) ; Godot envoie sa boîte, lit --replay-cams et ReplayShot ; ZeroAllowed Camera.ReplayShot ajouté (autorisé par l'utilisateur) ; PendingPlan68 vide ; non couverts : postes TV sans route de test, Plan de coupes externe d'Unreal, journal RG_REPLAYCAM.

## Prompts

- [Prompt 01 — Socle, vues vides, FrameView 11 et API 14](prompt-01.md) — Fait
- [Prompt 02 — Scénarios d'équivalence (en échec)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Surface du véhicule et film d'eau](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — HUD et libellés du rejeu](prompt-04.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 05 — Écrans de bord](prompt-05.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 06 — Météo de présentation](prompt-06.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 07 — Émissions, gerbes, herbe écrasée et ornières](prompt-07.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 08 — CameraDirector : capot, arrière et caméras de rejeu](prompt-08.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 03, 04, 05, 06, 07, 08
