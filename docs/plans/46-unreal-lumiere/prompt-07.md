# Prompt 07 — Préréglages de qualité

Modèle : Sonnet, thinking low (table de réglages en C++, quatre planches à comparer).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : `RacingRender::ApplyQuality` et `CurrentQuality`, avec les lignes de la table qui ne citent pas un prompt ultérieur : cible, `r.Lumen.HardwareRayTracing`, les six lignes PP Lumen, reflets de la couche avant translucide et `r.ScreenPercentage`.
- Comportement existant touché : `ApplyDisplaySettings` appliquait seulement le niveau `sg` global ; il applique maintenant aussi la table.
- Fichiers de départ, dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` :
  - Nouveaux `RacingRenderQuality.h` et `.cpp`.
  - `RacingHostSubsystem.cpp`, `ApplyDisplaySettings` (l.~210-225).
  - `RacingCapture.cpp` : application de `quality` de la tâche.
  - `RacingEnvironment.h` et `.cpp` : accès à `Post`, appel à `BeginPlay`.
  - `RacingRender.h` : `SetCVar`, `LogState`.
  - Noms des propriétés Lumen du post-traitement : `Engine/Source/Runtime/Engine/Classes/Engine/Scene.h` du moteur (`LumenRayLightingMode`, `ELumenRayLightingModeOverride`).
- Planches : `./tools/unreal/capture-track-render.ps1 -Tag p07-<qualité> -Stage imola_2024 -State sec -Quality <qualité>` pour Bas, Moyen, Haut, Ultra, l'une après l'autre.
- Diagnostic Lumen, une fois, en Haut : `-Tag p07-cvars -ListCVars r.Lumen.Visualize` pour relever les variables de visualisation disponibles, puis une planche `p07-lumen` avec `-Exec` sur celle qui affiche la scène Lumen (vue d'ensemble). Elle sert à juger la couverture des cartes de surface sur les grands maillages du décor.
- Scénarios d'itération : aucun.
- Critère de sortie : quatre planches valides (contrat-outils.md) ; chaque journal porte `RG_RENDER qualite=<n>` et une ligne `RG_RENDER etat` avec `lumen_hwrt=0` en Bas et Moyen, `1` en Haut et Ultra ; `gpu_ms` de `depart` croissant de Bas à Ultra.
- Acquis à proposer : `gpu_ms` et `image_ms` de `depart`, `aerien`, `ligne` par qualité (en 1920×1080) ; nom de la variable de visualisation ; constat sur les zones non couvertes de la planche `p07-lumen`.
