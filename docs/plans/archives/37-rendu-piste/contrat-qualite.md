# Contrat — préréglages de qualité

Lu par les prompts 02, 03, 10, 11, 12, 13, 14, 15, 17, 18, 19, 21 et 22. Le prompt 02 crée l'API et la table ; chaque prompt suivant ajoute ses lignes à la table du code et à celle-ci (colonne « prompt »), sans renommer.

## API (client seul, `src/RacingGame.Client/Assembly/RenderQualitySettings.cs`)

- `public enum RenderQuality { Bas = 0, Moyen = 1, Haut = 2, Ultra = 3 }` ; défaut `Haut`.
- `static RenderQuality Current { get; }`, chargé une fois avant la construction de la scène de jeu :
  - argument de ligne de commande `--quality <nom>` (après `--`), prioritaire ;
  - sinon `user://render_quality.cfg`, section `render`, clé `quality` (nom) ;
  - sinon `Haut`.
- `static void Save(RenderQuality)` : écrit le fichier.
- `static void Apply(Viewport viewport, WeatherLook look)` : appelé par `RacingGameRoot` juste après `WorldEnvironmentBuilder.Add` (ligne ~149). Il règle le viewport (`Scaling3DMode`, `Msaa3D`), l'`Environment` et le soleil (`WeatherLook` les expose ; ajouter des accesseurs `Environment` et `Sun` s'ils manquent).
- `static bool Has(RenderFeature f)` : lu par les effets, ce qui évite de recopier les seuils.
- Choix dans `VehicleSelectionMenu` : un `OptionButton` « Qualité graphique » près des réglages météo (lignes ~125-190), enregistré par `Save`.

## Table (valeurs par préréglage)

| Réglage | Bas | Moyen | Haut | Ultra | prompt |
|---|---|---|---|---|---|
| Mise à l'échelle 3D | Bilinéaire 1,0 + MSAA 2x | FSR2 1,0 | FSR2 1,0 | FSR2 1,0 | 02 |
| Ombre directionnelle : distance max (m) | 200 | 325 | 325 | 500 | 02 |
| Taille d'atlas d'ombre directionnelle | 4096 | 8192 | 8192 | 8192 | 02 |
| SSAO / SSIL | oui / non | oui / non | oui / oui | oui / oui | 02 |
| SSR `MaxSteps` | désactivé | 32 | 64 | 128 | 02 |
| Grillages et feuillages : alpha | scissor | haché | haché | haché | 03 |
| Exposition automatique | non | oui | oui | oui | 03 |
| Ciel | HDRI | procédural sans nuages volumétriques | nuages 24 pas / 4 pas de lumière | nuages 64 / 8 | 10 |
| Ombres de nuages | non | oui | oui | oui | 11 |
| SDFGI / brouillard volumétrique | non / non | non / non | non / oui (planche prompt 12) | oui / oui | 12 |
| Flou de mouvement : échantillons | 0 | 0 | 12 | 16 | 13 |
| Mirage de chaleur | non | non | oui | oui | 14 |
| Billes et débris instanciés : rayon (m) | 0 | 15 | 30 | 45 | 15 |
| Sondes de reflet de piste : écart (m) | aucune | aucune | 100 | 60 | 17 |
| Familles de matériaux hors route | non | non | non | oui | 18 |
| Feuillage : vent et lumière traversante | non | non | non | oui | 19 |
| Ombres lointaines : pas | 0 | 0 | 24 | 48 | 21 |
| Étalonnage (LUT) | oui | oui | oui | oui | 22 |
| Vignette et grain | non | non | oui | oui | 22 |

Valeurs notées par le prompt 03 : `AutoExposureScale` 0,4 ; `AutoExposureSpeed` 0,5 ; sensibilités 100 à 400 ; `AlphaHashScale` 1,0.

Choix du prompt 17 : les sondes de reflet dépassent le budget mesuré en Haut Imola (sec 7,05 à 7,23 ms contre 6,72 ; mouillé 7,39 contre 7,07), mais l'utilisateur a demandé les sondes en Haut : dérogation au budget acceptée pour Haut (écart 100 m) ; Ultra 60 m (82 sondes, `reflection_count` 128) ; Moyen aucune.

Choix du prompt 18 : les familles hors route (béton, métal, pneus ; Imola 4 / 6 / 1 surfaces) ne tiennent pas le budget en Haut Imola (mouillé 7,37 ms contre 7,04 ; sec 7,01 contre 6,72 dès la mesure sans famille, dérive de mesure de la machine, +0,3 ms sur la référence 17), donc `SurfaceFamilies` passe en Ultra seul.

Choix du prompt 19 : le feuillage animé (alpha haché + lumière traversante + vent sur les plans d'arbres d'Imola, 6 surfaces, 3 matériaux ; les plans BLEND importés en pré-passe de profondeur sont aussi convertis) coûte en Haut Imola sec 7,75 ms contre 7,07 et mouillé 8,28 contre 7,44 (+0,7 à +0,8 ms), donc `FoliageWind` passe en Ultra seul (sec 9,76 ; mouillé 11,35). Ancrage du balancement : aucun (`anchor_mode` 0, frémissement seul), car les textures sont des atlas où le bas n'est pas le pied de l'arbre.

Choix du prompt 21 : l'ombre lointaine (marche de 24 pas en Haut, 48 en Ultra, dans `CloudShadowEffect`) tient le budget en Haut Imola : sec 7,22 à 7,31 ms contre 7,07 (+0,15 à +0,24 ms, sous 0,4), donc `FarShadows` reste actif en Haut et Ultra. `k` = 0,9 (valeur initiale du contrat, non réglée). Mouillé non mesuré.

Choix du prompt 12 : SDFGI assombrit le dessous des ponts et les vues aériennes et coûte +1,4 ms (sec) à +2,6 ms (mouillé) en Haut Imola, donc `Sdfgi` passe en Ultra seul. Le brouillard volumétrique reste en Haut, densité 0,0015 × (`FogDensity` / 0,00053) sans réduction : +0,02 à +0,09 ms, pas de délavage du lointain.

`RenderFeature` : une valeur par ligne booléenne (`AlphaHash`, `AutoExposure`, `VolumetricClouds`, `CloudShadows`, `Sdfgi`, `VolumetricFog`, `MotionBlur`, `HeatHaze`, `Scatter`, `RoadProbes`, `SurfaceFamilies`, `FoliageWind`, `FarShadows`, `ColorGrade`, `FilmFinish`). Les valeurs numériques s'obtiennent par des accesseurs nommés (`CloudSteps`, `MotionBlurSamples`, `ScatterRadius`, `ReflectionProbeSpacing`, `FarShadowSteps`).

## Budget

- Planche de chaque prompt : `gpu_ms` en Haut et en Ultra (deux captures `-Quality`).
- Haut ≤ 7,0 ms en vue `depart` 1080p. Au-delà, l'effet du prompt passe en Ultra seul et la ligne de la table est corrigée.
- Dérogation acceptée (prompt 10, choix utilisateur « option 2 ») : Haut mouillé Imola à 7,05–7,26 ms (prompts 11 et 12 acceptés), car le ciel procédural sans nuages coûte déjà 6,98 ms. Haut reste à 24 et 4 pas.
