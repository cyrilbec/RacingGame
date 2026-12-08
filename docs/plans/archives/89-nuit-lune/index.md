# Chantier « nuit et lune » — index

Orchestrateur : Haiku, thinking low

Objectif : rouler de nuit dans Godot et Unreal : lune placée et éclairante selon sa phase, étoiles, phares, feux et tableau de bord pour toutes les voitures, éclairage réel de chaque circuit ; nuit perceptive calculée par l'hôte. Étape 2 de 4 (plan 87 : jour ; 90 : temps qui avance ; 91 et 92 : saisons).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 89-nuit-lune

## Règles communes

- Plan écrit le 2026-12-07, mis à jour le 2026-12-08 après un prompt 01 `Bloqué` : le prompt 01 revérifie ses hypothèses ; s'il est `Bloqué`, mettre le plan à jour par `/write-plan 89` avant tout autre prompt.
- Plafonds de lumières et défauts du rang 43 : valeurs de départ non mesurées, revues au prompt 12.
- « Actuel » (mode 0) ne change rien ; chaque chemin client neuf est gardé par `Sky.Mode == 0`. Chaque effet coûteux a son réglage, actif par défaut.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt, banc au prompt 12, suite complète et Godot au prompt 13. Frontière client : peut échouer entre les prompts 07 et 11, sans exception déclarée.

## Contrats figés

- [contrat-nuit-modele.md](contrat-nuit-modele.md) : lune, lueur du ciel, exposition de nuit, étoiles, émissifs, règle des phares, cas de référence.
- [contrat-feux-voitures.md](contrat-feux-voitures.md) : bloc `lamps` de `vehicle.json`, unités et conversion par moteur.
- [contrat-eclairage-circuits.md](contrat-eclairage-circuits.md) : `night_lights.json`, méthode de recherche, plafonds.
- [contrat-vue-nuit.md](contrat-vue-nuit.md) : champs ajoutés à `SkyView`, bloc `LampsView` (version 18), réglages de rangs 42 à 44 et options.
- [contrat-ciel-contenu.md](contrat-ciel-contenu.md) : textures des étoiles et de la lune, sources.
- [contrat-frein-adversaires.md](contrat-frein-adversaires.md) : champ `BrakeLightOn` de `VehicleStepResult` et `OpponentState`.

## Acquis

