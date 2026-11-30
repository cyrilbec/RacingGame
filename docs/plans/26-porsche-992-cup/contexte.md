# Chantier « porsche-992-cup » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-30)

- **Besoin** : troisième voiture jouable, la Porsche 992 GT3 Cup du mod Assetto Corsa `ac_cars/bny_porsche_992_gt3_cup` (modèle 3D, caractéristiques physiques, son, tableau de bord), avec des outils réutilisables pour les prochains mods AC.
- **Réussi si** : scénarios de contrat et empreinte du solveur verts pour les trois voitures ; empreintes de la GT3 R et de l'AMG inchangées au bit ; temps au tour quasi stationnaire Imola (`--lap`) Cup / GT3 R dans [1,03 ; 1,07] ; essai en jeu au volant à Imola (vue intérieure, écran, LED, son, essuie-glace, sensation de pneus moins accrocheurs que la GT3 R).
- **Priorité** : fidélité aux données du mod, puis durée du chantier.
- **Hors périmètre** : modèle de pneu AC (courbes `dx`/`dy`) ; animations `.ksanim` (portes, filet, pages `DISP_*`) ; morphes de dégâts ; LOD B/C/D ; nouvel écran « cup » ; pilote 3D.
- **Dépôt** : GLB, textures et banques commitées comme pour les voitures existantes ; le dossier du mod `ac_cars/` reste hors git.

## Faits établis

- Aucune filière voiture AC dans le dépôt : `tools/assetto_corsa/kn5.py` lit un kn5 quelconque, `ac_visual.export_textured_glb` (~l.291) exporte des décors de circuit (DDS → PNG/JPEG). Le seul script de préparation de voiture est `tools/blender/prepare_amg_gt3.py` (GLB Sketchfab, pas kn5) ; la GLB de la GT3 R a été faite à la main.
- Physique des voitures existantes convertie à la main (`SPECIFICATIONS.md`). Un dossier de `vehicles/` avec `vehicle.json` est découvert par le menu (`VehicleCatalog`) et par le headless (contrat, empreinte 400/1 000 Hz, tours IA).
- Son : rôles `studioEvents` → GUID, aucune ligne de code ; les 11 rôles existent dans `sfx/GUIDs.txt` du mod (l.20-39). Paramètres pilotés : `rpms`, `throttle`, `speed`, `drivetrain_speed`, `air_pressure`, `decay`.
- Tableau de bord : `dashboardDisplay.layout` (`gt3`, `amg`, `generic`), UV par nœud ; LED par `dashboardLights.elements`. Volant et essuie-glace procéduraux, `.ksanim` inutilisés.
- Physique : un seul rayon de pneu (`physics.tires.radiusMeters`) ; la Cup a 0,325 m avant et 0,355 m arrière.
- `data/suspensions.ini` donne `SPRING_RATE=1336`/`1093`, invraisemblable en N/m pour 1 350 kg (lb/in ?). `data.acd` (chiffré) est aussi présent : le dossier `data/` peut ne pas être celui qu'AC charge. D'où le contrôle de vraisemblance du convertisseur.
- `power.lut` : pic 410 N·m à 6 250 tr/min. Données Porsche 992 GT3 Cup : 375 kW à 8 400 tr/min, 470 N·m. Facteur 470/410 = 1,146 (la LUT est un couple à la roue, environ 13 % de pertes) ; avec ce facteur, la puissance à 8 400 tr/min vaut environ 377 kW.

## Options (étape C)

- Modèle 3D : outil kn5 → GLB réutilisable (retenu) ; conversion Blender ponctuelle (écartée : à refaire pour chaque mod).
- Physique : convertisseur `.ini`/`.lut` vers un fragment de manifeste + pneus recalés par le temps au tour (retenu) ; conversion manuelle (écartée : pas réutilisable) ; portage du pneu AC (écarté : gros chantier, risque pour les deux voitures existantes).
- Rayon : rayon par essieu dans le solveur (retenu par l'utilisateur, plus fidèle) ; rayon arrière + compensation de hauteur (écarté).
- Tableau : écran `gt3` réutilisé (retenu) ; nouvel écran « cup » (hors périmètre).

## Pré-mortem

- Repère ou signe faux (AC +X à gauche, +Z vers l'avant) → contrat de repère avec cas chiffrés, contrôles géométriques de la GLB (empattement, voies), revue.
- Données `data/` fausses → plages de vraisemblance, valeurs de repli tracées dans `SPECIFICATIONS.md`.
- GLB trop lourde (kn5 de 140 Mo) → textures plafonnées à 2 048 px, GLB ≤ 60 Mo.
- Rayon par essieu casse l'existant → empreintes des deux voitures inchangées sans `--update-fingerprints`.
- Adhérence irréaliste → calage du rapport des temps au tour, puis essai en jeu.

## Décisions

- 2026-11-30 : worktree `C:\Projets\RacingGame-porsche992`, branche `feature/porsche-992-mod` tirée de `feature/frameview-unique` (`fb0f344`, plan 22 en cours) plutôt que de `main` (27 commits de retard sur la frontière client).
- 2026-11-30 : identifiant du véhicule `porsche_992_gt3_cup`, dossier `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/`.
