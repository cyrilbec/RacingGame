# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-brosse.md](contrat-brosse.md).

- Objectif : relire `git diff main...HEAD` limité à `src/` et `content/`, en se concentrant sur `DiscreteBrushModel`, `TirePressureLaw`, `_radialRate` et l'aiguillage retiré.
- Points à vérifier :
  - signes ISO 8855 de `v_s`, de `M_b` (terme `−y_i f_ix`) et du bord d'attaque en marche arrière ;
  - unités (bar relatifs, N/m², N/m, m) ;
  - `τ_i` à l'entrée d'un élément ; `e = F/c` en fin de pas ;
  - masque de glissement au-delà de `ElementCount` ;
  - aucune allocation ni LINQ dans le pas ;
  - état complet dans `Save` et `Load` ;
  - `_radialRate` recalculé après `LoadState` ;
  - aucun paramètre de forme de chasse restant.
- Corriger les erreurs de signe ou d'unité. Le reste se signale dans le compte rendu.
- Ne pas modifier `src/RacingGame.Physics.Headless/BrosseDiscretiseeScenarios.cs`, ni ses libellés et seuils. Un seuil faux se signale `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=brosse discrétisée|pression :|texture FFB|Empreinte`. Une correction qui change l'empreinte se signale et se régénère une fois, avec un incrément de `PhysicsModelRevision.Current`.
- Critère de sortie : constats listés, corrections committées, ou « aucun écart ».
