# Contrat — Écoulement transversal et vent advecté

Lu par les prompts 01, 05 et 06.

## Écoulement transversal (vol, ±180° en tangage)

- Manifeste `aerodynamics.body` : `planformAreaM2` (m², ≥ 0, défaut 0 = désactivé, identique au bit près), `planformCentroidMeters` `[x, y, z]` (repère géométrique, défaut `positionMeters`), `crossflowDragCoefficient` (sans unité, 0 à 2, défaut 1,15, lu seulement si la surface est positive).
- Vitesse air locale au centroïde, axes caisse : `v_a = R⁻¹ (v + ω × r − vent) = (u, v, w)`.
- Effort, axes caisse : `F = −½ ρ C_dc A_p w |w| ẑ_caisse`, appliqué au centroïde ; moment `r × F`. Pondération basse vitesse existante (poids lissé sous 1 m/s) appliquée.
- Le terme est impair en `w` : voiture sur le toit (180°) et sur ses roues donnent des efforts opposés de même module. Il s’ajoute aux termes existants, sans les remplacer ; il est négligeable en roulage (`w` petit).
- Cas (ρ 1,225, `C_dc` 1,15, `A_p` 8 m²) : `w` = 10 m/s donne 563,5 N ; une masse de 1 300 kg en chute à plat sans sol atteint 47,573 m/s (ε = 0,05 m/s). Orientation fixée dans le scénario (rotation annulée à chaque pas) : le modèle n'impose pas de couple stabilisant.
- Télémétrie : la force transversale s’ajoute aux forces signées en axes caisse ; aucun nouveau champ obligatoire.

## Vent advecté par voiture

- `WindModel.EvaluateAt(double t, Vector3 positionMeters)` : `ĥ` = direction horizontale du vent moyen (vers laquelle il souffle), `U` = vitesse moyenne à `t`. Retourne `Evaluate(t − (p · ĥ) / max(U, 1))`. Calme (`U` = 0) : identique à `Evaluate(t)`.
- `PhysicsSession` appelle `SetWind` par voiture avec la position de son état du pas précédent, au lieu d’un vecteur commun. Ordre par indice, 0 allocation.
- Cas : une voiture à l’origine reçoit exactement `Evaluate(t)` ; une voiture à 50 m en aval par vent moyen de 10 m/s reçoit `Evaluate(t − 5)`.
- Les scénarios de vent existants restent identiques pour une voiture à l’origine ; tout autre écart est une conséquence attendue du décalage de phase, à justifier par ce cas.
