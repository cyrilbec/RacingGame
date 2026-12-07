# Prompt 02 — Scénarios du comportement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-comportement.md](contrat-comportement.md), [contrat-donnees.md](contrat-donnees.md).

- Objectif : `Physics.Headless/BirdScenarios.cs`, scénarios « oiseaux : … » sur des définitions construites en code (espèce `white_ibis`, un groupe de 12 centré en (0, 15, 0), points à moins de 3 m du centre), échantillons à 20 Hz. Ils échouent contre la coquille.
- Cas : envol (voiture sur y = 0 à 55 m/s depuis x = −300 : envol quand −85 ≤ x ≤ −65, tous en vol après stagger + 0,2 s) ; passage à y = −100 : ni alerte ni envol ; passage à y = −15 : alerte sans envol ; fuite (1,5 s après l'envol, chaque oiseau a un y supérieur à celui de son point) ; vent (même passage, `windMps` = (8, 0, 0) : 1,5 s après l'envol, déplacement moyen selon x inférieur à celui sans vent) ; retour (`Calm` avant calmMax + 25 s, points à 0,05 m, avec et sans `alternate`) ; accoutumance (3 envols rapprochés de 30 à 60 s : h entre 0,3 et 0,6) ; continuité (entre t et t + 1/120, aucun saut > 0,4 m, second passage à l'atterrissage compris) ; déterminisme (bit à bit ; `Evaluate` et le point de vue ne changent rien) ; `Few` et pluie à 90 % ; `soar` toujours en vol ; 20 groupes, 300 oiseaux, 32 voitures : 0 octet par `Step` + `Evaluate`.
- Coût en temps : au banc (`--bench`) seulement, `AVERT` au-delà de 0,2 ms par image (1 pas + 1 évaluation).
- Fichiers de départ : `Physics.Headless/Program.cs` (`Run`, ~332), `RealtimeAllocationScenarios.cs` (~62-114).
- Scénarios d'itération : `RG_ONLY=oiseaux` (échec attendu : c'est le critère).
- Critère de sortie : compilation, scénarios enregistrés, chacun échoue pour la bonne raison ; commit sur la sous-branche.
