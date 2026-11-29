# Chantier « pluie-pare-brise » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-28)

- `WindscreenWater.FlowDirectionGlass` était binaire : (0, −1), ou (0, +1) au-delà de `BlowOffSpeedMps`. Seul |air.X| était lu ; ni l'accélération, ni l'orientation, ni la dérive n'intervenaient.
- Le shader faisait osciller chaque goutte de ±0,25 cellule dans sa cellule (`slide` 0,02 pour les grosses, 0 pour les petites) : les gouttes paraissaient figées.
- `VehicleBodyMotion` fournit déjà la vitesse et la force spécifique dans le repère de la caisse (`VehiclePresentContext.Motion`), sans que l'eau du pare-brise s'en serve.
- La météo (`WeatherTimeline`, `WeatherPresets`) n'a pas de vent.
- Les balais effaçaient par secteur (32 par balai) sans transporter l'eau.

## Décisions

- 2026-11-28 : solution A retenue, un champ de gouttes déplacé par taille. Écartées : B, gouttes individuelles simulées sur le processeur (≈ 256, coût modéré) ; C, film d'eau calculé sur le GPU (coût et complexité dans Godot). B reste possible si l'essai en jeu montre trop de gouttes qui bougent en bloc.
- Deux tailles de gouttes : r = 2 mm et 0,4 × r. Lois d'échelle : aéro par unité de masse ∝ 1/r, accrochage ∝ 1/r², mobilité ∝ r². Le gain aéro est calé sur `BlowOffSpeedMps` pour garder le seuil existant.
- Vent : entrée `WindWorldMps` seulement, à zéro. L'ajout du vent à la météo (particules, IA) est un autre chantier.
- Dépôt de fin de course : `EdgeWater`, hors de la course, sinon la course retour l'efface aussitôt.
- Modèles : Haiku pour le modèle et le branchement (contrats au niveau des formules), Sonnet pour le shader, qu'on ne peut vérifier que dans Godot.
