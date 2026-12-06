# Prompt 05 — Mobilier urbain instancié

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : lampadaires (`lampost`, `OBJ_SecA_Lightpole*`), poteaux (`pole`), feux et bornes incendie (`Firehydrant`) détaillés et instanciés avec niveaux ; originaux retirés.
- Partir des composantes de l'inventaire ; famille hétérogène : la laisser d'origine et le dire.
- Bibliothèque : objets `street_lamp`, `pole`, `traffic_light`, `hydrant` (LOD0 800 / 1 : 200 / 2 : 24 triangles au plus). Familles `objects.families` en fragment de lot.
- Écart d'emprise p95 < 0,15 m.
- Contrôles : tests Python de `tools/content/trackside/`.
- Critère de sortie : instances et triangles retirés attendus dans « Acquis ».
