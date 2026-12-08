# Contrat : phénologie (`content/vegetation/phenology.json`) et herbe

```json
{
  "schemaVersion": 1, "referenceLatitudeDeg": 35, "latitudeShiftDaysPerDeg": 3.0,
  "species": {
    "<id>": { "habit": "deciduous|semi|evergreen", "minLeaf": 0.0,
              "budBreakDoy": 95, "fullLeafDoy": 125, "colorStartDoy": 285, "colorPeakDoy": 305, "leafFallEndDoy": 330,
              "bloomStartDoy": null, "bloomPeakDoy": null, "bloomEndDoy": null,
              "springFlushStartDoy": null, "springFlushEndDoy": null,
              "autumnPalette": "<id>|null", "bloomColor": [r, g, b] | null, "sources": ["…"] }
  }
}
```

- Les 19 essences de `species.json`, avec leur rang. Sources : USA-NPN (Nature's Notebook, Phenology Visualization Tool) et services de vulgarisation des universités pour les États-Unis ; PEP725 pour l'Europe. Ce qui est estimé porte `"estimated": true`.
- Décalage par latitude : dates de printemps + `s·(lat − 35)`, dates d'automne − `s·(lat − 35)`.
- `site.json` : bloc `phenology` facultatif, `{ "springShiftDays": 0, "autumnShiftDays": 0, "overrides": { "<id>": { "habit": "semi", "minLeaf": 0.7 } } }`.
- `site.json` : `grassGreen01` (12 valeurs, au 15 du mois, 1 = herbe actuelle). Road Atlanta : gazon d'été en dormance l'hiver (sous 0,3 de décembre à février) ; Floride : creux d'hiver discret (≥ 0,8) ; Imola : creux d'été (≥ 0,5) ; Long Beach : stable (≥ 0,9).

## Modèle (`RacingGame.Frontend/Sky/SeasonModel.cs`)

Jour `d` de 1 à 365 (le 366e jour compte comme le 365e) ; dates décalées.
- `Leaf` (caduc) : 0 avant `budBreak` ; linéaire de 0 à 1 entre `budBreak` et `fullLeaf` ; 1 jusqu'à `colorPeak` ; linéaire de 1 à 0 entre `colorPeak` et `leafFallEnd`. Semi-persistant : `max(Leaf, minLeaf)`. Persistant : 1.
- `Autumn` : linéaire de 0 à 1 entre `colorStart` et `colorPeak`, 1 jusqu'à `leafFallEnd`, 0 sinon.
- `Bloom`, `SpringFlush` : triangle (début, pic ou milieu, fin), 0 si absents.

## Cas (`SeasonScenarios.cs`, contrôle « ciel : saisons »)

| Essence fictive (dates du gabarit ci-dessus), latitude 35 | Attendu |
|---|---|
| d = 110 | `Leaf` 0,5 |
| d = 295 | `Autumn` 0,5, `Leaf` 1 |
| d = 317,5 | `Leaf` 0,5 |
| latitude 37, d = 116 | `Leaf` 0,5 (printemps + 6 jours) |
| semi-persistant `minLeaf` 0,6, d = 20 | `Leaf` 0,6 |
| `grassGreen01` janvier 0,2, février 0,4, d = 30 | 0,2 + 0,2·15/31 ± 0,005 |
