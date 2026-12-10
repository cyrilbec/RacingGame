# Prompt 02 — Calibrer et declarer la physique
Modèle : Haiku, thinking medium

Contrats à lire : [contrat-package.md](contrat-package.md).

Avec les seules donnees etablies au prompt 01, complete vehicle.json et SPECIFICATIONS.md. Lis le schema et guide vehicule ; Mercedes est un exemple structurel seulement. Utilise ac_car_data.py si la source est lisible.

Mappe masse/repartition, geometrie, moteur/couple, transmission, pneus, suspension, freins, aero, carburant et aides selon disponibilite et support. Convertis explicitement les unites. Distingue donnees mod, references, estimations et adaptations. Ne copie aucune valeur d'un autre vehicule. Ajoute scenarios cibles de chargement, unites et geometrie dans les tests de vehicule reperes. Ne touche pas aux seuils ni au solveur. Pas de manifeste teste contre lui-meme comme seul oracle.

Si un element essentiel n'est pas representable, rapporte-le sans extension d'architecture. Execute schema, --check-vehicle indycar_2026_road et tests touches avec RG_ONLY. Puis check_plans et commit explicite sans index.

