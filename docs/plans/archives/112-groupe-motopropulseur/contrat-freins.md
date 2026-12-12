# Contrat — Freins : friction selon la température et thermique du disque

Lu par les prompts 01, 03, 07 et 12. Bloc `physics.brakes.thermal` absent = code historique (7000 ; 0,003 ; 20 à 950 °C) au bit près.

## Manifeste (`physics.brakes.thermal.front` et `.rear`)

| Champ | Unité | Rôle |
| --- | --- | --- |
| `discMassKg` (m) | kg | Masse thermique du disque |
| `discSpecificHeatJPerKgK` (c) | J/(kg·K) | Fonte ≈ 460, carbone-carbone à sourcer |
| `coolingAreaM2` (A) | m² | Surface d’échange |
| `convectionBaseWPerM2K` (h0) | W/(m²·K) | Convection à l’arrêt |
| `convectionSpeedCoefficient` (k) | W/(m²·K)/(m/s)^0,8 | Convection forcée |
| `emissivity` (ε) | 0–1 | Rayonnement |
| `heatToDiscFraction` (f) | 0–1 | Part de la chaleur reçue par le disque |
| `frictionCurve` | [[°C, μ]] | Coefficient plaquette–disque ; interpolation linéaire, constant hors plage |
| `nominalFriction` (μ_nom) | — | μ auquel `frontBrakeTorqueNm` et `rearBrakeTorqueNm` sont définis |
| `maxTemperatureC` | °C | Borne haute de l’état (défaut 1200) |

## Équations

```
couple    = Brake · T_max · μ(T_d)/μ_nom · AbsPressure      même facteur dans RemovedBrakeTorque ; frein à main inchangé
Q         = brakeHeatWatts historique · f
h         = h0 + k·V^0,8                                     V = norme de la vitesse du châssis, m/s
dT/dt     = (Q − h·A·(T_d − T_a) − ε·σ·A·((T_d+273,15)⁴ − (T_a+273,15)⁴)) / (m·c)
T_d       = clamp(T_d + dT/dt·dt, −40, maxTemperatureC)      Euler explicite, σ = 5,670e-8
T_a       = ambiante météo (branchement du plan 109, prompt 04) ; 20 °C si absente
```

L’état `_brakeDiscTempC` reste l’unique état publié : tableau de bord, rendu et son le lisent comme aujourd’hui.

## Cas

| Cas | Entrées | Attendu |
| --- | --- | --- |
| B1 | m 7, c 460, A 0,25, h0 10, k 8, ε 0,6, V 50, T_d 500, T_a 20, Q 200 kW, f 0,9 | h 192,922 ; convection 23 150,64 W ; rayonnement 2 976,18 W ; dT/dt 47,7867 K/s (± 1e-3) |
| B2 | courbe [[100; 0,30], [400; 0,45], [650; 0,45], [900; 0,25]], μ_nom 0,45, T_max 3000 N·m, pédale 1 | couple 2000 / 2500 / 3000 / 2333,333 / 1666,667 N·m à 50 / 250 / 500 / 775 / 1000 °C |
| B3 | Bloc absent | Empreintes et scénarios de freinage historiques identiques au bit près |
| B4 | B1 sans chaleur, V 0 puis 50 | refroidissement plus rapide à 50 m/s ; T_d ne descend jamais sous T_a |
