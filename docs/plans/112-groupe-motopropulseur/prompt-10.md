# Prompt 10 — Calibrer l’IndyCar

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-calibrage-gmp.md](contrat-calibrage-gmp.md).

- Objectif : renseigner les blocs `friction`, wastegate, `pushToPass`, `hybrid` et `brakes.thermal` de `content/vehicles/indycar_2026_road/vehicle.json` d’après `docs/plans/etudes/groupe-motopropulseur/sources.md`, dans l’ordre du contrat, un essai d’identification par paramètre. Corriger rapports, pont, rendement et couple de frein sourcés.
- Mettre à jour `SPECIFICATIONS.md` (valeur, source, incertitude). Ne toucher ni aux pneus, ni à la suspension, ni à l’aéro : un écart de contrôle se localise par l’essai qui isole le sous-système.
- Empreintes : régénérer celles de l’IndyCar seulement, par l’outillage en place ; celles des autres voitures restent identiques. Recalculer les trajectoires optimales ou données IA affectées.
- Scénarios d’itération : `RG_ONLY=calibrage|indycar|empreinte`.
- Essai en jeu, Road Atlanta : sortie de virage avec et sans push-to-pass, avec et sans déploiement ; freinage avec récupération ; quota et charge au HUD.
- Critère de sortie : bancs à la cible, contrôles relevés avec leurs écarts, essai consigné.
