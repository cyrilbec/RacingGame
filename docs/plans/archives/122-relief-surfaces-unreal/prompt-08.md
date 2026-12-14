# Prompt 08 — Mesure finale sur les quatre spéciales et préréglages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure.md](contrat-mesure.md), [contrat-reglages.md](contrat-reglages.md).

- Objectif : vérifier le « réussi si » du cadrage sur sebring, daytona, long_beach et road_atlanta, et caler les préréglages si un seuil n'est pas tenu.
- Fichiers de départ : `tools/unreal/capture-track-render.ps1`, `tools/unreal/compare-captures.ps1`, `tools/unreal/capture_relief_views.json` ; références `p122-ref-*` (acquis 01) ; en cas d'ajustement seulement : `RenderSettingTable.UnrealPreset` et `RacingRenderQuality.cpp` (`Rows`), toujours modifiés ensemble.
- Mesures, par spéciale, Haut, vues `track` et `relief` :
  1. tout actif (`-rgrelief=1 -rgkerbs=1`) ;
  2. tout coupé (`-rgrelief=0 -rgkerbs=0`) ;
  3. `compare-captures.ps1` 2 contre 1 (surcoût, effet) et 2 contre `p122-ref` (neutralité).
- Contrôles supplémentaires : planche `relief-*` inspectée pour fissures, clignotement, sol qui flotte ou s'enfonce sous les roues (vue `car` à Sebring : `-Views car` avec relief actif) ; journal `RG_RENDER_SETTINGS` d'un lancement sans forçage avec 37 et 38 réglés à Coupé dans `render-settings.json` du dossier utilisateur : les valeurs lues sont 0 (le choix du lanceur atteint Unreal).
- Critère de sortie : seuils du contrat tenus (surcoût Sebring ≤ 1,0 ms ; neutralité ; effet visible) ; écarts sur les trois autres spéciales consignés ; préréglage ajusté seulement si un seuil échoue, avec la raison.
- Acquis à proposer : tableau court par spéciale (surcoût, écart de luminance moyen), préréglages finals, chemin des planches pour l'essai en jeu.
