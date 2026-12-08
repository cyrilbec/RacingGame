# Chantier « heure, date et ciel » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Ce plan est le premier des quatre du chantier « heure, date, nuit et saisons » ; la suite (88 à 90, numéros indicatifs, pris à leur création) est esquissée en fin de fichier.

## Fiche de cadrage (2026-12-07)

- **Symptôme** : un seul instant par circuit. Soleil fixe (Unreal `FRotator(-48, 214.2)`, Godot calé sur le panorama, élévation 48°), pas de nuit, pas de saison ; la météo module une base sèche figée.
- **Réussi si** (chantier entier) : n'importe quelle date et heure locale, sur les cinq circuits et ceux importés ensuite, dans les deux moteurs, avec soleil et lune à leur place réelle, nuit éclairée par les voitures et le circuit, végétation et climat du lieu à la date ; « Actuel » (défaut) rend comme aujourd'hui.
- **Réussi si** (plan 87) : scénarios `SkyEphemeris`, `SiteClock`, `SkyLight`, `SkyView` verts aux tolérances du contrat ; essai en jeu : Road Atlanta 21 juin 7 h 00, 13 h 30, 20 h 30 et 21 décembre 16 h 30, dans Godot puis Unreal ; ombres, ciel et exposition cohérents ; « Actuel » identique à `main`.
- **Priorité** : crédibilité visuelle et immersion, puis cadences tenues (physique 1000 Hz, FFB, 180 Hz affichés visés), puis durée du chantier.
- **Hors périmètre** : physique (la température reste visuelle), neige, météo réelle téléchargée, planches et captures (l'utilisateur juge en jeu).

## Faits établis (sondes du 2026-12-07)

- Godot : `Assembly/WorldEnvironmentBuilder.cs` crée le `DirectionalLight3D` « Sun » (l.87-112), direction tirée du panorama (`SkySunU` 0,595, `SkySunElevationDegrees` 48, l.271-272). Ciel : panorama HDRI au préréglage Bas seulement ; `Assembly/SkyShader.gdshader` (Rayleigh/Mie, nuages volumétriques, uniformes `rg_cloud_*`) de Moyen à Ultra (`ApplySky` l.251-266). Le risque « ciel Godot figé » ne vaut donc que pour Bas. Tonemap AgX, exposition 1,3, exposition auto facultative (`RenderFeature.AutoExposure`). Météo : `WeatherLook.Apply` (l.58-83) multiplie une base sèche ; appelée par `RacingGameRoot.cs:372`. `CloudField.Present` lit `sun.Basis.Z`.
- Unreal 5.8 : `RacingEnvironment.cpp` (constructeur l.46-140) : soleil 100 000 lx, `SkyAtmosphere`, `SkyLight`, `ExponentialHeightFog`, `VolumetricCloud`, exposition auto bornée 10–15,5 EV100. Lumen, VSM, lancer de rayons matériel. Météo dans `Tick` (l.216-289) et `RacingWeather::Apply` (l.27-44). Aucune lumière de voiture ; `BrakeLightOn` n'est lu que par le HUD. MegaLights disponible (5.8), non activé.
- Hôte : aucune horloge, aucune date (`SimulatedSeconds`, `WeatherTimeScale` seulement). `FrameView.CurrentVersion` = 16 ; en-tête natif généré par `RacingGame.HeaderGenerator --write`. Publications sous `IFramePublisher` (`GameHost.Tick.cs` l.19-47). Jusqu'à 31 adversaires (`OpponentViews`). `WeatherView.AirTemperatureC` existe déjà.
- Circuits : aucun n'a de coordonnées ni de nord ; lecture des JSON de spéciale par `SceneJson.Open(store, stageId, …)` (`RacingGame.Frontend/Scene`). Lumières de circuit : clé `lights` de `materials_look.json`, à Long Beach seulement (`OmniLight3D`, coupées à 150 m).
- Textures AC reprises telles quelles par `import_ac_track` : ni ombre ni AO figées par le pipeline. Assetto Corsa gère l'heure variable avec ces mêmes textures : risque « ombres peintes » faible, contrôlé à l'œil à l'aube lors de l'essai du prompt 07.
- Végétation : 19 essences (`content/vegetation/species.json`), 3 variantes (5 pour le platane, le peuplier d'Italie et le cyprès), imposteurs à 8 vues ; aucun paramètre de teinte ni de saison.
- Launcher Avalonia générique (`IOptionCatalog`) ; `OptionKind` = Toggle, Integer, Real, Choice, Command ; pas de calendrier.

## Options étudiées (étape 1)

| Option | Gain | Coût | Verdict |
|---|---|---|---|
| Ciel physique propre à chaque moteur, l'hôte ne donne que l'heure | parité incertaine | faible | écartée : logique dupliquée, contraire à « l'hôte calcule, les clients appliquent » |
| Éphéméride et modèle d'éclairage dans l'hôte, facteurs relatifs à la référence 48° | « Actuel » ≡ date à 48°, bases calibrées des moteurs conservées | moyen | **retenue** |
| Valeurs absolues en lux dans les deux moteurs | rendu physique | élevé (recalibrer Godot entier) | écartée |

Références : Meeus, *Astronomical Algorithms* 2e éd. (ch. 12, 13, 16, 25, 47, 48) ; masse d'air de Kasten et Young (1989) ; épaisseur optique Rayleigh de Bodhaine et al. (1999) ; trouble d'Ångström ; table d'éclairement du ciel clair d'après Bond et Henderson (1963, USNO). Choix utilisateur du 2026-12-07 : 4 plans ; Godot à parité de contenu, budget technique réduit ; nuit perceptive ; sources publiques (OSM, NOAA 1991-2020, normales italiennes, USA-NPN, PEP725), corrigées en jeu.

## Décisions

- 2026-12-07 : facteurs relatifs à une référence de 48° d'élévation, celle des deux moteurs aujourd'hui : chaque moteur garde ses bases sèches calibrées.
- 2026-12-07 : Unreal laisse son atmosphère colorer le soleil et le ciel ; `SunTransmittance` et `SkyIlluminanceRel` y servent au brouillard (inscattering), que l'atmosphère ne règle pas. Godot les applique au soleil et au brouillard ; son ciel procédural suit la direction du soleil.
- 2026-12-07 : en mode Date, le préréglage Bas de Godot passe au ciel procédural sans nuages (comme Moyen) ; le panorama reste pour « Actuel ».
- 2026-12-07 : site absent (`site.json`) : mode « Actuel » forcé, journal `SITE absent`. Couvre les circuits importés avant le prompt 11.
- 2026-12-07 : fuseaux par `TimeZoneInfo` (identifiants IANA, ICU sous Windows) ; heure inexistante (passage à l'heure d'été) décalée d'une heure, heure ambiguë prise en heure d'été.
- 2026-12-07 : entre les prompts 06 et 08, la frontière client échoue (champs pas encore lus) ; aucun prompt de cette fenêtre ne l'inclut dans `RG_ONLY`, et le prompt 08 la remet au vert. Pas d'exception de frontière.
- 2026-12-08 : prompt 09 (sonde : coût des lumières la nuit) retiré : il exige des mesures dans Godot et Unreal, que l'utilisateur a écartées pour finir le plan sans essai en jeu. Le plan 88 (nuit) devra refaire cette sonde (`contrat-sondes.md`, sonde A) avant de fixer son budget de lumières.
- 2026-12-07 : ordre avec les autres plans. 87 peut partir tout de suite : son code va dans des fichiers neufs (`SkyDriver.cs`, `RacingSky.cpp`) ; les points d'accroche dans `WeatherLook.cs`, `RacingEnvironment.cpp`, `WorldEnvironmentBuilder.cs` sont de quelques lignes, et le brouillard, la LUT et le post-traitement ne sont pas touchés. 88 (nuit) attend la fusion du plan 85 (reflets, LUT, brouillard, exposition). 90 (saisons) attend celle du plan 86 (herbe variée, feuilles translucides). 64 (oiseaux) est indépendant ; les oiseaux se posent la nuit, ligne prévue au plan 88 si 64 est fusionné. Réglages graphiques nouveaux : rangs `F+18` et suivants de `HostRenderSetting` (85 : F à F+11, 86 : F+12 à F+17). Ajouts à `FrameView` en fin de structure, version renumérotée à la fusion par le second arrivé.

## Pré-mortem (plan 87)

- Exposition qui pompe ou se bat avec l'exposition auto : décalage d'EV publié par l'hôte, plage auto recentrée dessus (prompts 07, 08) ; essai à l'aube et au crépuscule.
- Nord faux : recalage OSM chiffré (écart moyen publié par l'outil, seuil 15 m) ; essai : soleil couchant à l'ouest réel de Road Atlanta.
- Ciel Godot qui ne s'assombrit pas sous l'horizon : direction du soleil passée au shader par uniforme global, lumière gardée visible à énergie nulle ; essai à 20 h 30.
- Régression « Actuel » : scénario `SkyView` (mode 0 ⇒ valeurs de référence), chemins clients gardés par `Mode == 0`.

## Budget de coût (chantier)

Mesuré au banc par les sondes (prompt 09) puis tenu par les plans 88 à 90 ; 3440×1440, préréglage Haut.
- Hôte : éphéméride et modèle d'éclairage ≤ 20 µs par image publiée, hors fil physique ; aucune allocation par image.
- Jour (87) : surcoût GPU nul attendu (mêmes lumières, ciel recalculé seulement au changement d'heure).
- Nuit, cas courant (joueur et 5 adversaires visibles, sec) : ≤ +1,0 ms GPU par rapport au même circuit de jour.
- Nuit, pire cas (31 adversaires dans le champ, pluie forte, Long Beach éclairé) : ≤ +2,5 ms GPU, aucun `AVERT` de cadence physique ni FFB.
- Plafonds de départ, à confirmer par la sonde : Unreal (MegaLights) phares du joueur avec ombres, adversaires à une projection chacun, feux arrière en émission ; circuit ≤ 128 lumières. Godot : phares du joueur dont un avec ombre, 8 adversaires les plus proches en projection sans ombre, les autres en émission et halo au sol ; circuit ≤ 48 lumières visibles, coupées à 150 m.

## Suite : plans 88 à 90 (esquisse, à détailler par `/write-plan` après l'essai du plan précédent)

- **88 Nuit et lune** (après 85). Données : `LunarEphemeris` (codée au plan 87), éclairement lunaire perceptif (fraction éclairée, hauteur, renfort à calibrer), visibilité des étoiles, lueur du ciel. Vue : `MoonDirection`, `MoonIlluminanceRel`, `StarVisibility`, phares et feux par voiture (`HeadlightsOn` décidé par l'hôte selon la hauteur du soleil et la météo), lumières de circuit (`site.json`, clé `lights`, panneaux et fenêtres émissifs). Contenu : ancrages de phares et de feux des trois voitures (rôle des phares de la GT3 R à confirmer), éclairage réel de chaque circuit (recherche, puis correction en jeu). Interrupteurs : ombres des phares, lumières des adversaires, lumières de circuit, étoiles. Essai : Long Beach et Sebring de nuit, pleine lune et nouvelle lune, pluie de nuit.
- **89 Temps qui avance** (après 88). Horloge de séance (instant initial + `SimulatedSeconds` × multiplicateur 1, 2, 5, 10, 30, 60 ; arrêt en pause), heure locale au HUD des deux clients, mise à jour progressive du ciel, des ombres et du `SkyLight` Unreal (capture temps réel ou recapture bornée, interrupteur). Rejeu : instant porté par la vue. Essai : crépuscule complet en ×30 à Road Atlanta.
- **90 Saisons et climat** (après 86). Données par circuit : normales mensuelles (température, nébulosité, jours de pluie, brume, trouble d'Ångström) dans `site.json` ; météo et température proposées d'après la date, modifiables ; brume matinale, limpidité, air chaud selon soleil et température. Phénologie par essence (débourrement, plein feuillage, coloration, chute, floraison), décalée par site. Contenu chiffré : environ 22 variantes nues (tulipier, liquidambar, caryer, chêne élancé : 12 ; platane et peuplier d'Italie : 10), chacune en 3 LOD avec un atlas d'imposteur ; 7 palettes d'automne ; floraison du jacaranda ; 5 courbes de verdeur de l'herbe ; feuillage progressif par seuil de transparence (sans contenu). Floride : pousse printanière du chêne de Virginie, herbe un peu jaunie l'hiver ; Long Beach : jacaranda seulement. Validation d'abord sur Road Atlanta, puis Imola, puis les autres. Préalable : sonde du prompt 10.
- `import-circuit` : `site.json` dès le plan 87 (prompt 11) ; climat, lumières et phénologie ajoutés au skill par les plans 88 et 90.
