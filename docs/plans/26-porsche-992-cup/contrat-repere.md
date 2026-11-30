# Contrat — repères et unités

Lu par les prompts 04, 05, 06.

## Repères

| Repère | +X | +Y | +Z | Origine |
|---|---|---|---|---|
| Assetto Corsa (kn5, `.ini`) | gauche | haut | avant | centre de gravité (`.ini` physiques) ; origine du kn5 pour la géométrie |
| GLB / Godot (`vehicles/README.md` ~l.95) | droite | haut | arrière (avant = −Z) | celle du kn5, normalisée ensuite par `VehicleModelNormalizer` |
| Physique du manifeste (`massComponents`, aéro, sondes) | avant | gauche | haut | celle des `massComponents` de la GT3 R ; à confirmer dans `vehicles/README.md` (grep `massComponents`) et à écrire dans « Acquis » |

- AC → GLB : `(x, y, z) ↦ (−x, y, −z)` (rotation de 180° autour de Y, sans miroir ; l'ordre des sommets des triangles ne change pas).
- AC → physique : `(x, y, z) ↦ (z, x, y + h)`, `h` = hauteur du centre de gravité au-dessus du sol, puis translation de l'origine AC (le CG) vers l'origine physique du jeu.
- Contrôle de signe : `DRIVEREYES=0.3229,0.9327,−0.2467` (conduite à gauche) donne y_physique = +0,323 (à gauche) et x_GLB = −0,323. `FUELTANK POSITION=0,−0.07,1.55` est à l'avant : x_physique = +1,55 avant translation.

## Grandeurs dérivées (cas de référence, à 1e-3 près)

- Position du CG : `CG_LOCATION=0.404` est la part de masse sur l'avant. Avec l'empattement réel de 2,459 m : distance du CG à l'essieu avant = (1 − 0,404) × 2,459 = 1,4656 m ; à l'essieu arrière = 0,9934 m.
- Hauteur du CG : h = ((R_av − BASEY_av) + (R_ar − BASEY_ar)) / 2 = ((0,325 + 0,079) + (0,355 + 0,068)) / 2 = 0,4135 m.
- Inertie : `INERTIA=1.7,1.1,3.6` = boîte (largeur, hauteur, longueur) ; I = m/12 · (a² + b²). Avec m_châssis = 1 260 kg : roulis (axe X physique) = 1260/12 · (1,7² + 1,1²) = 430,5 ; tangage = 1260/12 · (3,6² + 1,1²) = 1 487,9 ; lacet = 1260/12 · (3,6² + 1,7²) = 1 664,3 kg·m². Ordre `[roulis, tangage, lacet]`, comme la GT3 R.
- Masses : châssis = 1 260 kg (masse réelle de la 992 GT3 Cup, sans pilote ni carburant). Le `TOTALMASS=1350` du mod (pilote compris) donne 1 350 − 80 = 1 270 kg : écart de 10 kg, la valeur réelle prime.

## Unités

AC : mètres, kg, N·m, N/m, N·s/m, degrés pour les angles des `.ini` (`STATIC_CAMBER`, `STEER_LOCK`, `ANGLE` d'aileron). Manifeste : SI, angles en radians sauf les clés suffixées `Deg`.
