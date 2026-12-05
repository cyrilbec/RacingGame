# Prompt 05 — Mobilier urbain instancié

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : lampadaires (`lampost`, `OBJ_SecA_Lightpole*`), poteaux (`pole`), feux et bornes incendie (`Firehydrant`) détaillés et instanciés avec niveaux ; originaux retirés.
- D'abord un inventaire des composantes par matériau (nombre, dimensions) ; famille hétérogène : la laisser d'origine et le dire.
- Bibliothèque : objets `street_lamp`, `pole`, `traffic_light`, `hydrant` (LOD0 800 / 1 : 200 / 2 : 24 triangles au plus). Familles dans la clé `objects.families` du lot.
- Écart d'emprise p95 < 0,15 m.
- Contrôles : tests Python de `tools/content/trackside/` ; chaîne deux fois ; `verify_trackside.gd`.
- Critère de sortie : planche `lb-p05` ; instances, triangles retirés, `gpu_ms` dans « Acquis ».
