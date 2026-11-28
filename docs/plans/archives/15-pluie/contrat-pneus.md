# Contrat — composés et aquaplanage

Lu par les prompts 04, 05, 06. Un prompt peut ajouter, pas renommer. Les constantes sont des valeurs initiales.

## Aquaplanage par roue (prompt 04 ; actif seulement avec `TrackWaterState`, sinon formule actuelle)

- `h` : hauteur d'eau au centre du contact ; `p` : pression instantanée du pneu (kPa) ; `t` : bande restante (1 − usure).
- `v_H = 1,76 · √p` m/s (Horne).
- `h_eff = max(0, h − EvacuationMeters · t)` (`EvacuationMeters` du composé : slick 0).
- `v_on = v_H · clamp((0,003 / h_eff)^0,3, 1, 2,5)`.
- Portance `λ = smoothstep(0,75 · v_on, 1,1 · v_on, v) · clamp(h_eff / 0,0003, 0, 1)`.
- Effets : adhérence × `(1 − 0,85 · λ)` ; demi-longueur d'empreinte du modèle à brosses × `(1 − 0,8 · λ)` (le couple d'auto-alignement tombe sans effet artificiel).
- `WheelTelemetry.AquaplaningLift01` publie `λ`.

## Composés (`vehicle.json`, prompt 05)

```json
"tires": {
  "compounds": {
    "default": "slick",
    "list": [
      { "name": "slick", "label": "Slicks", "compound": { … }, "surfaces": { "tarmacDry": { … }, "tarmacWet": { … } },
        "treadDepthMm": 0, "evacuationMm": 0 },
      { "name": "wet", "label": "Pluie", "compound": { … }, "surfaces": { … },
        "treadDepthMm": 3, "evacuationMm": 1.2,
        "modelOverrides": { "optimalMinC": 40, "optimalMaxC": 75, "hotGripLoss": 0.45, "wearRate": 0.006 } }
    ]
  }
}
```

- Sans `compounds` : les champs actuels (`compound`, `surfaces`) forment un composé unique `slick`, au bit près.
- Avec `compounds` : `compound`/`surfaces` de premier niveau interdits (erreur de chargement claire).
- Résolution : `VehicleSpecs` est construit pour un nom de composé (`null` = `default`) ; nom inconnu = erreur. `VehicleSpecs.TireCompoundName` et `EvacuationMeters` portés par les specs.
- `StageSetup.TireCompound` (`string?`), enregistré dans le rejeu (prompt 06).

## Pneu pluie : estimations initiales (Porsche, AMG par analogie)

- Sec : adhérence latérale et longitudinale × 0,80 du slick.
- Mouillé : multiplicateurs `tarmacWet` portant `μ` latéral mouillé à environ 1,4 fois celui du slick mouillé.
- Fenêtre 40–75 °C, surchauffe et usure rapides sur le sec (valeurs ci-dessus).
