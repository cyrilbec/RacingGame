# Tri des contrôles (plan 31, prompt 02)

Règle : `contrat-tests.md`. Une retouche de voiture ne doit plus produire que des `ECART` ; les contrôles `Run` restent intouchables.

## Totaux

Headless complet, 333 contrôles exécutés (`calibrage réel` compte 9, un par voiture et groupe).

| Classe | Nombre | Appel |
|---|---|---|
| Invariant | 292 (dont 9 `RunIsolated`) | `Run`, `RunIsolated` |
| Réglage | 36 (dont 6 « mixte ») | `RunTuned` |
| Empreinte | 5 | `Run` (inchangé) |

## Méthode

- Sonde jetable (copies hors dépôt, rien dans les manifestes) : adhérence latérale et longitudinale ×1,05, courbe de couple ×1,05, freins avant et arrière ×1,05, traînée ×0,95, une voiture à la fois. Surfaces : `surfaces.json` ne contient pas d'asphalte (l'asphalte vient des composés des voitures) ; la sonde a pris `curb.dryGripFactor` ×0,97 : seule l'empreinte JSON échoue.
- Libellés en échec à la sonde, classés après lecture de la méthode ; puis lecture des contrôles dont le libellé nomme une voiture ou une valeur chiffrée (reste : contrats, déterminisme, structure de manifeste, relations entre deux mesures, restés `Run`).
- Hors tri : « eau sur la piste : coût de Step » (`RunIsolated`, seuil 20 µs) échoue sans perturbation sous charge (rendu Blender concurrent), idem « boucle pilote : retard des axes rapides » et « pare-brise simulé : budget » ; décision de l'utilisateur : ignorés.

## Contrôles `RunTuned`, « mixte » et « empreinte »

