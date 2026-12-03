# Prompt 18 — Familles hors route

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-familles.md](contrat-familles.md), [contrat-asphalte.md](contrat-asphalte.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : murs, barrières, rails et murs de pneus gagnent un grain PBR et réagissent à la pluie, comme l'asphalte. Ligne « 18 » de la table.
- Fichiers de départ, dans `src/RacingGame.Client/Track/` :
  - `StageMaterials.cs` : `ApplySoil` (~87-108) comme modèle de parcours ; `ApplyRoad` (prompt 06) ;
  - `StageCatalog.cs` : `LoadVisual` (~17-33), ordre des appels ;
  - `RoadSurface.gdshader` (prompt 06) : reprise des uniformes du `StandardMaterial3D` ;
  - `AsphaltDetail.gdshaderinc` (prompt 07) : anti-crénelage spéculaire et fondu au loin, à déplacer dans `SurfaceDetail.gdshaderinc` sans changer le résultat de l'asphalte.
- Étapes :
  1. Textures `beton` et `metal` téléchargées, avec `ATTRIBUTION.md`.
  2. Noms des matériaux d'Imola et de Sebring lus dans le chunk JSON de leurs GLB (script jetable, lecture seule). Écrire `stages/imola_2024/materials_look.json` et `stages/sebring/materials_look.json`, avec des regex prudentes : un nom douteux reste hors famille.
  3. `SurfaceDetail.gdshaderinc`, `TrackSurface.gdshader`, `SurfaceFamilies.cs`, puis `StageMaterials.ApplyFamilies`.
  4. Journal au chargement : `FAMILLES <id> beton=<n> metal=<n> pneus=<n>` (surfaces remplacées).
- Contrôle de non-régression : la planche de l'asphalte (vues `rasant` et `aerien`) doit rester identique à `17-sondes` à l'œil.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 18-familles -Compare 17-sondes`, puis `-Tag 18-familles-ultra -Quality Ultra -Compare 17-sondes-ultra`. Vues `depart`, `ligne` et `pont` (Sebring), au sec et mouillé : grain visible de près, sans moiré au loin ; murs assombris sous la pluie.
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0 ; aucun panneau, aucune publicité ni marquage délavé.
- Acquis à proposer : identifiants des textures ; nombre de surfaces par famille et par circuit ; `gpu_ms`.
