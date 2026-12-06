# Prompt 04 — Murs béton et affiches

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : `barr_twall_new_001_diff`, `barr_dayt_cement_001`, `concreteblock_001`, `impact_cement_002`, `impact_001`, `barr_jersey_default_001_diff4`, `terr_dayt_lakewall_001`, `bldg_dayt_infield_wall_*` : blocs avec joints, arêtes écaillées, coulures, traces de pneus à hauteur de roue ; pas de blanc brûlé (albédo, `look.exposure`).
- Clé `walls` en fragment `materials_look` (modèle : celle de `content/stages/long_beach/materials_look.json`) ; réglages (`jointSpacing`, `top`, `wear`) choisis d'après les hauteurs de l'inventaire. Murs revêtus de pneus ou de bâches : exclus.
- Affiches et bannières (`barr_dayt_rolexbanner_001`, `daytonalogosbarrier`, `sing_dayt_*`, `sign_dayt_*`, `BILLBOARD_SHEETS`, `*LOGOGROUND`) : texture gardée, nette (`posters`, anisotropie).
- Les murs ne bougent pas : matériau et shader seuls, code seulement si la clé ne suffit pas.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; matériaux pris par chaque expression, rejoués par script sur l'inventaire ; compilation et rendu reportés au prompt 12.
- Critère de sortie : matériaux traités et réglages dans « Acquis ».
