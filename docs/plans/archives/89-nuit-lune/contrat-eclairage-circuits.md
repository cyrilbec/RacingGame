# Contrat : éclairage de nuit des circuits (`content/stages/<id>/night_lights.json`)

```json
{
  "schemaVersion": 1,
  "lights": [ { "group": "pit", "kind": "Spot", "position": [x, y, z], "direction": [x, y, z], "candela": 20000, "outerConeDeg": 60, "colorK": 4000, "rangeM": 60, "castsShadows": false } ],
  "fixtures": [ { "group": "pit", "position": [x, y, z], "sizeM": [0.6, 0.3], "luminanceNits": 20000, "colorK": 4000 } ],
  "emissiveMaterials": [ { "match": "<expression de nom de matériau>", "luminanceNits": 150, "colorK": 3500, "litFraction": 0.6 } ],
  "sources": ["…"]
}
```

- Repère ISO de la spéciale, mètres. `group` ∈ `pit`, `paddock`, `street`, `oval`, `building`, `sign`. `fixtures` : appareils visibles (émissif seul, sans lumière) ; `lights` : sources réelles, regroupées (une source par grappe d'appareils proches).
- `litFraction` : part des fenêtres allumées (tirage par instance, graine fixe).
- Description publiée (`rg_content_describe_stage`, bloc `nightLights`) : chaque entrée `emissiveMaterials` porte en plus `assets`, les noms d'asset (tout caractère hors `[A-Za-z0-9_-]` devient `_`) des matériaux du GLB que `match` retient, résolus par l'hôte ; un client ne lit aucun fichier de circuit ni n'évalue `match`.
- Méthode : OSM (`highway=street_lamp`, `man_made=mast`, `light_source`), photos aériennes et photos de course de nuit (sources citées) ; à défaut, lampadaires le long des voies OSM tous les 30 m. Positions converties par `site.json` (`northBearingOfXDeg`).
- Réalité visée : Daytona, l'anneau éclairé et l'intérieur sombre hors stands ; Sebring, Road Atlanta et Imola, les stands et le paddock seulement ; Long Beach, l'éclairage urbain et les fenêtres d'hôtels.
- Plafonds : mesurés au prompt 12 (`docs/plans/archives/heure-nuit-saisons-sondes.md`, « Mesures du plan 89 ») : Long Beach, 48 sources, coûte au plus 0,2 ms ; les plafonds de départ sont donc conservés : sources réelles ≤ 128 (Unreal) et ≤ 48 visibles (Godot, coupées à 150 m) ; `castsShadows` vrai pour 4 sources au plus par circuit. Ils sont des constantes de `check_night_lights.py` et des clients, modifiables en un endroit par moteur.
- `tools/content/check_night_lights.py` : schéma, plages, plafonds ; code de retour 1 sinon.
