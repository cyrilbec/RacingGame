# Prompt 08 — Vibreurs : relief, usure, gomme

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-asphalte.md](contrat-asphalte.md), [contrat-etat-route.md](contrat-etat-route.md).

- Objectif : `Track/KerbDetail.gdshaderinc`, appelé quand `road_kind == 1` (`RoadSurface`) ou pour un matériau `kerb` (`AcMultilayer` avec `road_state`), entre `asphalt_detail` et `road_state_apply`.
- Formules :
  - **Épaisseur de peinture** : `p = smoothstep(0,45, 0,6, luminance(base))`. Relief de 2 mm par une normale tirée de `dFdx(p)` et `dFdy(p)` (bord de bande en léger relief).
  - **Usure** : `u = clamp(road_rubber(so).r × 1,5, 0, 1)`. Masque `m = step(1 − 0,6·u, bruit(so × (6, 12)))`. Là où `m = 1`, la peinture laisse voir un béton gris : albedo 0,32, rugosité 0,85.
  - **Peinture mouillée** : avec `w` de `road_state_apply`, rugosité `mix(r, 0,08, w)`, sans flaque sur la peinture (eau stagnante × 0,3).
  - **Détail d'asphalte atténué** à 30 % (`kind = 1`, déjà dans le contrat).
- Fichiers de départ : `src/RacingGame.Client/Track/RoadSurface.gdshader`, `AcMultilayer.gdshader`, `RoadState.gdshaderinc` et `AsphaltDetail.gdshaderinc`.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 08-vibreurs -Compare 07-asphalte`, puis `-Tag 08-vibreurs-ultra -Quality Ultra -Compare 07-asphalte-ultra`. Vue `vibreur` :
  - bords de bande lisibles ;
  - usure à l'intérieur du virage seulement ;
  - aspect glissant au mouillé.
- Critère de sortie : aucun matériau `kerb` sur un circuit = rien à faire, à signaler, et la planche montre l'absence de régression. `gpu_ms` en Haut ≤ 7,0.
- Acquis à proposer : nombre de matériaux `kerb` traités ; `gpu_ms`.