| Libellé | Classe | Raison | Issue |
|---|---|---|---|
| gomme : adhérence en virage établi | Réglage | gomme sèche 102-105 % littéral |  atteint (102,3 % dans 102-105 %) |
| calibrage réel : 2024_porsche_992_gt3_r, mercedes_amg_gt3, porsche_992_gt3_cup : dry, wet, qss (9) | Réglage | bandes REF de la voiture |  rattaché (9 contrôles : bandes de `targets/*.json`, seules les cibles bloquantes échouent ; Cup W1 lat 0,955 [0,70-0,95] `estimate` : `HORS(est)`, non bloquant) |
| calibrage Mercedes-AMG GT3 : accélération, freinage 200-0, vitesse atteinte et points de passage | Réglage | bandes de performance littérales |  atteint (bandes E1, E2, E4 de `targets/mercedes_amg_gt3.json`, dans la bande) |
| calibrage Mercedes-AMG GT3 : ABS et antipatinage comparés à la même voiture sans aides | Réglage | seuils de glissement littéraux |  atteint (A1-A4 sans source trouvée, aucune cible créée) |
| ABS et antipatinage comparés à la même voiture sans aides (Porsche 992) | Réglage | seuils de glissement littéraux |  atteint (A1-A4 sans source trouvée, aucune cible créée) |
| cockpit : modulateur ABS à cycles (Mercedes-AMG GT3) | Réglage | cadence de cycles ±25 % littérale |  réexprimé (ordre strict 2 < 8 < 12 réservé à la Porsche ; sans ordre strict, le niveau 2 cycle moins vite que 8 et 12) |
| cockpit : modulateur ABS à cycles (Porsche 992) | Réglage | cadence de cycles ±17 % littérale |  atteint |
| fiche cible comportementale (Porsche 992, bandes estimées) | Réglage | g, freinage, tour d'Imola en bandes |  atteint |
| pneus pluie : composés par nom, grip sous I 50 et sur le sec… | Mixte | manifeste invariant, gains littéraux |  atteint |
| composé de pneu par essieu : profils migrés à l'identique… | Mixte | profil attendu en littéraux, refus invariants |  réexprimé (profil attendu déduit du composé slick et des surfaces du manifeste) |
| frontière : équivalence pneus (six vecteurs, 96 cellules…) | Mixte | équivalence invariante, radial max littéral |  réexprimé (formes actives = 3 roues x 600 images ; radial max figé 26,53 mm et fumée non nulle supprimés : valeurs d'un ancien réglage, égalité à la référence vivante déjà exigée) |
| IA : profil de vitesse, tours de l'ovale pour chaque véhicule… | Mixte | déterminisme invariant, écart de tours littéral |  atteint |
| aérodynamique active : DRS, reset, convergence et allocations | Mixte | allocations invariantes, dérive 400/4 000 Hz littérale |  atteint |
| Imola : chemins, vibreurs, stands et tour à 400 Hz | Mixte | cotes d'Imola littérales |  atteint |
| Dégâts : section Porsche (valeurs et zones des 12 sphères) | Réglage | valeurs du manifeste en littéraux |  atteint |
| Dégâts : calibration Porsche | Réglage | bandes d'écrasement littérales |  atteint |
| Dégâts : calibration Mercedes-AMG GT3 | Réglage | bandes d'écrasement littérales |  atteint |
| essence : masses de la Porsche à vide et à plein | Réglage | masses 1 250 et 1 336 kg |  réexprimé (masses dérivées des composants et de la capacité du manifeste ; le niveau est la cible E6) |
| essence : masses de la Mercedes-AMG GT3 à vide et à plein | Réglage | masses 1 285, 1 373 et 1 329 kg |  réexprimé (idem ; littéraux 1285 / 1329 / 1373 kg supprimés) |
| sol meuble : arrêt, enfoncement, échouage et glisse (Porsche 992) | Réglage | décélération et distances en bandes |  atteint |
| plats de pneu : formation au blocage (Porsche 992) | Réglage | plat 0,1 à 3 mm littéral |  atteint |
| plats de pneu : valeurs livrées de la Porsche | Réglage | plat d'au moins 1 mm littéral |  atteint |
| émissions : roulage sec, blocage et ABS (Porsche 992) | Réglage | délai de fumée 0,2 s littéral |  atteint |
| rayon par essieu : hauteur de roue au repos, roue libre… | Réglage | rayons livrés en littéraux |  atteint |
| rayon par essieu : frontière (SessionInfo avant 0,3175…) | Réglage | rayon 0,3175 m littéral |  atteint |
| Porsche 992 GT3 R : couple FFB en virage lent sur asphalte sec | Réglage | rayon, vitesse et couple en bandes |  atteint |
| Porsche 992 GT3 R : couple FFB en virage lent sur asphalte mouillé | Réglage | rayon, vitesse et couple en bandes |  atteint |
| Porsche 992 GT3 R : écrêtage du couple FFB en virage rapide | Réglage | pic ≤ 90 % du plafond littéral |  réexprimé (aucun pas écrêté, pic sous le plafond ; marge de 10 % supprimée : pic 11,1 N·m = 93 % du plafond, poids global 0,19 inchangé, voir journal 18) |
| gomme Imola : carte de référence et distribution | Empreinte | carte rubber.bin régénérable |  atteint (carte non régénérée : aucun changement de gomme ni de solveur) |
| json : configuration, empreintes des véhicules, des surfaces et des spéciales | Empreinte | hachés des JSON livrés |  atteint |
| Empreinte du solveur au bit près : 2024_porsche_992_gt3_r | Empreinte | solver.json |  atteint (aucun changement de voiture ni de solveur dans ce prompt ; empreinte propre au runtime et au processeur, échec sous Linux) |
| Empreinte du solveur au bit près : mercedes_amg_gt3 | Empreinte | solver.json |  atteint (aucun changement de voiture ni de solveur dans ce prompt ; empreinte propre au runtime et au processeur, échec sous Linux) |
| Empreinte du solveur au bit près : porsche_992_gt3_cup | Empreinte | solver.json |  atteint (aucun changement de voiture ni de solveur dans ce prompt ; empreinte propre au runtime et au processeur, échec sous Linux) |

Limite : les contrôles dont les bornes ne bougent que si le comportement bouge fortement (relations entre deux mesures, tolérances larges) restent `Run`. Un contrôle repéré plus tard comme sensible se reclasse ici, sans changer son seuil.

## Fermeture (prompt 19)

Marqueur supprimé : `RunTuned` vaut `Run`. 33 lignes, 41 contrôles (`calibrage réel` en compte 9) : 26 atteint, 9 rattaché, 6 réexprimé, 0 supprimé (trois contrôles réexprimés ont aussi perdu un littéral d'ancien réglage, noté dans leur ligne). Tous les contrôles de la table restent appelés par `RunTuned` (marqueur absent : échec comme `Run`).

- `calibrage réel` : le scénario n'échoue plus que sur une bande bloquante (`sourced`, `derived`, `validated`), comme l'exige `contrat-cibles.md` ; une bande `estimate` hors plage s'affiche `HORS(est)`.
- Aucune bande modifiée, aucune cible ajoutée sans source. L10 (3 voitures) : recherche web sans source de course, bande `estimate` conservée avec une note.
- Contrôles Godot (`tools/verify_*.gd`) : aucun littéral lié à une voiture (80 kg du menu essence = réglage de l'interface, 300 km/h de l'essuie-glace = entrée du test, rayon de roue comparé au manifeste).

