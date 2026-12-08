# Prompt 12 — Finalisation

Modèle : Haiku, thinking low

- Objectif : validations complètes, documentation, archivage ; pas de nouvelle fonctionnalité.
- Documentation : `src/RacingGame.Physics/README.md`, section de l'eau (température de l'évaporation venue de l'option `weather.temperature`) ; `content/vegetation/README.md` (phénologie, palettes, variantes nues), README du format des spéciales (`climate`, `phenology`, `grassGreen01`) ; skill `import-circuit` : étape « climat et phénologie du site » (`python -I tools/content/check_site.py`, `check_phenology.py`).
- Validation : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine. Échec : correction par un sous-agent `sonnet` demandé explicitement.
- Archivage : checklist de fin de plan (`docs/plans/README.md`).
- Essais à lister, dans Godot puis Unreal :
  - Road Atlanta, à 14:00, les 15 janvier, 15 avril, 15 juillet et 25 octobre : arbres nus, débourrement, plein été, automne ; herbe en dormance l'hiver ;
  - brume matinale (graine qui la tire) ;
  - air chaud un 15 juillet à 15:00 ;
  - météo et température proposées, puis modifiées à la main ;
  - pluie en automne ;
  - après une averse, séchage de la piste à 5 °C puis à 35 °C : nettement plus lent à froid ;
  - Sebring et Long Beach à la même date : changements discrets ;
  - « Feuillage actuel » identique à aujourd'hui.
- Retours de l'essai : à consigner pour `/write-plan 92` (plan 92 à vérifier au démarrage).
- Critère de sortie : tout est vert, le plan est archivé et l'essai est demandé.
