# Contrat : données de site (`content/stages/<id>/site.json`)

## Format

```json
{
  "schemaVersion": 1,
  "latitudeDeg": 34.1500,
  "longitudeDeg": -83.8130,
  "altitudeM": 290,
  "timeZone": "America/New_York",
  "northBearingOfXDeg": 0.0,
  "fitResidualM": 0.0,
  "sources": ["OpenStreetMap way …", "…"]
}
```

- `latitudeDeg` nord positif, `longitudeDeg` est positif, degrés décimaux WGS84 ; `altitudeM` au-dessus du niveau de la mer.
- `timeZone` : identifiant IANA.
- `northBearingOfXDeg` : relèvement géographique de l'axe +X du repère monde ISO de la spéciale (X, Y à gauche, Z en haut), en degrés, compté de 0 (nord) dans le sens horaire vu du dessus (90 = +X pointe vers l'est). Plage [0, 360[.
- `fitResidualM` : écart moyen, en mètres, entre la ligne médiane de `route.json` recalée et le tracé OSM. Seuil d'acceptation : 15 m.
- Direction monde d'un astre d'azimut `b` (degrés depuis le nord, sens horaire) et d'élévation `e` : `d = (cos e·cos(a−b), cos e·sin(a−b), sin e)` avec `a = northBearingOfXDeg`. Contrôle : `b = a` → +X ; `b = a − 90` → +Y.

## Valeurs de départ, à vérifier sur OSM par le prompt 01

| Spéciale | Lat. | Long. | Alt. (m) | Fuseau |
|---|---|---|---|---|
| `daytona` | 29.1852 | −81.0705 | 10 | America/New_York |
| `sebring` | 27.4544 | −81.3483 | 20 | America/New_York |
| `road_atlanta` | 34.1500 | −83.8130 | 290 | America/New_York |
| `long_beach` | 33.7650 | −118.1890 | 5 | America/Los_Angeles |
| `imola_2024` | 44.3439 | 11.7167 | 40 | Europe/Rome |

## Outil de recalage (`tools/content/site_orientation.py`)

- Entrées : `--stage <id>` (lit `content/stages/<id>/route.json`) ; `--osm <fichier GeoJSON>` mis en cache dans `tools/content/cache/osm/<id>.geojson` (requête Overpass `way["highway"="raceway"]` dans un rayon de 3 km, faite une fois ; le cache est versionné pour que l'outil soit rejouable sans réseau).
- Projection locale équirectangulaire autour de (lat, lon) ; recalage 2D rotation + translation (sans échelle, ICP point-à-segment, 50 itérations, départ par 36 angles tous les 10°) ; sortie : `northBearingOfXDeg`, `fitResidualM`.
- Chaque requête au réseau envoie un `User-Agent` générique (`RacingGame-tools`), sans nom ni adresse.
- `--write` écrit `site.json` ; sans `--write`, affiche les valeurs. Code de retour 1 si `fitResidualM` > 15.
- `tools/content/check_site.py` : chaque spéciale de `content/stages/` a un `site.json` conforme (champs, plages, fuseau reconnu par `zoneinfo`) ; code de retour 1 sinon.
