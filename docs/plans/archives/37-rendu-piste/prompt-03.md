# Prompt 03 — Netteté et exposition automatique

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-qualite.md](contrat-qualite.md).

- Objectif : faire disparaître le crénelage des grillages et feuillages, et adapter l'exposition sous les ponts. Lignes « 03 » de la table.
- Fichiers de départ :
  - `src/RacingGame.Client/Track/StageMaterials.cs` : `Apply` (~48-67), et `ApplySoil` (~87-108) comme modèle de parcours des matériaux ;
  - `src/RacingGame.Client/Assembly/WorldEnvironmentBuilder.cs` et `RenderQualitySettings.cs` (prompt 02).
- Alpha : nouvelle méthode `StageMaterials.ApplyAlphaHash`, appelée après `ApplyGrass`. Si `RenderQualitySettings.Has(RenderFeature.AlphaHash)`, tout `BaseMaterial3D` en `Transparency = AlphaScissor` passe en `AlphaHash`, avec `AlphaHashScale = 1.0`. Les shaders du projet (herbe, sols) ne sont pas touchés.
- Exposition : `CameraAttributesPractical` posé sur le `WorldEnvironment`, avec :
  - `AutoExposureEnabled` selon `RenderFeature.AutoExposure` ;
  - `AutoExposureScale` 0,4 ;
  - `AutoExposureSpeed` 0,5 ;
  - sensibilités min et max de 100 et 400.
  - L'exposition AgX de 1,3 (plan 36) ne change pas.
  - Réglage sur la vue `pont` (sinon `ligne`) : le dessous du pont s'éclaircit sans délaver le ciel. Ne retoucher que `AutoExposureScale` et les sensibilités, et noter les valeurs finales dans la table du contrat.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche : `-Tag 03-nettete -Compare 02-qualite`, puis `-Tag 03-nettete-ultra -Quality Ultra -Compare 02-qualite-ultra`.
- Critère de sortie :
  - grillages et arbres sans dentelure en vues `ligne` et `depart` ;
  - exposition plausible partout ;
  - `gpu_ms` en Haut ≤ 7,0.
- Acquis à proposer : valeurs d'exposition retenues ; `gpu_ms`.
