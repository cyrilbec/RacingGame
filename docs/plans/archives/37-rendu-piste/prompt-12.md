# Prompt 12 — SDFGI et brouillard volumétrique

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-qualite.md](contrat-qualite.md).

- Objectif : rebond de lumière sous les ponts et les arbres, et rayons de soleil dans la brume. Ligne « 12 » de la table.
- Fichiers de départ : `src/RacingGame.Client/Assembly/WorldEnvironmentBuilder.cs`, `WeatherLook.cs` (`Present`, mise à jour du brouillard) et `RenderQualitySettings.cs`.
- Valeurs de départ (`Godot.Environment`) :
  - SDFGI :
    - `SdfgiEnabled` ;
    - `SdfgiCascades` 6 ;
    - `SdfgiMinCellSize` 0,25 ;
    - `SdfgiYScale` = 75 % ;
    - `SdfgiUseOcclusion` vrai ;
    - `SdfgiBounceFeedback` 0,5 ;
    - `SdfgiEnergy` 1,0.
  - SSIL : gardé.
  - Brouillard volumétrique :
    - `VolumetricFogEnabled` ;
    - `VolumetricFogDensity` = 0,0015 × (`FogDensity` courant / 0,00053), donc qui suit la météo dans `WeatherLook.Present` ;
    - `VolumetricFogAnisotropy` 0,6 ;
    - `VolumetricFogLength` 250 ;
    - `VolumetricFogGIInject` 1 ;
    - `VolumetricFogSkyAffect` 0,3 ;
    - `VolumetricFogTemporalReprojectionEnabled` vrai.
  - Le brouillard de profondeur actuel est gardé.
- Décision par la planche, sans retoucher les valeurs plus de deux fois :
  - SDFGI qui fuit ou assombrit (dessous de pont, sous-bois) : `Sdfgi` passe en Ultra seul ;
  - brouillard qui délave le lointain : densité × 0,5.
  - Noter le choix dans la table du contrat.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 12-gi-brouillard -Compare 11-ombres-nuages`, puis `-Tag 12-gi-brouillard-ultra -Quality Ultra -Compare 11-ombres-nuages-ultra`. Vues `pont`, `depart` et `ligne`.
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0 ; sinon SDFGI passe en Ultra seul.
- Acquis à proposer : effets retenus en Haut ; `gpu_ms`.
