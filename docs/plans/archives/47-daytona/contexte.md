# Chantier « daytona » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-04)

- Besoin : rouler à Daytona (tracé routier des 24 h) avec le même niveau d'intégration que Sebring.
- Réussi si : (mesure) sur un plan à 31° de dévers, la hauteur de sol vue par le patch de pneu s'écarte de moins de 0,1 mm de la vraie (aujourd'hui environ 51 mm à l'arrière, 49 mm à l'avant, calculé) ; (essai) 911 Cup : tour propre, chrono et passages corrects, décor sans trou ni mur manquant, voiture posée à fond dans les relevés, sans saut ni FFB qui tremble.
- Priorité : tour propre et tenue dans les relevés ; le rendu suit.
- Hors périmètre : autres tracés du mod (tri-oval, nascar, moto) ; réglages de suspension ou d'aéro de la 911 pour Daytona ; éclairage de nuit ; foule animée ; client Unreal (le circuit y est chargé par le contrat de frontière, mais son rendu n'est pas travaillé) ; nouvelles essences d'arbres.

## Faits établis (2026-12-04)

- Mod : `C:\Projets\RacingGame-ressources\ac_tracks\rt_daytona` (Reboot Team, v1.3.1). Layout `sportscar` : 5 729 m annoncés, anti-horaire, `sportscar/ai/fast_lane.ai`, `models_sportscar.ini` (28 modèles dont hélicoptères, dirigeable, avion, `audiosources.kn5`, `rt_daytona_physics.kn5`).
- Surfaces du mod : ROAD, GRASS, KERB, SAND, OUT (frottement 0,98, hors piste valide non), PITLANE. OUT est absente de la table `SURFACES` de `import_ac_track.py`.
- L'importeur ignore les `DYNAMIC_OBJECT` mais n'a aucune option pour écarter un `.kn5`.
- Chaîne Sebring (`docs/import-circuit-assetto-corsa.md`) : `import-ac-track.ps1` (import, cartes drainage et gomme, contrôle, coordonnées de route, rangement), puis `far_height.bin`, `materials_look.json` écrit à la main, arbres 3D par `extract_card_trees.py`.
- En dur pour imola/sebring : `bake-far-height.ps1`, `bake_far_height.gd`, `capture-track-render.ps1`, `capture_track_render.gd`, `capture_track_views.json`, `verify_vegetation.gd`, `FrontiereRejeuScenarios.cs` (nombre et identifiants des spéciales), `JsonContextScenarios.cs` (empreintes).
- Palmiers `washingtonia` et `sabal` déjà modélisés (LOD, imposteurs) ; le client lit les essences depuis `vegetation.json`.
- Dévers : `VehicleSimulator.TrySampleTireContact` décale les échantillons latéraux à l'horizontale et retient le plus haut. Pour une demi-largeur de 0,12 m à 31°, le bord haut dépasse le centre de 72 mm, moins la montée de la bande (21 mm) : le sol est vu 51 mm trop haut et le centre est écarté du mélange. Sous environ 10° le centre reste le plus haut : rien ne change. Déduit de la lecture ; le prompt 03 le mesure.
- `gap` et profondeurs de châssis en `(h − z)·n.z` : exacts sur un plan (un rapport d'exploration disait le contraire, à tort).
- Les empreintes « json » parcourent toutes les propriétés publiques de `StagePackage` : un nouveau champ change celles de tous les circuits.
- Les archives de plans (34, 37, 39) sont bloquées en lecture : le procédé est reconstitué depuis la documentation et le code.

## Options (décision utilisateur du 2026-12-04)

| Option | Verdict |
|---|---|
| Import seul (demande littérale) | écartée : comportement dans les relevés non traité |
| Import + dévers, sans palmiers | écartée |
| Import + dévers + palmiers 3D | **retenue** |
| Tri-oval en plus ou à la place | écartée : tracé sportscar seul |

Dévers : le correctif retire du patch la pente du plan tangent au centre. Appliqué partout, il changerait les poids d'échantillons sur toute pente et les vibreurs ; il est donc activé par la clé `tirePatchFollowsSlope` de `stage.json` (identique au bit sans la clé, règle éliminatoire). Étendre à Imola et Sebring : décision ultérieure.

## Pré-mortem

- Relevés bosselés ou tremblants à cause du maillage : prompt 06 (relevé chiffré, Sebring en référence).
- Hélicoptères et avion figés dans le ciel : option `-Exclude` (prompt 01).
- Cadence insuffisante (foule, herbe 3D) : le readme du mod cite crowds, grass, marshals, rceday, veh comme retirables ; mesure à l'essai final, réimport avec `-Exclude` élargi si besoin (décision utilisateur).
- Talonnage en compression dans les relevés (environ 2 g plus l'aéro) : peut être physique ; à juger en jeu, aucun réglage voiture dans ce plan.
- Pas de cartes d'arbres exploitables (palmiers déjà en 3D, atlas différent) : le prompt 07 s'arrête `Bloqué` avec l'inventaire.
- Zones OUT trop adhérentes ou mal placées : essai en jeu ; la correspondance est un fichier modifiable.

## Droits

Le mod reste à son auteur ; `attribution.json` le nomme. Le GLB et les textures vont au magasin de ressources, hors git ; `terrain.bin`, `route.json` et les autres fichiers dérivés sont suivis, comme pour Sebring.
