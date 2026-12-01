# Prompt 02 — Canaux d'axe compilés

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-axes.md](contrat-axes.md).

- **Objectif et périmètre** : créer, sans les brancher, les types des sections « Types » et « Canaux compilés » :
  - `FastAxisMask`, `FastAxes` et `FastAxisChannel` dans `src/RacingGame.Session/Driving/FastAxes.cs` ;
  - `FastAxisBinding` et `FastAxisMap.Compile` dans `src/RacingGame.Controls/FastAxisMap.cs`.
- **Fichiers de départ** :
  - `src/RacingGame.Controls/BindingResolver.cs` : `Resolve` l.33-63, résolution du périphérique l.42-53 ;
  - `src/RacingGame.Controls/ControlProfile.cs` : `AxisBinding` l.8, `ActionBindings` l.15 ;
  - `src/RacingGame.Controls/AxisCalibration.cs` : `Normalize` l.44 ;
  - `src/RacingGame.Physics/Threading/TripleBuffer.cs` : `TryPublish` l.26, `TryRead` l.48 (consomme la valeur).
- **Scénario nouveau** `axes rapides : équivalence avec la résolution de l'image`, dans `src/RacingGame.Physics.Headless/PilotLoopScenarios.cs` :
  - profil à volant, accélérateur, frein et embrayage sur axes, et périphérique simulé ;
  - pour 50 valeurs brutes, `binding.Calibration.Normalize(raw)` de la carte compilée est égal au bit à `BindingResolver.Resolve(...).Axis(action)` ;
  - action sans axe : `null` ;
  - `FastAxisChannel` : publier puis lire rend la valeur ; une seconde lecture rend `false` ; 0 octet sur 10 000 couples publier/lire.
- **Scénarios d'itération** : `RG_ONLY=axes rapides|architecture` ; fin de prompt : headless complet.
- **Critère de sortie** : scénarios verts ; aucun appelant de production modifié.
