# Prompt 09 — Bâtiments, véhicules et mobilier de bord

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : bâtiments (`ratl_buildings_1`, `RATL_BUILDINGS_2` à `4`, `ratl_newbuilding`(`_interior`), `RATL_brickwall`, `ratl_windows`, `RATL_Left_pits`) avec vitres réfléchissantes et relief ; voitures et camions (`vehicles_1`, `ratl_vehicles2`, `vehicles_traffic`) en `vehicule` ; tentes en `toile` ; groupes électrogènes et mâts (`portablelight`, `support_objects`) en `metal`.
- Familles par expressions sur les noms de l'inventaire ; enseignes et textures peintes gardées (affiches : prompt 04). `NULL` et `RATL_Misc*` : regarder maillages et images avant de classer, sinon laisser.
- Données seules (fragment `materials_look`, avec `familiesMinQuality: "Haut"`). Aucun objet de bibliothèque sauf besoin écrit dans un `fragments/pNN.demande.md` déjà présent.
- Contrôles : `python -I -m json.tool` ; comptes par famille rejoués par script. `verify_stage_materials.gd` : prompt 12.
- Critère de sortie : comptes par famille et matériaux laissés dans « Acquis ».
