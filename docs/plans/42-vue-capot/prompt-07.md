# Prompt 07 — Calage des trois voitures sur les références

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-manifeste-capot.md](contrat-manifeste-capot.md), [contrat-camera-capot.md](contrat-camera-capot.md).

- Objectif : poser le marqueur `HoodCamera` et le bloc `visual.hoodCamera` des trois voitures pour reproduire les mesures de référence.
- Entrée : le tableau de `docs/plans/42-vue-capot/constats-rendu.md` (prompt 01).
- Fichiers : `model.tscn` et `vehicle.json` de `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/`, `2024_porsche_992_gt3_r/` et `mercedes_amg_gt3/`.
- Méthode, par voiture :
  - partir d'une caméra posée sur le capot, environ 5 à 10 cm au-dessus de la tôle, dans l'axe ;
  - ajuster la hauteur et le recul du marqueur, puis `pitchDownDegrees` et `fovDegrees`, jusqu'à ce que `capot`, `horizon` et `largeur` de la vue `capot` de `tools/capture-car-render.ps1` soient à ±3 % de la référence ;
  - mettre le bloc `mount` aux valeurs par défaut du contrat.
  Voiture sans référence : caméra au milieu du capot, 8 cm au-dessus, 6°, 72°, et le signaler.
- Ajouter à `constats-rendu.md` les mesures finales et l'écart par voiture.
- Scénarios d'itération : `RG_ONLY=contrat|manifeste|support de caméra capot`. Le vibreur d'Imola utilise désormais la vraie position du marqueur s'il la lit ; sinon, laisser le scénario tel quel.
- Essai en jeu restant (pour l'utilisateur) : tour de Sebring en 911 Cup, vue capot, à côté d'une vidéo embarquée. Juger le cadrage, puis le tremblement sur les vibreurs et les bosses. Paramètres de `mount` à retoucher au besoin.
- Critère de sortie : écarts ≤ 3 % pour chaque voiture avec référence. Acquis : position du marqueur, inclinaison et FOV par voiture.
