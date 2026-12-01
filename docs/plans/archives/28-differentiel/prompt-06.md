# Prompt 06 — Revue du diff

Modèle : Sonnet, thinking high

- **Objectif et périmètre** : relire `git diff main...HEAD` et corriger ce qui contredit les contrats. Sinon, le signaler.
- **Points à vérifier :**
  - Unités : degrés en entrée, radians dans `tan`, mètres, N·m.
  - La précharge est un ΔT, d'où `0,5·` dans la limite.
  - `driving` et son signe identiques à l'existant ; `L` plafonnée à 1, calculée au chargement.
  - Aucune allocation ni `tan` dans le pas.
  - Expression sans bloc intacte ; `GearboxBehavior` jamais recalculé dans le pas.
  - Manifestes : anciens champs retirés là où `rampLsd` est présent.
- Scénarios du plan intouchables.
- **Scénarios d'itération** : `RG_ONLY=autobloquant à rampes|boîte|Empreinte du solveur|architecture` ; fin de prompt : headless complet.
- **Critère de sortie** : écarts corrigés ou listés dans « Acquis » ; scénarios verts.
