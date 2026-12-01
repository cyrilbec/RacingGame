# Prompt 02 — Tri des contrôles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-tests.md](contrat-tests.md).

- Objectif et périmètre : classer chaque contrôle de `Program.cs` en invariant (`Run`) ou réglage (`RunTuned`) selon la règle du contrat, pour qu'une retouche de voiture ne produise plus que des `ECART`. Aucun seuil, aucune assertion, aucun manifeste n'est modifié.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs` (tous les appels `Run(` et `RunIsolated(`, l.150-420 surtout ; `ReferenceVehicle` l.17, `SecondVehicle` l.18) ; pour chaque appel, la méthode `Verify…` visée, lue seulement autant qu'il faut pour appliquer la règle.
- Méthode, dans cet ordre :
  1. **Sonde.** Pour chaque voiture livrée, appliquer dans son `vehicle.json` une perturbation jetable : `tires.lateralGrip` et `tires.longitudinalGrip` × 1,05, courbe de couple × 1,05 (ou le facteur d'échelle du moteur s'il existe), `frontBrakeTorqueNm` et `rearBrakeTorqueNm` × 1,05, traînée × 0,95. Une voiture à la fois ; lancer le headless complet ; relever les libellés en `FAIL` ; `git checkout -- <manifeste>` aussitôt. Faire de même une fois pour `surfaces.json` (adhérence de l'asphalte sec × 0,97).
  2. **Règle.** Chaque libellé relevé : lire la méthode ; si elle compare une mesure de voiture livrée ou d'Imola à un littéral, `RunTuned` ; si elle échoue pour une autre raison (empreinte, hash), la ranger en « empreinte » sans la reclasser. Contrôle mixte : scinder ou noter « mixte » (contrat).
  3. **Lecture.** Parcourir les contrôles que la sonde n'a pas fait échouer mais dont le libellé nomme une voiture, un circuit ou une valeur chiffrée ; appliquer la règle.
- Livrable : `docs/plans/31-calibrage-reel/tri-controles.md` : totaux par classe, puis un tableau des seuls contrôles `RunTuned`, « mixte » et « empreinte » (libellé, classe, raison en huit mots au plus, colonne « Issue » vide pour le prompt 19).
- `RunIsolated` (mesures de durée, de cadence, d'allocation) : toujours invariant.
- Ne pas modifier les seuils ; un contrôle qui échoue sans perturbation est préexistant : le signaler, ne pas le corriger.
- Scénarios d'itération : aucun ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : sans perturbation, 0 `FAIL` et `ECARTS : 0` ; en rejouant la sonde de la GT3 R, 0 `FAIL` hors empreintes et au moins un `ECART` ; manifestes et `surfaces.json` identiques à `HEAD` (`git status` propre hors `Program.cs`, scissions et livrable).
- Acquis proposés : nombre de contrôles par classe, nombre de « mixte ».
