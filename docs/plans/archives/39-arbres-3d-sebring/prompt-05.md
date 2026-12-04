# Prompt 05 — Cuisson des imposteurs

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-especes.md](contrat-especes.md), [contrat-imposteurs.md](contrat-imposteurs.md).

- Objectif : cuire les deux atlas d'imposteur (albédo + alpha, normale) de chacune des 15 variantes, et ajouter `impostorSizeM` aux `extras`.
- Fichiers de départ :
  - `tools/blender/vegetation/build.py` (boucle des variantes, export) ;
  - `tools/blender/vegetation/common.py` (`card_material`, aperçu).
- `tools/blender/vegetation/impostor.py` :
  - copie temporaire des matériaux en émission seule (albédo × `ao` ; pour les cartes, alpha coupé à 0,5), monde noir, film transparent ;
  - passe de normales en repère caméra (`AOV` ou matériau qui émet `normale_caméra · 0,5 + 0,5`) ;
  - 8 rendus orthographiques, assemblés avec numpy ; débordement de couleur de 2 pixels ;
  - restaurer les matériaux avant l'export glTF.
- Appel depuis `build.py` après l'export de chaque variante. Option `-NoImpostor` du lanceur pour itérer sur une essence.
- Planche `artifacts/vegetation/imposteurs-planche.png` : pour chaque essence, l'atlas albédo de la variante 0 et, à côté, le LOD0 rendu sous le même angle (vue k = 1), pour comparer teinte et silhouette.
- Lancer `./tools/blender/vegetation/build-vegetation.ps1 -Species tous`.
- Scénarios d'itération : aucun. Fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : 30 atlas (15 × 2) en 2048×1024 ; `impostorSizeM` dans les 15 `.glb` ; teinte moyenne de l'imposteur à moins de 5 % de celle du LOD0 sur la planche (moyenne RGB des pixels opaques, à mesurer). **Règle `rendu`**.
- Acquis à proposer : écart de teinte mesuré par essence ; durée de cuisson totale.
