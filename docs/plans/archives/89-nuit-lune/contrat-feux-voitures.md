# Contrat : feux des voitures (`content/vehicles/<id>/vehicle.json`, bloc `lamps`)

```json
"lamps": {
  "headlights": { "anchors": ["HeadlightLeft", "HeadlightRight"], "candela": 30000, "innerConeDeg": 8, "outerConeDeg": 28, "pitchDownDeg": 1.0, "colorK": 5600, "lens": ["<matériau>"] },
  "tail":       { "anchors": ["BrakeLightLeft", "BrakeLightRight"], "lens": ["<matériau>"], "luminanceNits": 300, "brakeLuminanceNits": 1500, "color": [1.0, 0.05, 0.02] },
  "rain":       { "anchors": ["<ancre>"], "lens": ["<matériau>"], "luminanceNits": 2000 },
  "dashboard":  { "nightDim": 0.35 }
}
```

- Valeurs de départ d'après les feux LED de GT3 (homologation ECE : 20 000 à 40 000 cd en feu de route) ; à confirmer par la fiche de chaque voiture (`SPECIFICATIONS.md`).
- Ancres : nœuds de `model.tscn` (Godot) et sockets du maillage importé (Unreal, `tools/unreal/import_content.py`). Ancre absente : `Bloqué (échec : ancre <nom>)`.
- `vehicle.schema.json` : bloc `lamps` facultatif ; voiture sans bloc : aucun feu de nuit.
- Godot : énergie de projecteur = `candela / 59300` (1 énergie = 59 300 lx, soleil sec 1,4 à la référence 48°) ; portée 120 m ; émissif des lentilles = `luminanceNits / 59300 × EmissiveScale × 2^(−ExposureOffsetEv)`, puis compressé par `EmissiveScale` seulement (cf. modèle).
- Unreal : `USpotLightComponent` en candela (`ELightUnits::Candelas`), portée 12 000 cm ; émissif des lentilles en nits × `EmissiveScale`.
- Tableau de bord : émissif × `EmissiveScale` × `nightDim` quand `TrackLightsOn` vaut 1 (même seuil d'éclairage que la piste).
