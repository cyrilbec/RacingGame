# Prompt 09 — Vibreurs à dents

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : dents à l'image et à la physique sur les vibreurs de Long Beach.
- D'abord identifier les bandes : triangles de vibreur de `terrain.bin` et matériaux du GLB qui les recouvrent (inventaire) ; dents peintes dans la texture ? Sinon `teethV: null`. Non identifiables : `Bloqué` avec l'inventaire.
- Créer `lots/long_beach.json` avec la clé `kerbs` (pas 0,30 m, hauteur 0,006 m) ; `kerbs.json` par `build_kerbs.py`, visible par la chaîne.
- Contrôles du relevé : écart GLB / contact p95 ≤ 15 mm ; coude < 3° ; surface couverte entre 80 % et 110 % de la surface identifiée.
- Scénario `dents : long beach` sur le modèle de `dents : sebring` (`src/RacingGame.Physics.Headless/KerbTeethScenarios.cs` ~53). La ligne `stage:long_beach` du scénario `json` est recalée au prompt 21. Aucun seuil modifié.
- Itération : `RG_ONLY=dents :`.
- Critère de sortie : bandes, longueur, surface dans « Acquis ».