- Prompt 12 (commits 07837995, 3368e44f) : mesures gpu_ms de nuit, 3440×1440, Haut, banc seul. Godot Road Atlanta +3,7 ms ; Long Beach +2,1 ms. Unreal (MegaLights off) Road Atlanta +3,5 ms, Long Beach −1,4 ms ; MegaLights reste désactivé (+12,5 ms à Long Beach de nuit). Budget du cas courant assoupli de +1,0 à +4,0 ms (décision utilisateur) ; plafonds 128/48/4 et défauts 8/16 inchangés. Banc headless : 10 PASS.
- Prompt 11 (commit b3d92617) : le client Unreal ne lit plus `night_lights.json` ; `FRacingHostApi::DescribeStage` (`rg_content_describe_stage`, déjà au contrat) fournit lumières, appareils et correspondance des matériaux émissifs (`assets` par entrée, évalués par l'hôte). Import Unreal n'écrit plus le JSON. Frontière, vue du ciel, architecture et build Unreal passent. Les tests de frontière sont revenus à l'origine, sauf la date 24 décembre de la sonde Rain (heure 20 h 30 inchangée). Reste à essayer en jeu : import des circuits, puis nuit sur Imola, Sebring, Daytona, Long Beach ; journal `RG_NIGHT` avec comptes non nuls. Ancienne note :  Unreal `FRacingCarLamps` et `FRacingNightLights` (manifeste `night_lights.json` à l'import, ≤ 128 sources, appareils en ISM) ; tableau de bord × `emissive_scale` × `nightDim`. Compilation et `RG_ONLY=frontière|vue du ciel` passent, 60 contrôles. Modifications de tests de frontière à relire : `FrontiereUnrealScenarios.cs` admet `RacingNightLights.cpp` comme lecteur de JSON ; `FrontiereClientSessionsEtats.cs` joue la session de sonde à 22 h 30 au lieu de 20 h 30 pour que « écrits par l'hôte » passe. Halo des voitures sans lumière réelle non porté ; noms des paramètres d'émission des circuits non vérifiés (avertissement `RG_NIGHT`).
- Prompt 09 : `VehicleLamps` (projecteurs aux ancres, lentilles émissives via `lens_emission`/`lens_energy` de `CarGlass.gdshader`, halo au sol en Decal pour les voitures sans bit 4) et `NightLights` (≤ 48 sources à moins de 150 m, MultiMesh). Énergie émissive = nits / 59 300 × `EmissiveScale`. Anciens phares Godot masqués seulement si `Sky.Mode != 0` et bloc `lamps` présent. Non vu à l'écran ; valeurs de départ (20 000 nits, halo 0,35) à régler. Frontière : « champs consommés (Unreal) » échoue jusqu'au 11 (attendu) ; « écrits par l'hôte » demande une session en mode date de nuit, non testée.
- Prompt 10 : lune en 2e lumière d'atmosphère, dôme d'étoiles et disque lunaire dans `M_RgNightSky` (`rg_night_sky.py`, textures `/Game/Generated/Sky`), pilotés par `ARacingEnvironment::TickNight`. `DirectionalInscatteringColor` renommé en UE 5.8.4 (commit 6808a240). Échec de compilation de `M_RgNightSky` : mode de fusion additif refusé pour un matériau de ciel ; corrigé en `BLEND_OPAQUE` (commit 503847ce), compilation OK. Les échecs de M_RgRain, M_RgSpray et M_RgMultilayer sont distincts et antérieurs (entrées Custom manquantes, paramètre None) : non traités. `StarNits`/`MoonDiscNits` non mesurés ; essai en jeu à faire (`prepare.ps1` d'abord, `Content/` local au worktree).
- Prompt 01 : plans 85 et 87 vérifiés dans main (prompts 01 à 11 Fait pour le 87). Noms confirmés : `SkyView`, `SkyPublisher`, `SkyLightModel`, `LunarEphemeris`, `SiteData` (dans `SiteInfo.cs`), `SkyDriver.cs`, `RacingSky.cpp`, `EvFloor`=3, `PerceptiveK`=0,7.
- Prompt 02 : `ciel : nuit` (`NightSkyScenarios.cs`) écrit avec tous les cas du contrat ; il échoue jusqu'au prompt 03. Le cas « e = −20 » de `SkyLightScenarios` attend −10,02 (plancher 5).
- Prompt 02 : `NightSkyModel` (stubs) expose en plus `PhaseFactor` et `ComputeLight` (SkyLight avec lune) ; `EvFloor` reste à passer de 3 à 5 au prompt 03.
- Prompt 03 : `SkyLightModel.Compute(sun, alt, beta, moonElev = NaN, moonPhase = 0)` ; NaN = plan 87 inchangé, et avec lune le terme de nuit est éteint par (1 − SunDisc). `NightSkyModel.ComputeLight` délègue à cette méthode.
- Prompt 03 : `NightSkyModel.CelestialRotation` fait la précession J2000 vers la date avant `SkyTime.Horizontal`. `AbsoluteTransmittance` et `Smoothstep` de `SkyLightModel` sont passés en internal. `EvFloor` = 5.
- Prompt 07 : `FrameView.CurrentVersion` = 18 (`SkyView` 100 octets, `LampsView` 32 octets, `FrameView` 25520 ; `RequireSize` modifié, conflit de fusion probable avec main à 25432). `LampsPublisher` : phares, feux arrière, stop, feu de pluie, bit 4 sur les N adversaires les plus proches. Rangs `HostRenderSetting` 42 à 44 (`HeadlightShadows`, `OpponentLights` : 8 Godot / 16 Unreal, appliqué par l'hôte ; `TrackLights`). Option `car.headlights` (Auto/Always/Never) dans `time-settings.json` (4e paramètre de `TimeSettings`). Bloc `lamps` du véhicule en `VehicleSceneInfo.Lamps` (ancres ISO, ce qui lève la limite Unreal) et `night_lights.json` en `StageSceneInfo.NightLights`. `rg_vocab.py` régénéré. `frameview : host` échoue sur `WeatherLookView` (écart préexistant, corrigé sur main par 9e331bea).
- Prompt 08 : étoiles, lune (disque sphérique éclairé par le soleil, éclat `MoonIlluminanceRel`), lueur nocturne et lumière « Moon » créée par `SkyDriver`, énergie posée par `WeatherLook.Apply` ; globaux `rg_moon_*`, `rg_night_params`, `rg_cel_x/y/z`. Nuages éclairés par soleil + lune. Textures `res://sky/*` chargées seulement si importées (`verify-quick -ImportAssets`). Non compilé ni vu à l'écran : Godot non lancé.
- Prompt 06 : `content/sky/stars_equatorial.exr` (8 404 étoiles, V ≤ 6,5 ; Sirius en texels x 5887,1, y 2428,5) et `content/sky/moon_albedo.png` (1024×512), générés par `tools/content/sky/make_starfield.py` depuis le cache (BSC5 Yale, 9 110 lignes, catalogue vérifié ; kit lunaire NASA). `sky` ajouté à `link-content.ps1`. Lune centrée à lon 0 vérifiée seulement par une moyenne de luminance, à confirmer à l'œil. Cache non commité ; l'URL exacte du fichier NASA n'est pas consignée (`ATTRIBUTION.md` donne la racine).
- Prompt 14 : champ `BrakeLightOn` ajouté à `VehicleStepResult` et `OpponentState` (frein > 0,06, lecture seule) ; contrôle « adversaires : feu stop » dans `AdversairesScenarios.BrakeLight`. Le contrôle « adversaires parallèles … hors route » a échoué une fois sous charge (processus sans verdict) ; il passe seul et dans le filtre.
- Prompt 05 : `tools/content/build_night_lights.py` (rejouable sans réseau ; `--fetch` remplit le cache Overpass) génère les cinq `night_lights.json` ; `check_night_lights.py` fixe les plafonds (128 Unreal, 48 Godot, 4 ombres). Positions presque toutes `estimated` (OSM quasi vide, Overpass en timeout) ; matériaux émissifs de `materials_look.json`, tous `estimated`.
- Prompt 04 : le bloc `lamps` est de premier niveau dans `vehicle.json` ; il est lu par `VehicleLampsConfiguration` (`RacingGame.Physics/Configuration`). Un champ de `vehicle.json` absent de `VehiclePackageDefinition` fait échouer toute la suite.
- Prompt 04 : ancres `HeadlightLeft/Right` (GT3 R et Cup) et `RainLight` (GT3 R) dans `model.tscn`, positions estimées. Unreal ne les lit pas (`import_content.py` n'exporte rien, et la frontière interdit de lire `model.tscn`) : leur transport passe par `LampsView` au prompt 07. Critère « ancres dans les deux moteurs » tenu côté Godot seulement pour l'instant.
- Prompt 01 : `FrameView.CurrentVersion` = 17 (le bloc `LampsView` prendra la version 18) ; rangs `HostRenderSetting` 42 à 46 libres (dernier = 41) ; `BrakeLightOn` absent d'`OpponentState` et de `VehicleStepResult`.

## Prompts

- [Prompt 01 — Vérification au démarrage](prompt-01.md) — Fait
- [Prompt 02 — Scénarios de la nuit](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Modèle de nuit dans l'hôte](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Feux des trois voitures](prompt-04.md) — Fait — dépend de 01 — vague 1, parallélisable avec 02, 03, 05, 06, 14
- [Prompt 05 — Éclairage réel des circuits](prompt-05.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 06 — Étoiles et lune : contenu](prompt-06.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 14 — Feu stop des adversaires](prompt-14.md) — Fait — dépend de 01 — vague 1, parallélisable (un seul build headless à la fois)
- [Prompt 07 — Vue, réglages et options de nuit](prompt-07.md) — Fait — dépend de 03, 04, 05, 14
- [Prompt 08 — Godot : ciel de nuit, lune et étoiles](prompt-08.md) — Fait — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Godot : phares, feux, tableau de bord et circuit](prompt-09.md) — Fait — dépend de 08 — essai en jeu
- [Prompt 10 — Unreal : ciel de nuit, lune et étoiles](prompt-10.md) — Fait — dépend de 06, 07 — essai en jeu
- [Prompt 11 — Unreal : phares, feux, tableau de bord et circuit](prompt-11.md) — Fait — dépend de 10 — essai en jeu
- [Prompt 12 — Mesure des coûts de nuit](prompt-12.md) — Fait — dépend de 09, 11
- [Prompt 13 — Finalisation](prompt-13.md) — À faire — dépend de 12
