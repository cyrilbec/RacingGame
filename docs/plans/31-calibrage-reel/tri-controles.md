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
| gomme : adhérence en virage établi | Réglage | gomme sèche 102-105 % littéral | |
| calibrage réel : 2024_porsche_992_gt3_r, mercedes_amg_gt3, porsche_992_gt3_cup : dry, wet, qss (9) | Réglage | bandes REF de la voiture | |
| calibrage Mercedes-AMG GT3 : accélération, freinage 200-0, vitesse atteinte et points de passage | Réglage | bandes de performance littérales | |
| calibrage Mercedes-AMG GT3 : ABS et antipatinage comparés à la même voiture sans aides | Réglage | seuils de glissement littéraux | |
| ABS et antipatinage comparés à la même voiture sans aides (Porsche 992) | Réglage | seuils de glissement littéraux | |
| cockpit : modulateur ABS à cycles (Mercedes-AMG GT3) | Réglage | cadence de cycles ±25 % littérale | |
| cockpit : modulateur ABS à cycles (Porsche 992) | Réglage | cadence de cycles ±17 % littérale | |
| fiche cible comportementale (Porsche 992, bandes estimées) | Réglage | g, freinage, tour d'Imola en bandes | |
| pneus pluie : composés par nom, grip sous I 50 et sur le sec… | Mixte | manifeste invariant, gains littéraux | |
| composé de pneu par essieu : profils migrés à l'identique… | Mixte | profil attendu en littéraux, refus invariants | |
| frontière : équivalence pneus (six vecteurs, 96 cellules…) | Mixte | équivalence invariante, radial max littéral | |
| IA : profil de vitesse, tours de l'ovale pour chaque véhicule… | Mixte | déterminisme invariant, écart de tours littéral | |
| aérodynamique active : DRS, reset, convergence et allocations | Mixte | allocations invariantes, dérive 400/4 000 Hz littérale | |
| Imola : chemins, vibreurs, stands et tour à 400 Hz | Mixte | cotes d'Imola littérales | |
| Dégâts : section Porsche (valeurs et zones des 12 sphères) | Réglage | valeurs du manifeste en littéraux | |
| Dégâts : calibration Porsche | Réglage | bandes d'écrasement littérales | |
| Dégâts : calibration Mercedes-AMG GT3 | Réglage | bandes d'écrasement littérales | |
| essence : masses de la Porsche à vide et à plein | Réglage | masses 1 250 et 1 336 kg | |
| essence : masses de la Mercedes-AMG GT3 à vide et à plein | Réglage | masses 1 285, 1 373 et 1 329 kg | |
| sol meuble : arrêt, enfoncement, échouage et glisse (Porsche 992) | Réglage | décélération et distances en bandes | |
| plats de pneu : formation au blocage (Porsche 992) | Réglage | plat 0,1 à 3 mm littéral | |
| plats de pneu : valeurs livrées de la Porsche | Réglage | plat d'au moins 1 mm littéral | |
| émissions : roulage sec, blocage et ABS (Porsche 992) | Réglage | délai de fumée 0,2 s littéral | |
| rayon par essieu : hauteur de roue au repos, roue libre… | Réglage | rayons livrés en littéraux | |
| rayon par essieu : frontière (SessionInfo avant 0,3175…) | Réglage | rayon 0,3175 m littéral | |
| Porsche 992 GT3 R : couple FFB en virage lent sur asphalte sec | Réglage | rayon, vitesse et couple en bandes | |
| Porsche 992 GT3 R : couple FFB en virage lent sur asphalte mouillé | Réglage | rayon, vitesse et couple en bandes | |
| Porsche 992 GT3 R : écrêtage du couple FFB en virage rapide | Réglage | pic ≤ 90 % du plafond littéral | |
| gomme Imola : carte de référence et distribution | Empreinte | carte rubber.bin régénérable | |
| json : configuration, empreintes des véhicules, des surfaces et des spéciales | Empreinte | hachés des JSON livrés | |
| Empreinte du solveur au bit près : 2024_porsche_992_gt3_r | Empreinte | solver.json | |
| Empreinte du solveur au bit près : mercedes_amg_gt3 | Empreinte | solver.json | |
| Empreinte du solveur au bit près : porsche_992_gt3_cup | Empreinte | solver.json | |

Limite : les contrôles dont les bornes ne bougent que si le comportement bouge fortement (relations entre deux mesures, tolérances larges) restent `Run`. Un contrôle repéré plus tard comme sensible se reclasse ici, sans changer son seuil.
