# Prompt 11 — Façades et vitrages

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : vitres réfléchissantes (59 matériaux `*lass*`), brique, crépi, béton et tôle avec relief ; centre de congrès et sa fresque nets ; tours lointaines non plates.
- Classement par familles (`vitrage`, `crepi`, `beton`, `tole`) par expressions sur les noms de l'inventaire ; les textures peintes (fresques, enseignes) restent. Comptes par famille contrôlés par script.
- Données seules (fragment `materials_look`) ; code seulement si une famille manque.
- Contrôles : `python -I -m json.tool` sur chaque JSON modifié ; comptes par famille rejoués par script ; `verify_stage_materials.gd` (Godot, un seul processus à la fois).
- Critère de sortie : comptes par famille dans « Acquis ».
