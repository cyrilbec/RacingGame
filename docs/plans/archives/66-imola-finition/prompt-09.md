# Prompt 09 — Bâtiments, véhicules et mobilier de bord

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : si le modèle contient bâtiments, abris, mâts, véhicules ou mobilier (relevé du prompt 01) : vitres réfléchissantes et relief (`vitrage`, `crepi`, `tole`), véhicules en `vehicule`, tentes en `toile`, mâts et boîtiers en `metal`, instanciés (`pole`/`light_tower`) seulement si le relevé le permet et dit en « Acquis ». Aucun de ces objets : le dire et ne rien créer (l'habillage vient du prompt 11).
- Familles par expressions sur les noms de l'inventaire (points échappés, `.001`) ; enseignes et textures peintes gardées (affiches : prompt 04). Matériaux anonymes (`Material #nnn`, `rgba…`) : regarder maillages et images avant de classer, sinon laisser.
- Données seules (fragment `materials_look`, avec `familiesMinQuality: "Haut"`). Objets de bibliothèque : seulement par un `fragments/pNN.demande.md` déjà présent.
- Contrôles : `python -I -m json.tool` ; comptes par famille rejoués par script. `verify_stage_materials.gd` : prompt 12.
- Critère de sortie : comptes par famille et matériaux laissés dans « Acquis ».
