# Prompt 09 — Bâtiments, véhicules et mobilier de bord

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : bâtiments (`bldg_dayt_*` : pit, infield, hotel, museum, airport, medcenter, restroom, concession, boardwalkclub) avec vitres réfléchissantes et relief (`vitrage`, `crepi`, `tole`) ; camping-cars et camions `veh_*` (RV 0,30 M triangles) en `vehicule` ; tentes `rceday_tent_*`, `rceday_ezup_*` en `toile` ; mâts et boîtiers (`obj_dayt_light_pole_*`, `obj_dayt_light_spot_*`, `obj_dayt_speaker_pole_*`, 0,55 M triangles) en `metal`, instanciés (`pole`/`light_tower`) seulement si le relevé le permet et dit en « Acquis » ; roue Ferris `obj_dayt_ferriswheel_*` en `metal`.
- Familles par expressions sur les noms de l'inventaire ; enseignes et textures peintes gardées (affiches : prompt 04). Matériaux `Material #nnn` et `rgba…` : regarder maillages et images avant de classer, sinon laisser.
- Données seules (fragment `materials_look`, avec `familiesMinQuality: "Haut"`). Objets de bibliothèque : seulement par un `fragments/pNN.demande.md` déjà présent.
- Contrôles : `python -I -m json.tool` ; comptes par famille rejoués par script. `verify_stage_materials.gd` : prompt 12.
- Critère de sortie : comptes par famille et matériaux laissés dans « Acquis ».
