# Contrat — constantes de présentation communes aux deux clients

Écrit par le prompt 05 (table), lu par les prompts 06 et 07. Un prompt peut ajouter une ligne, pas renommer.

## Règle de tri

- **Règle** (va au contrat) : valeur qui décide *quoi* ou *quand* montrer, indépendante du rendu du moteur : durée, fenêtre de temps, seuil, nombre d'éléments ou de pages, gain appliqué à une donnée publiée, capacité ou taille d'un tampon de l'hôte, pas de grille.
- **Rendu** (reste au moteur) : couleur, marge et taille en pixels, police, résolution d'une cible de rendu propre au moteur, mathématiques de shader, réglage visuel.
- **Déjà au contrat** : valeur égale à une constante de `SceneConstants` ou `HostBufferLimits` (`src/RacingGame.Host.Contract/SceneConstants.cs`) ou à un `#define RG_*` de `rg_host.h`, écrite en littéral dans un client : le client doit utiliser le nom existant.
- Exclus : particules, émissions de pneus et gerbes (plan 81) ; algorithmes recopiés (`CloudField`, `WaterFilm`, brins d'herbe) ; mises en page (positions, tailles).

## Destination

- Nouvelle classe `public static class PresentationConstants` dans `src/RacingGame.Host.Contract/SceneConstants.cs` : un `public const` par ligne « règle », nom en anglais avec l'unité en suffixe (`FfbGraphWindowSeconds`).
- `#define RG_<NOM_EN_MAJUSCULES>` dans `src/RacingGame.Host.Native/include/rg_host.h`, à côté des `RG_*` de `SceneConstants`, même mécanisme de parité que ceux-ci.
- Constante lue par un script `tools/unreal/*.py` : émise dans `rg_vocab.py` par `HeaderGenerator`, comme le vocabulaire.

## Table (remplie par le prompt 05)

| Nom du contrat | Valeur | Unité | Tri | Godot (fichier:ligne, ancien nom) | Unreal (fichier:ligne, ancien nom) |
|---|---|---|---|---|---|
| FfbGraphWindowSeconds | 2,5 | s | règle | Gameplay/ForceFeedbackGraph.cs:9 (WindowSeconds) | RacingHud.cpp:591 (FfbWindowSeconds) |
| FfbMaxSampleAgeSeconds | 0,25 | s | règle | Gameplay/FfbTelemetryHud.cs:15 (MaxSampleAgeSeconds) | RacingHud.cpp:591 (FfbMaxSampleAgeSeconds) |
| HubAttitudeGain | 2 | sans unité | règle | Gameplay/SuspensionHubView.cs:19 (AttitudeGain) | RacingHud.cpp:188 (HubAttitudeGain) |
| DashboardNoticeSeconds | 1,6 | s | règle | Vehicle/DashboardScreen.cs:27 (NoticeSeconds) | RacingDashboardScreen.cpp:150 (NoticeSeconds) |
| DashboardNoticeFadeSeconds | 0,3 | s | règle | Vehicle/DashboardScreen.cs:145 (littéral) | RacingDashboardLayouts.cpp:539 (littéral) |
| Gt3BiasBarSeconds | 3 | s | règle | Vehicle/Gt3DashboardScreen.cs:30 (BiasBarSeconds) | RacingDashboardLayouts.cpp:64 (Gt3BiasBarSeconds) |
| FfbTelemetryCapacity (RG_FFB_TELEMETRY_CAPACITY à créer) | 1200 | échantillons | déjà au contrat | Gameplay/FfbTelemetryHud.cs:17 (HostBufferLimits.FfbTelemetryCapacity, déjà utilisé) | RacingHud.cpp:589 (FfbSampleCapacity, littéral ; aucun RG_* correspondant dans rg_host.h, à ajouter) |
| (durée de notice du HUD) | écart : Godot 1,5 s ; Unreal 2,0 s | s | écart : 1,5 / 2,0 | Gameplay/MinimalHud.cs:46 (_noticeRemaining) | RacingHostSubsystem.cpp:243 (NoticeUntilSeconds) |
| (gouttes du pare-brise, capacité) | écart : Godot 4096 fixe ; Unreal par préréglage de qualité | gouttes | écart : 4096 / RainDrops du préréglage | Vehicle/WindscreenRain.cs:16 (MaxDrops) | RacingRenderQuality.cpp:34,42 (RainDrops, MaxRainDrops) |
| Synthèse | 6 règle, 1 déjà au contrat, 2 écarts | | | | Écartés : rendu 11 (hub 216 x 170 et gap 6 px et 7 spires de ressort ; marges et hauteurs d'écran de bord 10, 12, 74, 30, 250 ; 30 segments de jauge et 3 px d'écart ; cible 256 du film d'eau ; cible 2048 du pare-brise ; fenêtre de miroir 1024) ; déjà employés par leur nom (texels d'herbe, d'ornières, de bas-côté, fenêtre de 128 m) : 6 ; algorithmes recopiés exclus ; couleurs et shaders non comptés. Non retrouvé : durée de notice 1,5 s côté Unreal (c'est 2,0 s) ; pages AMG 3 et générique 5 : aucun littéral, la liste vient de vehicle.json (donnée, hors table). |
