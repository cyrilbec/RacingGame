# Prompt 09 — Vibreurs à dents

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : dents à l'image et à la physique sur les vibreurs de Long Beach.
- D'abord identifier les bandes : triangles de vibreur de `terrain.bin` et matériaux du GLB qui les recouvrent ; bande peinte à dents dans la texture ? Sinon `teethV: null`. Vibreurs non identifiables : `Bloqué` avec l'inventaire.
- Clé `kerbs` de `lots/long_beach.json`, pas 0,30 m, hauteur 0,006 m ; `kerbs.json` par `build_kerbs.py`, visible par la chaîne.
- Contrôles du relevé : écart GLB / contact p95 ≤ 15 mm ; coude < 3° ; surface couverte entre 80 % et 110 % de la surface de vibreur identifiée.
- Scénario `dents : long beach` sur le modèle de `dents : sebring` (`src/RacingGame.Physics.Headless/KerbTeethScenarios.cs` ~53) ; `json` en échec sur la seule ligne `stage:long_beach` : la recaler. Aucun seuil modifié.
- Scénarios d'itération : `RG_ONLY=dents :|json`.
- Critère de sortie : planche `lb-p09` ; bandes, longueur, surface dans « Acquis ».
