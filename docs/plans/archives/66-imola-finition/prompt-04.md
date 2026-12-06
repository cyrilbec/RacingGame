# Prompt 04 — Murs béton et affiches

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : `walls.001`, `whiteconc.001`, `pit_conc.001` et autres murs et bétons de l'inventaire : blocs avec joints, arêtes écaillées, coulures, traces de pneus à hauteur de roue ; pas de blanc brûlé (albédo, `look.exposure`).
- Clé `walls` en fragment `materials_look` (modèle : celle de `content/stages/long_beach/materials_look.json` et de Daytona) ; réglages (`jointSpacing`, `top`, `wear`) choisis d'après les hauteurs de l'inventaire. Murs revêtus de pneus ou de bâches : exclus.
- Affiches et bannières (`brd.001`, `imola_paint.001` et textures peintes d'après l'inventaire) : texture gardée, nette (`posters`, anisotropie) ; aucune marque ajoutée.
- Les murs ne bougent pas : matériau et shader seuls, code seulement si la clé ne suffit pas.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; matériaux pris par chaque expression, rejoués par script sur l'inventaire ; compilation et rendu reportés au prompt 12.
- Critère de sortie : matériaux traités et réglages dans « Acquis ».
