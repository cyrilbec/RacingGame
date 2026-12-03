# Prompt 07 — Asphalte : granulats, pavage hexagonal, variations

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-asphalte.md](contrat-asphalte.md), [contrat-etat-route.md](contrat-etat-route.md).

- Objectif :
  - textures CC0 versionnées ;
  - `Track/AsphaltDetail.gdshaderinc`, appelé par `RoadSurface.gdshader` et par `AcMultilayer.gdshader` (branche `road_state`), sur les matériaux `road` et `kerb`.
  - Le grain répétitif d'AC disparaît sans perdre les marquages ni les raccords d'origine.
- Fichiers de départ :
  - `src/RacingGame.Client/Track/RoadSurface.gdshader`, `RoadState.gdshaderinc` (prompt 06) et `AcMultilayer.gdshader` (`detail_sample`, ~45-55, remplacé pour la route seulement) ;
  - `src/RacingGame.Client/Track/StageMaterials.cs` (`ApplyRoad`) : chargement des textures, une seule fois, en uniformes de matériau.
- Formules : celles du contrat, sans en inventer. Si un réglage semble mauvais sur la planche, ne retoucher que les constantes nommées (échelle de tuile, ±6 %, 12 %, exposant 0,8), au plus deux itérations, et noter les valeurs finales dans le contrat.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 07-asphalte -Compare 06-etat-route`, puis `-Tag 07-asphalte-ultra -Quality Ultra -Compare 06-etat-route-ultra`. À montrer :
  - `aerien` : aucune répétition visible, variations larges présentes ;
  - `rasant` : granulats nets, sans scintillement de reflets ;
  - `ligne` : pas de moiré au loin ;
  - au mouillé : gomme et eau toujours au-dessus du grain.
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0 (sinon le hachage hexagonal passe à une seule lecture en Haut et le contrat est corrigé) ; `ATTRIBUTION.md` présent.
- Acquis à proposer : id Poly Haven retenu ; constantes finales ; `gpu_ms`.
