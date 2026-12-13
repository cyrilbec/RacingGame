# Prompt 05 — Clé `beltMassKg` et données des quatre voitures

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-masse-bande.md](contrat-masse-bande.md).

- Objectif et périmètre : lire `physicsModel.front|rear.beltMassKg` (facultatif, 0,5 à 30 kg, absent = 0) dans `PhysicsModelParser`, puis renseigner la clé pour les quatre voitures.
- Avant les données : source unique du radial (contrat, « Câblage ») : refus au chargement d'un écart entre `physicsModel` et `unsprungWheel` (raideur et amortissement radiaux), scénario `manifeste : radial divergent entre physicsModel et unsprungWheel refusé`, et arbitrage de la 992 Cup (valeur et source dans `SPECIFICATIONS.md`).
- Données : masse du pneu de chaque essieu (recherche web `standard` : fiches des manufacturiers, règlements ; IndyCar : Firestone Firehawk, route et rue), fois la fraction de ceinture de l'anneau rigide (Zegelaar 1998, Pacejka chap. 9). Sans source pour la fraction : 0,75, marquée « estimation ». Chaque valeur et son calcul vont dans `SPECIFICATIONS.md` de la voiture.
- Fichiers de départ : `src/RacingGame.Physics/Configuration/PhysicsModelParser.cs` (`AxleParameters`, `Parse`), `content/vehicles/vehicle.schema.json` (si le bloc `physicsModel` y est décrit), `content/vehicles/<id>/vehicle.json` et `SPECIFICATIONS.md` des quatre voitures, `docs/tire-model.md` (section « Carcasse »).
- Le comportement change volontairement : régénérer les empreintes une fois (`--update-fingerprints`) et le signaler ; lancer `--calibrate <id>` pour chaque voiture : aucun nouvel `ECART`, sinon `Bloqué (échec : …)`.
- Ne pas modifier `BeltMassScenarios.cs` ni ses seuils.
- Scénarios d'itération : `RG_ONLY="masse de bande|parc : |texture FFB|physique : "` ; fin de prompt : headless complet.
- Critère de sortie : clé lue et bornée (un manifeste hors bornes est refusé avec le chemin JSON), radial divergent refusé, Cup arbitrée, quatre voitures renseignées et sourcées, empreintes régénérées, aucun nouvel `ECART`.
- Acquis à proposer : `beltMassKg` par voiture et par essieu, avec la source ; amortissement radial retenu pour la Cup (avant, arrière) et sa source ; empreintes régénérées.
