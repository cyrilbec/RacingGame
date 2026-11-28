# Chantier « plat visible » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-28)

- Le client intègre sa propre rotation (`VehicleView.Wheels.cs`, `SpinRadians −= ω·dt`). Elle part de 0 à chaque essai et dérive de la phase du solveur (`_wheelSpinAngle`, `VehicleSimulator.cs` `UpdateWheelRotation`) : le plat ne peut pas être placé au bon endroit. C'est la limite citée dans `docs/tire-model.md` (§ Plats).
- Seule la profondeur maximale par roue est publiée (`TireFlatSpotDepthMm`), sans position ni largeur.
- `VehiclePresentationInterpolator` interpole entre les deux derniers pas vus à deux images, pas entre deux pas consécutifs : la roue peut y tourner de plus de π, d'où le déroulement d'angle par `ω`.
- Le shader de déformation travaille dans le repère de roue sans rotation (`tire_down`, `tire_forward`) et utilise 7 `instance uniform`. Passer la position du lobe en angle depuis le contact évite d'y ajouter un repère matière.
- Profondeurs réelles : 0,3 à 3 mm. Le creux seul ne se voit presque pas, et pas du tout à la vitesse de rotation. D'où la marque de surface (bande glacée) et le gain d'affichage, comme le ×6 du HUD.

## Décisions

- 2026-11-28 : publier des lobes (deux au plus par roue) plutôt que les 64 cases. Une copie de 256 flottants par pas dans le triple tampon n'est pas justifiée pour l'affichage, et les instance uniforms ne prennent pas de tableaux.
- 2026-11-28 : le HUD ne montre pas le plat dans son profil, car il passerait sous la vue de côté à la fréquence de roue et clignoterait. Il garde la profondeur chiffrée.
- 2026-11-28 : défaut `flatSpotGain` = 1 (physique). La valeur finale sera choisie à l'essai en jeu (prompt 03).
