# Calibrer un véhicule

Méthode pour régler un véhicule afin qu’il se comporte et chronomètre comme la voiture réelle. Elle a été établie sur la Porsche 911 GT3 R (992) sur l’ancien circuit d’Imola, aujourd’hui retiré du jeu : les chiffres de circuit ci-dessous sont historiques et ne sont plus rejoués. Les champs du manifeste sont décrits dans le [guide des véhicules](../content/vehicles/README.md#caractéristiques-physiques) et les constantes du solveur dans [PHYSICS.md](PHYSICS.md).

## Principes

- **Ne pas caler sur le temps au tour.** Plusieurs physiques fausses donnent le même chrono. On calibre chaque sous-système sur un essai isolé dont la référence est analytique (ligne droite, cercle de rayon connu). Le circuit sert ensuite de validation, sans retoucher la voiture.
- **Un levier à la fois.** Mesurer avant et après chaque modification. Ne jamais modifier deux sous-systèmes en même temps.
- **Rester dans des plages réelles.** Chaque valeur est une donnée constructeur ou une estimation physiquement justifiée. Consigner la source ou le raisonnement dans le `SPECIFICATIONS.md` du véhicule.
- **Séparer la voiture du pilote.** Le temps théorique quasi-statique (QSS) dépend de la voiture seule. Un écart entre ce temps et le pilote de référence relève du pilote. Si le pilote échoue, vérifier d’abord en boucle fermée que la voiture est pilotable avant d’accuser la physique.

## Outils

Toutes les commandes se lancent depuis la racine du dépôt. Les sorties sont écrites dans `artifacts/sebring-calibration/` ; ne lire les CSV qu’avec un script qui résume.

| Commande | Rôle | Durée |
|---|---|---|
| `dotnet run --project src/RacingGame.DevTools -c Release -- --calibrate <véhicule>` | Banc sur sol plat : masse, aéro à 150/200/250 km/h (SCx, SCz, balance, hauteurs), accélération et vitesse de pointe, roue libre, freinage 200-0 et 250-0, cercles de 40 m et 160 m. Vérifie aussi l’ABS et l’antipatinage si le manifeste les déclare. | ~30 s |
| idem avec `CAL_TRAIL=1` | Freinage en appui sur un cercle de 60 m, volant figé, avec variantes (point mort, sans frein arrière, sans blocage de différentiel). `CAL_TRAIL_CLOSED=1` refait l’essai avec un conducteur qui corrige. `CAL_TRAIL_VARIANTS=1` compare des réglages. `CAL_TRAIL_DEBUG=1.1/0.3` trace roue par roue le cas 1,1 g / frein 0,3. | ~30 s |
| `dotnet run --project src/RacingGame.DevTools -c Release -- --stage <circuit> --lap <véhicule>` | Mesure l’enveloppe, calcule la ligne et le temps QSS, puis fait rouler le pilote de référence et affiche le tour lancé, les passages, la vitesse de pointe et les vitesses mini ; ligne `F3` : maximum et 99e centile du couple de colonne sur le tour chronométré, et de la consigne à la base. | ~2 min |
| idem avec `CAL_BALANCE=1` | Virage stabilisé à vitesse tenue (R80, R160, R300) : indique si le virage est tenu, le g latéral, les dérives avant et arrière et le pic de dérive arrière. L’avant doit dériver plus que l’arrière (sous-virage de limite) ; un pic arrière de plusieurs dizaines de degrés est un tête-à-queue. `CAL_BALANCE_DEBUG=160/185` (rayon / vitesse, séparateur décimal local) trace chaque 0,05 s les charges, les taux d’utilisation du grip, l’appui et la dérive. | ~60 s |
| idem avec `LAP_QSS_ONLY=1` | S’arrête après le temps QSS : écrit le profil, affiche l’enveloppe (accélération / décélération en g tous les 20 km/h) et ne lance pas le pilote. Utile pour itérer. | ~30 s |
| idem avec `LAP_DEBUG=<fichier.csv>` | Écrit la trace détaillée de chaque essai, sortie de piste comprise : vitesse, cible, gaz, frein, rapport, dérive avant/arrière, glissements arrière, couple de transmission. | |
| `dotnet run --project src/RacingGame.DevTools -c Release -- --limit <véhicule>` | Banc de limite ([cibles et banc](../tests/README.md)) : mesures L1-L12 affichées avec leur bande (pneu isolé par essieu à 100 km/h : dérive au pic, chute après le pic, pic et résidu de Mz, charge, glissement longitudinal ; voiture : couple de colonne en R 80 m, plage de volant, freinage en appui, gaz en virage ; retour de force F1 et F2, couple après la chaîne de sortie par défaut, écart L9, volant à 1 g, bruit du couple en ligne droite avec un angle de volant quantifié). Écrit Fy(α), Mz(α), Fx(κ) et couple(a_y) dans `artifacts/calibrage-reel/<véhicule>_limit.csv` (ne lire qu'avec un script qui résume). Avec `--limit-wet <composé>` : L1, L2, L6 et L7 du composé sur `TarmacWet`, à côté du slick sec, sans bande ni CSV. | ~10 s |

Fichiers produits par `--lap` :

- `<véhicule>_profile.csv` : bornes de largeur, décalage et courbure de la ligne, vitesse QSS par station.
- `<véhicule>_lap.csv` : trace du tour lancé. Les quatre dernières colonnes de chaque ligne donnent la température moyenne de bande AVG, AVD, ARG et ARD, en °C. Le rapport `LAP` affiche aussi le maximum atteint par essieu pendant le tour lancé.
- `<véhicule>_scales.txt` : plafonds de vitesse appris, relus à l’exécution suivante. Le pilote fait jusqu’à 300 essais par défaut (`maxIterations` de `LapDriverReport.Report`) : sans fichier d’échelles, le tour se boucle en 96 à 157 essais (plusieurs minutes en tout, plus si la machine est chargée) ; avec un fichier appris, l’exécution suivante est bien plus courte. Les deux premiers passages (départ puis un tour) roulent à 70 % de la vitesse cible, pneus froids ; seul le troisième est chronométré. Après un gros changement de la voiture, supprimer le fichier pour repartir d’un profil neuf.

Code : [CalibrationScenarios.cs](../src/RacingGame.Harness/CalibrationScenarios.cs) pour le banc (rapports dans `RacingGame.DevTools`), [LapDriver.cs](../src/RacingGame.Harness/LapDriver.cs) pour la ligne, le QSS et le pilote.

## Calage sur données publiques (`--fit-public`)

`dotnet run --project src/RacingGame.DevTools -c Release -- --fit-public <véhicule> [--threads n] [--seed n] [--max-iter n] [--input fit.json] [--out proposition.json]` (commandes exactes et durées par voiture : [calibration-references.md](calibration-references.md#calage-sur-données-publiques)) cherche, en une fois, les paramètres inconnus qui collent le mieux à **toutes** les cibles publiques d'une voiture. Il complète les bancs ci-dessus : ceux-ci mesurent la voiture, celui-là règle ensemble ce que les données publiques permettent de déterminer et dit ce qu'elles ne déterminent pas. Il ne remplace pas la règle « un levier à la fois, sur un essai isolé » : les chronos de qualification n'ont pas de référence analytique, ils entrent donc comme cibles `derived` à écart type large, avec un facteur de nuisance (chrono réel = temps QSS x facteur), et le rapport de non-identifiabilité dit si le calage les a réellement exploités.

- **Entrée** : `src/RacingGame.Harness/fit/<véhicule>.json` (schéma `fit/fit.schema.json`). Les paramètres libres donnent un chemin dans `vehicle.json` (`/` entre segments, un nombre indexe un tableau, `*` les parcourt), une valeur initiale (moyenne a priori, égale à la valeur du manifeste, sinon l'outil refuse le fichier), des bornes physiques et un écart type a priori. Mode `scale` : facteur appliqué à chaque chemin ; `nuisance` : facteur sans clé du manifeste. Les cibles donnent une mesure du catalogue (`mass.totalKg`, `mass.carWithoutDriverFuelKg`, `engine.peakPowerKw`, `bench.*`, `lap.qssSeconds:<circuit>`, ...), une valeur, une incertitude, une nature (`sourced` : source publique lue ; `derived` ; `estimate`) et leur source (organisme, document, URL et date de consultation, identifiant du relevé des données publiques). Une cible `heldOut: true` est une cible de contrôle : mesurée et rapportée, jamais ajustée ; chaque voiture en garde au moins une. Une cible de temps au tour a un σ d'au moins 3 % du chrono tant que la masse de course, la gomme, le carburant et le pilote de l'épreuve ne sont pas connus (test des fichiers livrés).
- **Méthode** : moindres carrés pondérés, résidus (mesure - cible) / incertitude plus (valeur - initiale) / écart type a priori ; Levenberg-Marquardt sur variables réduites, dérivées finies centrées de demi-pas 0,3 écart type a priori (les mesures de simulation sont en escalier à petite échelle : un pas de 5 % ne voyait parfois aucune variation de l'adhérence, puis un effet trois fois trop fort ; la mesure d'adhérence a un coude à la valeur du manifeste), évaluations parallèles sur `--threads` fils (4 au plus par défaut) (le résultat ne dépend pas du nombre de fils : chaque évaluation est indépendante et rangée par indice) ; `--seed` ne sert qu'aux départs supplémentaires (`settings.starts`). **Tri préalable** : avant tout ajustement, l'outil mesure l'effet de chaque paramètre sur chaque cible au point de départ (2 évaluations par paramètre) et FIGE à sa valeur initiale tout paramètre dont les cibles de calage retirent moins de 25 % de la variance a priori (σ réduit de moins de 13 % : en dessous, la donnée ne détermine pas la valeur, elle la déplace seulement par corrélation avec un autre paramètre) ; seuls les autres sont ajustés (le jacobien de départ est calculé une seule fois, et un paramètre libre que l'optimum ne détermine plus est figé à son tour, puis l'ajustement recommence). La valeur « après » et les écarts « après » du rapport sont donc ceux de l'état que `--apply` écrit. Chaque évaluation recharge le manifeste édité en texte et lance les bancs (enveloppe d'adhérence simulée à 1 000 Hz) : 10 à 35 s par évaluation sur une GT3 (3 à 4 s sur l'IndyCar), divisées par le nombre de fils ; (2 x paramètres libres + 3) évaluations par itération.
- **Rapport** : valeur avant et après de chaque paramètre, écart type a priori et a posteriori (Laplace : inverse de J^T J), part de la variance a priori que les cibles retirent, et le statut. Un paramètre qui en retire moins de 25 % (`settings.identifiabilityThreshold`) est **NON IDENTIFIABLE** : sa valeur est un choix de l'a priori, pas une mesure ; les combinaisons de paramètres sans information sont listées (par exemple adhérence latérale contre facteur de nuisance). Écart de chaque cible avant et après, en écarts types, les cibles de contrôle marquées « CONTRÔLE hors calage », et la matrice de sensibilité (effet d'un écart type a priori de chaque paramètre sur chaque cible, en écarts types de la cible). `--max-iter 0` ne fait que cette mesure de sensibilité, sans rien ajuster.
- **Garde-fous** : la proposition est REJETÉE (code de retour 1, `accepted: false`) si une valeur sort de ses bornes, si une cible `sourced` voit son écart augmenter de plus de 0,1 écart type, ou si l'information est singulière, ou si une cible de contrôle s'éloigne de plus de 0,5 écart type en dépassant 1 écart type. Un paramètre ajusté qui finit à une borne de sa plage physique est signalé par un AVERTISSEMENT (il ne rejette pas la proposition) : la mesure ne colle pas sans sortir de la plage, ou un autre paramètre compense.
- **Écriture** : `--fit-public` n'écrit jamais `vehicle.json`. `--out` écrit une proposition (JSON : chaque nombre du manifeste avant et après, `apply` vrai pour les seuls paramètres identifiables) ; `--fit-public <véhicule> --apply proposition.json` l'applique, seulement si elle est acceptée, du bon véhicule et si chaque nombre vaut encore sa valeur « avant ». L'édition est textuelle : mise en forme et autres clés intactes. Après application : `--calibration-report` puis, avant fusion, les paliers du dépôt.
- **Limites** : sans chrono public (Cup), seuls la masse et le moteur sont identifiables. Les chronos IMSA dépendent de la BoP de l'épreuve et du pilote ; la spéciale de Sebring est plus courte que le circuit IMSA (5 843 m contre environ 6 019 m), d'où un écart type élargi. Les paramètres du pneu (raideurs, ceinture, frottement) n'ont aucune cible publique : ils ne sont pas dans les fichiers.

## Rapport de ressenti (`--feel-report`)

Mesure en headless, à 1 000 Hz et sans hasard, le ressenti des quatre voitures et le compare à des bandes cibles. À lancer à la demande (ni `test.ps1` ni `verify.ps1` ne le lancent).

```
dotnet run --project src/RacingGame.DevTools -c Release -- --feel-report [--vehicle <id>] [--only <préfixe>[,<préfixe>]] [--serial] [--json <fichier.json>] [--compare <relevé précédent.json>] [--strict] [--vehicles <dossier>]
```

Sortie : un tableau Markdown par voiture (identifiant, mesure, valeur, unité, bande, statut de la bande, résultat `OK` ou `HORS BANDE`, note), et le même relevé en JSON avec `--json` (sans horodatage : deux relevés d'un même code sont identiques). Le code de retour est 0 même hors bande ; `--strict` le passe à 1 s'il reste une ligne hors bande, non atteinte ou non mesurée (`NON MESURÉ` : la mesure a échoué, sa note donne la raison ; `NON ATTEINT` : la valeur est une borne, un plafond de temps ou un seuil jamais franchi, jamais `OK` ; `SANS BANDE` n'échoue pas). `--vehicle` ne mesure qu'une voiture ; `--only` ne lance que les mesures dont l'identifiant commence par un préfixe (`--only REAR_PULL,ABS` ; casse libre) pour itérer vite ; les voitures se mesurent en parallèle (simulateurs indépendants), `--serial` les enchaîne. Le coût du pas du joueur (`STEP_US`, µs moyen et p99, solveur et télémétrie sans retour de force) se mesure ensuite seul, une voiture après l'autre, et s'affiche sur une ligne `~` : valeur propre à la machine, sans bande, hors tableau, hors JSON et hors comparaison. `--compare` accepte un relevé ancien auquel manquent les mesures nouvelles (colonne « Avant » à `-`). Avec `--compare`, le tableau devient avant / après / écart / résultat avant → après : c'est la lecture de `main` face à une branche (deux relevés `--json`, l'un par arbre de travail).

| Id | Mesure | Définition |
|---|---|---|
| `R98` | couple de colonne à 98 % du pic d'effort latéral avant / maximum (%) | rampe de vitesse à rayon constant (R 24 m, rapport 1) jusqu'à la saturation de l'essieu avant, mécanique de direction du manifeste comprise |
| `L9`, `F1`, `L10` | couple à a_y max / couple max ; couple de colonne à 1 g (N·m) ; angle de volant à 2·α_pic (°) | banc de limite (`LimitBenchMeasures`), bandes de `targets/<véhicule>.json` |
| `LEAD` | avance du pic de couple sur le pic d'effort latéral (° de volant) | angle de volant au pic d'effort moins angle de volant au pic de couple, sur la rampe de `R98` |
| `SLOPE` | pente du couple au centre (N·m par ° de volant) | volant sinusoïdal ±0,1 rad à 0,25 Hz à 20 m/s, régression du couple sur l'angle (frottement et hystérésis compris) |
| `STEP_TQ`, `STEP_YAW`, `STEP_OVT`, `STEP_OVY` | échelon de volant : temps à 90 % du couple et du lacet (ms), dépassement de chacun (%) | échelon de 0,25 rad de volant à 30 m/s ; valeur établie = moyenne de 2,5 à 3 s |
| `BUMP_NM`, `BUMP_DFZ`, `BUMP_DAMP` | bosse arrondie de 10 mm sur 25 cm à 20 m/s : pic de couple (N·m), variation de charge d'une roue avant (N), temps d'amortissement de la caisse (s) | roue avant gauche, embrayage débrayé, différence avec un plan coplanaire ; amortissement = délai du pic d'excursion de la caisse (cote, tangage, roulis à 0,7 m) à la dernière sortie au-dessus de 20 % du pic, fenêtre de 4 s |
| `KERB_NM`, `KERB_DFZ`, `KERB_DAMP` | idem pour l'arête de 7 cm sur 40 cm (vibreur) | même profil que le scénario de vibreur de `FfbReferenceScenarios` |
| `GRIP_COLD`, `GRIP_HOT` | adhérence du pneu avant à 20 °C et à milieu de fenêtre + 30 °C, rapportée au milieu de la fenêtre | multiplicateur de température du solveur (`VehicleSimulator.TemperatureGripFactor`, la formule du solveur, sans simulation) |
| `PRES_PLUS`, `PRES_MINUS` | variation (%) de l'adhérence latérale à la pression nominale ±0,2 bar | facteur de pression du modèle à brosses (termes `pressureGripLateral*` de `physicsModel.front`), sans simulation |
| `WARM_T` | temps pour entrer dans la fenêtre (s) | cercle de 24 m à 80 % de la vitesse de saturation de la rampe, air à 20 °C, pneus sans couverture ; moyenne des deux pneus avant au bas de la fenêtre, borné à 240 s |
| `SLALOM_REAR`, `SLALOM_CAUGHT` | dérive arrière maximale (°) et voiture rattrapée (1) ou non (0) | slalom à 25 m/s, 3 périodes de 80 m d'amplitude 2,5 m, poursuite pure ; rattrapée = cap jamais à plus de 60° de l'axe, écart latéral final sous 2,5 m, dérive arrière finale sous 3° |


Deuxième vague (campagne « ressenti » 2) : chaque mesure de couple de colonne existe en deux lignes, le couple physique et le couple reçu par le joueur (suffixe `_P`) = `cockpit.steeringWeight` du manifeste (sinon le gain par défaut 0,19) × couple de colonne ; c'est exactement la consigne du processeur de retour de force aux réglages par défaut, hors mécanique de direction ajoutée après le poids. La bande d'une ligne `_P` est la bande physique × ce poids, sauf `KERB_NM_P` (plafond de la base, 12 N·m). Toutes les nouvelles bandes sont `estimate` avec leur justification d'une ligne.

| Id | Mesure | Définition |
|---|---|---|
| `WARM_T`, `WARM_T60`, `WARM_T120`, `WARM_T240` | temps pour entrer dans la fenêtre ; température moyenne des pneus avant à 60, 120 et 240 s | même cercle que ci-dessus ; si la fenêtre n'est pas atteinte en 240 s, `WARM_T` vaut 240 et le verdict est `NON ATTEINT` |
| `REAR_PULL_50`, `REAR_PULL_300` (+ `_P`), `REAR_PULL_R50`, `REAR_PULL_R300` | rappel vers le contre-braquage 50 et 300 ms après +1° de dérive arrière (N·m), et son rapport au couple à 1 g (`F1`) | cercle de 20 m à 9 m/s, rapport 1, antipatinage retiré, pleins gaz : les conditions de `FfbDirectDriveScenarios.RearBreakawayCue` et `FfbPhysicalScenarios.SpontaneousCounterSteer` ; plus grande valeur dans la fenêtre, moyenne gauche et droite. Mesure principale : la campagne l'a fait baisser |
| `LIMIT_PROG_F`, `LIMIT_PROG_R`, `LIMIT_RECOV` | perte d'effort latéral après le pic, avant et arrière (% du pic par degré de dérive) ; temps de retour de l'effort avant après une glissade (s) | avant : 20 m/s, volant tourné à 0,8 rad/s au-delà du pic, mesure sur +4° ; l'arrière est mesuré sous poussée (adhérence combinée) : cercle de 20 m, volant figé, pleins gaz ; retour : le volant revient en 0,15 s à 60 % de son angle au pic, l'effort rentre à 5 % du pic de sa valeur finale |
| `ABS_NM` (+ `_P`), `ABS_HZ`, `LOCK_CUE` | freinage ABS en appui : amplitude crête (2-60 Hz) et fréquence dominante (3-40 Hz) du couple de colonne ; temps entre le blocage d'une roue avant et la baisse nette du couple (ms) | 40 m/s sur un cercle de 200 m puis freinage à fond, volant figé, 1 024 pas dès 0,3 s ; blocage : 35 m/s sur 150 m, sans ABS, glissement avant de 0,3 ; baisse nette : couple sous 75 % de son maximum depuis le début du freinage |
| `ROAD_SMOOTH_0/10/30/60`, `ROAD_NM_0/10/30/60` (+ `_P`), `ROAD_ZERO` (+ `_P`) | couple de colonne à 50 m/s par bande 0-10, 10-30, 30-60, 60-120 Hz (valeur efficace) sur chaussée lisse et sur un relief de chaussée ; parasite à volant et route parfaitement lisses | volant à 0, embrayage débrayé (la vitesse baisse un peu sur les 7 s), 4 096 pas après 3 s, transformée de Fourier fenêtrée ; relief : `RoadProfileField` de classe B estimée (0,4 / 1,2 / 2 / 4,2 mm RMS par bande de longueur d'onde, [PHYSICS.md](PHYSICS.md#relief-fin-de-chaussée)) ; parasite : sans rugosité synthétique, 0,5-120 Hz |
| `CAMBER_KERB_NM`, `CAMBER_KERB_DNM` (+ `_P`), `CAMBER_KERB_FY`, `CAMBER_KERB_DFY` | à cheval sur un vibreur : pic d'écart de couple et d'effort latéral de la roue avant gauche, roue inclinée (carrossage du manifeste), et écart avec la roue droite (réglage de garage `camberFrontDeg` et `camberRearDeg` à 0) | vibreur de 5 cm sur 30 m, 0,3 m de large, dont le bord extérieur passe par le centre de la roue (sa moitié intérieure roule dessus), 20 m/s, volant à 0 ; écart avec le même passage sur route plate |
| `PARK_NM`, `PARK2_NM` (+ `_P`), `PARK_DRIFT`, `PARK2_DRIFT` | à l'arrêt et à 2 km/h : écart type du couple autour de sa tendance (N·m) et dérive de position en 3 s (m) | 3 s de mise en place puis 3 s ; arrêt : freins serrés, débrayé ; 2 km/h : rapport 1, gaz de maintien, dérive latérale |
| `CATCH_PWR`, `CATCH_LIFT` (+ `_MAX`, `_T`, `_OVR`) | rattrapage d'une dérive arrière de 6° et plus provoquée par l'accélération en virage (20 m, 9 m/s, pleins gaz) ou le lever de pied (24 m à 95 % de la vitesse de saturation) : rattrapée (1) ou non (0), dérive maximale (°), temps de retour sous 2° (s), dépassement inverse (°) | pilote modèle à 0,15 s de réaction : même commandes pendant 0,15 s, puis gaz remis à leur niveau établi et volant du régulateur de cercle appliqué à l'état vu 0,15 s plus tôt, 10 rad/s au plus ; rattrapée : dérive arrière finale sous 3°, cap jamais à plus de 90° de la tangente ; dérive provoquée sous 6° : la note le dit et `_MAX` sort de sa bande |

Les mesures de la deuxième vague partent à vitesse stabilisée par `Trial.Launch` (embrayage et rapport comme `Accelerate`, repli par rapports successifs puis voiture posée à la vitesse si la voiture cale : l'IndyCar ne démarre pas en 2e). Les bandes de `STEP_TQ`, `STEP_YAW`, `L10` sont inchangées : leur justification d'ordre de grandeur n'est pas plus fondée qu'avant et aucun argument physique ou source publique nouveau ne permet de les resserrer (celle de `STEP_TQ` est même en désaccord avec sa propre note : t90 ≈ 2,2·σ/V vaut 15 à 37 ms pour σ de 0,2 à 0,5 m, sous le minimum de 30 ms). `KERB_NM` est révisée : le plafond de 12 N·m est celui de la base après le poids de direction et non du couple de colonne ; son maximum passe à 44 N·m (12 / 0,27, le plus petit poids des manifestes) et `KERB_NM_P` juge le plafond reçu. Aucune bande n'a été réglée sur une valeur mesurée.

Bandes : `L9`, `F1` et `L10` reprennent `targets/<véhicule>.json` avec leur confiance (aujourd'hui toutes `estimate`). Les autres sont dans [`feel-bands.json`](../src/RacingGame.Harness/feel/feel-bands.json) (schéma `feel-bands.schema.json`), toutes `estimate` et chacune avec sa justification d'une ligne : aucune n'a de source publique vérifiée, et les bandes larges sont provisoires, à resserrer après le premier relevé (l'IndyCar contre les journaux rFactor 2 enregistrés par l'utilisateur). Une mesure nouvelle s'ajoute dans `FeelReport.Catalog`, dans `FeelMeasurements*.cs` (partielles de `FfbPhysicsScenarios`, qui réutilisent la rampe, les essais et `CircleStep`) et dans `feel-bands.json` ; un test (`FeelReportTests`) vérifie que chaque mesure a une bande ordonnée, justifiée, et que la comparaison relit le JSON à l'identique.

Limites : chaque groupe de mesures est isolé (un échec donne `NON MESURÉ` sans arrêter les autres) ; la chauffe est mesurée à rythme de virage tenu, pas sur un tour ; `GRIP_HOT` dépend de la largeur de la fenêtre et de `hotGripLoss` ; l'avance `LEAD` se lit sur une rampe de vitesse, où l'angle de volant suit aussi le gradient de sous-virage. Rien de ceci ne remplace l'essai en jeu.

## Procédure

Avant tout : `./tools/verify.ps1 -HeadlessOnly` sur l’état de départ, et un premier `--calibrate` pour relever les valeurs initiales.

### 0. Rassembler les références

Données publiques : masse et lest (BoP), répartition, dimensions, puissance, rapports, dimensions et charges des pneus. Références de piste : meilleurs tours de la catégorie, vitesse de pointe, vitesses mini en virage. Noter la fourchette, pas une valeur unique ; les tours réels varient selon la BoP, les pneus et la météo.

### 1. Masses et inertie

- La masse se décrit par composants (`physics.massComponents`) : la masse totale roulante est la somme des composants. Le chargeur en déduit la masse, le centre de gravité et le tenseur d’inertie complet.
- La répartition avant et la hauteur du centre de gravité se règlent par les positions des composants (X depuis le milieu des essieux, Z au-dessus du sol) ; l’inertie se règle par les inerties propres et l’éloignement des composants.
- Les composants mécaniques décrivent le **véhicule vide** (fluides compris, sans essence ni pilote). Pour l’obtenir depuis les données publiées : masse en ordre de marche réservoir plein compris → retirer le plein ; masse à sec → ajouter les fluides (huile, eau, environ 20 à 30 kg) ; masse réglementaire (BoP, poids minimal) → vérifier si elle inclut le pilote et l’essence, et retirer ce qui est compté.
- Les masses se calibrent à la charge par défaut du composant `fuel` (demi-plein) et au pilote de 80 kg ; le menu permet d’autres charges. Le pilote (`driver`, 80 kg) et l’essence (`fuel`, demi-plein par défaut) sont des composants à part ; le lest éventuel aussi (`ballast`). Voir la [convention de masse](../content/vehicles/README.md#convention-de-masse).
- Les voies viennent des moyeux du GLB ; les garder pour rester cohérent avec le visuel.

### 2. Pneus en ligne droite

- Un slick demande `longitudinalSlipStiffness` ≈ 20–30 et un bloc `tractionSlip` (pic de 0,10 à 0,13 ; 0,13 sur la GT3 R) dans chaque profil de surface utilisé, y compris `TarmacWet`. Sans ce champ, la raideur par défaut de 5,2 fait patiner un slick de plusieurs pourcents à pleine vitesse.
- Indice au banc : un régime moteur au rupteur sous la vitesse de pointe attendue, avec un glissement longitudinal de plusieurs pourcents.

### 3. Moteur, boîte et traînée

- Courbe de couple sous BoP, rapports, `finalDriveRatio`, `efficiency`.
- Vérifier au banc : 0-100, 0-200, 100-200, vitesses de passage, vitesse de pointe.
- La vitesse de pointe seule ne fixe que le rapport puissance / traînée. Utiliser le 100-200 pour séparer les deux, puis la roue libre pour contrôler le SCx.
- Le SCx et le SCz affichés sont mesurés en roulant, aux hauteurs de caisse dynamiques. Ajuster `aeroMap`, `rearDownforceScale` et `dragScale` hors roulage si besoin.

### 3 bis. Forme du pneu (banc de limite)

Avant de régler le grip absolu, mesurer la forme du pneu isolé par essieu avec `--limit <véhicule>` (voir Outils) : dérive au pic (L1), chute après le pic (L2), pic et résidu de Mz (L3, L4), sensibilité à la charge (L5), glissement longitudinal au pic (L6, L7). Leviers du profil de pneu, un à la fois : `peakSlipAngleDegrees`, `lateralSlidingGripFraction`, `tractionSlip.peakSlipRatio` (la chasse émerge de la brosse discrétisée, plus de levier de chasse). Chaque valeur reste dans la plage réelle d'un slick de course et sa source ou son raisonnement va au `SPECIFICATIONS.md`. Si une fiche de pneu (`tools/content/tire_sheet.py`) existe, l'aligner sur le manifeste (`--check` sans écart). Le banc écrit ses courbes dans `artifacts/calibrage-reel/<véhicule>_limit.csv`, à résumer par un script. `--limit-wet <composé>` compare le composé sur `TarmacWet` sans bande. Ne pas régler le grip (étape 4) avant que la forme soit dans ses bandes : le grip dépend de la dérive au pic.

### 4. Grip mécanique puis appui

- Cercle de 40 m (appui négligeable) : régler `lateralGrip` et `loadSensitivity` du profil `TarmacDry`.
- Cercle de 160 m : régler l’appui et la balance aéro, le grip pneu étant figé.
- `nominalLoadNewtons` par essieu (`tires.frontModel`, `rearModel`) : charge de référence de la sensibilité à la charge. Pour une voiture à répartition déséquilibrée, prendre le rapport des charges maximales des pneus réels (Michelin GT3 : 600 / 730 daN), en gardant la moyenne proche d’un quart du poids.

### 5. Freinage

- `frontBrakeTorqueNm` et `rearBrakeTorqueNm` sont **par roue**. Répartir selon les charges dynamiques au freinage :

  part avant ≈ (m·g·r_av + m·a·h/L + appui avant) / (m·g + appui total)

  avec r_av la répartition statique, a la décélération, h la hauteur du centre de gravité et L l’empattement. Pour la GT3 R à 1,6 g : environ 62 % à l’avant ; le manifeste retient 65 % (2 900 / 1 550 N·m par roue) pour suivre le centre de gravité avancé. Un arrière surfreiné fait décrocher l’arrière en entrée de virage.
- Le couple avant doit dépasser le grip avant à haute vitesse (appui compris) pour que l’ABS travaille.
- Banc : distance 200-0 et 250-0 à pédale optimale et à 100 %.

### 6. Aides électroniques

`driverAids.abs` et `driverAids.tractionControl` (voir le guide des véhicules). Le banc compare la même voiture avec et sans aides. L’ABS doit empêcher le blocage sans allonger le freinage. L’antipatinage doit limiter le patinage sur sol mouillé sans ralentir l’accélération.

### 7. Validation sur circuit

- Lancer `--lap`. Le temps QSS donne la capacité théorique de la voiture sur une ligne à courbure minimale, dénivelé compris. Le comparer à la fourchette réelle. S’il est hors fourchette, revenir à l’essai responsable : vitesse de pointe → étape 3, virages lents → étape 4, freinages → étape 5.
- L’écart entre le tour lancé et le QSS mesure le pilote. Ne pas le compenser par la voiture.
- Contrôler les vitesses mini par virage et la vitesse de pointe.

## Diagnostiquer un échec du pilote

1. Relancer avec `LAP_DEBUG` et lire les dernières lignes avant la sortie.
2. Dérive arrière qui diverge pendant un freinage ou une remise des gaz : refaire l’essai `CAL_TRAIL=1` puis `CAL_TRAIL_CLOSED=1`. Si la voiture tient en boucle fermée, c’est le pilote qu’il faut corriger. Si elle part même avec un conducteur qui corrige, examiner la répartition de freinage, le transfert de charge et la charge nominale des pneus.
3. Dérive avant au-delà du pic avec une accélération latérale faible : sous-virage par excès de braquage, ou motricité. Le pilote limite déjà le braquage au pic de dérive.
4. Frein appliqué alors que la vitesse est sous la cible : défaut de la loi de freinage du pilote, pas de la voiture.

Pièges rencontrés :

- La ligne doit minimiser la courbure géométrique. Un critère de secondes différences produit des lignes coudées dans les chicanes.
- Les bornes de largeur sont mesurées par pas de 0,25 m. Elles sont lissées, et la courbure du profil se calcule sur des cordes de 10 m.
- La marge entre le centre de la voiture et le bord praticable (`EdgeMargin`) vaut 0 m : la ligne peut longer le bord de la piste et utiliser les vibreurs, comme le pilote de la télémétrie. Une marge de 0,5 m donnait un QSS plus lent de 0,8 s à Imola. Une marge plus large fausse les chicanes.
- Arrêter une tâche en arrière-plan peut laisser tourner un processus de test (`testhost`), qui verrouille l’exécutable et fait échouer la compilation suivante (MSB3021). Terminer le processus avant de recompiler.

## Chrono optimal du module d'IA et enveloppe

Le module [`RacingGame.AI`](../src/RacingGame.AI/README.md) reprend la méthode de `LapDriver` dans une forme générique et réutilisable par le jeu. Il part de la même enveloppe, mesurée sur le solveur par `CalibrationScenarios.MeasureEnvelope` (`DriverCapability`), et du même profil QSS (ellipse de frottement, pente, boucle refermée) ; la mesure de la voiture reste donc le seul point d'entrée, et le mode optimal ne la remplace pas.

| | `LapDriver` (outil de calibration) | `OptimalLapSearch` (module d'IA) |
| --- | --- | --- |
| Ligne | Courbure minimale sous les bornes du couloir | Temps quasi-statique minimal, pente bornée, puis mélanges avec le centre essayés en simulation |
| Bornes | Asphalte et vibreurs, marge 0 | `TrackLimits` : `Strict`, `Curbs` (défaut), `Free` (= le comportement de `LapDriver`) |
| Vitesse | Échelle par nœud apprise (plafond 1,04, +1 %, −3 % sur échec, arrêt après 3 itérations sans gain de 0,05 s) | Coefficients par nœud appris, mêmes paramètres en options (+3 %, arrêt après 3 itérations sans gain de 0,02 s) ; signaux par nœud : écart de ligne, lacet, rapport de vitesse, utilisation d'adhérence, limites |
| Échauffement | Un tour d'échauffement implicite : le tour mesuré va du deuxième au troisième passage de la ligne | `WarmupLaps` tours préparatoires puis un tour lancé, validé par les portes |
| Sortie | Rapport et CSV sous `artifacts/` | `OptimalLapResult` rejouable (ligne, coefficients, rythme, options) |

À retenir pour la calibration :

- Les principes ci-dessus restent valables : **ne pas caler la voiture sur le chrono optimal**. Il dépend du pilote virtuel, de la règle de limites de piste et du budget de recherche, et il mélange la voiture et le pilote. Il sert à vérifier qu'une voiture calibrée tient un tour rapide sur un circuit, sans sortie de piste ni tête-à-queue.
- Le QSS de l'enveloppe est un **repère, pas une borne** : le pilote en boucle fermée bat de 1,5 s le profil à la limite sur la spéciale en ligne synthétique, parce que le profil est un modèle simplifié (régime quasi-statique, enveloppe ajustée), pas une limite physique. Imola (Porsche 992, `Curbs`) : le QSS de la ligne retenue vaut 120,8 s ; les chronos régulier et optimal sont dans le tableau « Mesures » du [README de `RacingGame.AI`](../src/RacingGame.AI/README.md).
- Sur l’ancien circuit d’Imola (retiré), la ligne qui minimise le temps du QSS n'est pas suivie telle quelle (tour invalide) ; un mélange à 60 % avec le centre l'est. Si un changement de voiture rend le tour optimal invalide, regarder d'abord `OptimalLapResult.History` (quelle piste, quels tours perdus) et `LapRun.Nodes` (où la voiture glisse).
- Limite connue du circuit : les limites sont jugées par matériau (asphalte et vibreurs). Une zone d'asphalte à côté de la piste reste roulable : un tour optimal rapide peut couper par une échappatoire asphaltée. Contrôler la ligne retenue (`LineOffsets`) avant de s'en servir comme référence.

## Cibles du pneu pluie

Le pneu pluie (`compounds[wet]`) se cale sur des cibles relatives au slick de la même voiture, mesurées par le scénario `pneus pluie` ([`WetTireScenarios`](../src/RacingGame.Harness/WetTireScenarios.cs)) :

- sous intensité 50 à l'équilibre (virage R 30 m, pic d'accélération latérale) : au moins + 20 % sur le slick (Porsche : + 35 % ; μ latéral mouillé × 1,4) ;
- sur le sec : entre − 10 % et − 25 % (Porsche : − 18 %, adhérence × 0,80) ;
- après 120 s d'appui à 94 % de la vitesse limite sur R 100 m (Porsche) : bande avant extérieure du pneu pluie au-dessus de `optimalMaxC` (85 °C pour 75), slick dans sa fenêtre (70 °C pour 65–100) ;
- aquaplanage sous 1,5 mm : pneu pluie neuf λ < 0,5 à 200 km/h (le slick au moins 0,5) ; usé à 70 %, début d'aquaplanage au moins 5 % plus bas que neuf.

Le QSS mouillé (W12, W13) mesure l'enveloppe avec un pilote qui dose les pédales sur l'eau quand la voiture n'a ni antipatinage ni ABS (Cup) : accélérateur réduit au-delà de 0,10 de glissement de l'essieu moteur, frein réduit au-delà de 0,10 de glissement de freinage ; pied à fond, la Cup patinait en continu (vitesse maximale 25 m/s sur 1 mm d'eau). Le sec et les voitures à aides sont inchangés au bit.

Ordre de calage : adhérence sèche et mouillée (multiplicateurs de `tarmacWet`), puis sculptures (`evacuationMm`, 0,4 mm sur les trois véhicules), puis fenêtre et capacité thermique. La capacité thermique domine la température d'équilibre (`ΔT = P / (C · k)`) : la baisser échauffe davantage à puissance égale. Valeurs estimées, à confirmer sur un tour mouillé (Imola).

## Limites

- Le pilote de référence reste plus lent que le QSS, surtout en sortie des virages lents. Le QSS est la référence de la voiture ; le tour du pilote sert à vérifier que la voiture tient la piste.
- Le cercle de 40 m est un régime stabilisé. En sortie d’épingle, avec un rapport court et le différentiel, la voiture tient moins que ce que le banc indique.
- La validation sur un seul circuit ne sépare pas complètement le moteur de l’appui. Un deuxième circuit de profil opposé renforce la calibration.

## Chantier de réglage

Recaler une voiture sur des références réelles suit trois règles ; il n'y a plus de mode chantier : la comparaison à une bande se lit dans `--calibration-report`.

- **Rapport** : `dotnet run --project src/RacingGame.DevTools -c Release -- --calibration-report [--vehicle <id>] [--strict] [--out <fichier.tsv>]` donne une ligne par bande (mesure, bande, écart, confiance, `OK`, `HORS` ou `HORS-INFO`) et le total ; `--strict` rend 1 s'il reste une bande bloquante hors cible. Le contrôle transitoire « calibrage : bandes bloquantes » lance le même code ; il sera retiré au plan 3.
- **Cibles en données** : les bandes vivent dans `src/RacingGame.Harness/targets/<véhicule>.json` (voir [calibration-references.md](calibration-references.md)), plus dans le code. Un écart à une bande se corrige par un levier du manifeste, jamais en élargissant la bande sans source.
- **Confiance** : `sourced` (source publiée) et `validated` (confirmée par un essai en jeu) sont bloquantes ; `estimate` est signalée sans bloquer et ne justifie aucune retouche sans source. Une cible contestée garde sa bande et reçoit une note.

## Exemple historique : Porsche 911 GT3 R (992), calée sur Imola (circuit retiré)

Les valeurs ci-dessous sont celles du manifeste ; le détail de chaque levier et ses sources sont dans [la fiche de la Porsche](../content/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md).

| Grandeur | Valeur |
|---|---|
| Masse roulante | 1373 kg par défaut : voiture vide 1250 kg (composant `chassis`, masse d’homologation sans pilote ni essence) + pilote 80 kg + demi-plein 43 kg |
| Répartition / centre de gravité | 0,42 sur l’avant avec pilote et demi-plein ; centre de gravité à 0,44 m (estimation) |
| Pneus slick | raideur longitudinale 25, motricité au pic à 13 %, charges nominales 3100 / 4000 N |
| Freins par roue | 2900 / 1550 N·m (65 % à l’avant, centre de gravité avancé) |
| Banc | SCx de roue libre 1,00 m², SCz 2,06 m², balance 43,3 % ; 0-100 3,39 s ; vitesse de pointe 281 km/h ; 200-0 104 m ; R40 1,55 g |
| Imola (historique, circuit retiré) | QSS 100,7 s (bande P1 99-103 s) ; pole LMGT3 réelle 1:42,365 ; tour lancé du pilote 2:27,565 (écart du pilote, pas de la voiture) |

### Recalibration du grip (2026-11-24)

Le grip absolu est le seul levier de cette étape, réglé sur les cercles et le freinage ; la balance, le moteur et les masses ne bougent pas pendant la mesure. Valeurs retenues alors sur le slick de la Porsche (`compound.front`) : `longitudinalGrip` 1,85, `lateralGrip` 2,20 (1,92 à l’avant et 2,02 à l’arrière aujourd’hui, voir plus bas). Effet mesuré au banc à cette étape : R40 1,34 → 1,54 g, R160 1,39 → 1,69 g, 200-0 de 100,5 à 89,3 m, 250-0 133,8 m (les valeurs du banc actuel sont dans le tableau ci-dessus et dans la fiche du véhicule).

Références publiques : puissance 416 kW et 1 250 kg (BoP, Porsche) ; pole LMGT3 WEC Imola 2024 en 1:42,365 (Malykhin, Manthey Porsche). Aucune donnée publique fiable de grip ou d’appui de la GT3 R n’a été trouvée : le 200-0 d’environ 85-90 m est une estimation de classe GT3 (bande D5 82-95 m). Un écart d’environ 3 s avec le temps réel subsistait à cette étape, à attribuer à l’appui (carte aéro synthétique) et à la motricité en sortie de virage lent. Point ouvert : `--aero verify` échoue sur la balance au freinage (43,32 → 43,83 %), indépendamment du grip.

### Recalage sur télémétrie MoTeC (2026-11-24 et 2026-11-25)

Source : export CSV MoTeC d’un tour lancé à Imola (992 GT3 R, 100,1 s, 200 Hz, 4 862 m, vitesse de pointe 266 km/h), placé dans `motec/`, avec le setup FRI3_992_SPA_RS_20_25_v1.10.3.json joint. Ce setup est un fichier **Assetto Corsa Competizione** (essence 48 L, aile 9, répartition de freinage 26, TC1 4, ABS 3) : la référence est donc un simulateur, pas une voiture réelle. Les canaux sont arrondis à l’entier : `G_LAT` et `G_LON` (m/s²) sont inexploitables (quantifiés à 0,1 g), la vitesse est en m/s entiers. On n’exploite que des moyennes lissées et le profil de vitesse en fonction de la distance intégrée.

Constats et valeurs retenues :

- **Accélération trop faible** : la voiture mesurée accélérait environ 9 % plus fort que le manifeste. La cause était le plancher : ses sondes de contact, prises sur un modèle 3D déjà posé, frottaient la route dès que la caisse s’enfonçait ([sondes de carrosserie](../content/vehicles/README.md#sondes-de-carrosserie)). Le manifeste avait été allégé de 90 kg et son adhérence latérale montée à 2,20 pour compenser. Plancher corrigé, il porte la masse d’homologation (1 250 kg à vide, sans pilote ni essence) et une adhérence latérale de 1,92 à l’avant et 2,02 à l’arrière ; le moteur reste à 416 kW.
- **Accélération** : 100-200 km/h en 5,73 s et vitesse de pointe de 281 km/h (MoTeC : 266 km/h). À la recalibration, l’enveloppe suivait la télémétrie à 0,05 g près de 140 à 260 km/h.
- **Rapports** : régime / vitesse mesuré 241 / 191,5 / 157,4 / 133,4 / 115,6 tr/min par m/s (rapports 2 à 6) contre 247 / 194 / 158 / 134 / 113 avec le manifeste (écart de 0,4 à 2,5 %, compatible avec le patinage). Rapports conservés.
- **Freinage** : décélération mesurée de 1,6 à 1,9 g (médiane 1,73 g à 180-220 km/h, pics à 2,0 g) ; l’enveloppe donne 1,98 à 2,05 g de 160 à 200 km/h, le 200-0 est de 89 m.
- **Grip** : `TarmacDry` 1,85 (longitudinal) / 1,92 à l’avant et 2,02 à l’arrière (latéral). Avec 2,20 et le plancher frottant, les vitesses mini en virage étaient à 0-9 km/h de la télémétrie ; elles n’ont pas été remesurées depuis.
- **QSS** : 100,7 s contre 100,1 s mesuré. La marge de bord de la ligne (`EdgeMargin`) est de 0 m (vibreurs utilisables). L’écart moyen de vitesse avec la télémétrie est de 6,8 km/h, surtout à la sortie du dernier virage et dans la chicane vers 1 300 m, où le pilote mesuré prend une trajectoire plus droite que la ligne de courbure minimale.
- **Mesure du banc** : le cercle (`Circle`) relève le pic de g sur une rampe de vitesse pendant que les pneus chauffent. Chaque rampe se fait à rapport fixe : un passage à la limite d’adhérence bruitait la mesure de ±0,1 g.
- **Seuils de scénarios sensibles à la masse et au grip**. `tests/RacingGame.Physics.Tests/Vehicule/FuelScenarios.cs` dérive les masses à vide, demi-plein et plein des composants du manifeste. Le pic de couple du limiteur de stand (`DashboardScenarios.cs` de `src/RacingGame.Harness`) est borné à 665 / 490 du couple maximal. Sur le tour de Sebring à 400 Hz, le scénario de tour de Sebring tolère 0,05 % des échantillons au-dessus du plafond FFB de 12 N·m. Le pic est affiché à titre de diagnostic.
- **Aérodynamique** : le contrôle « au freinage la plongée doit accroître la balance AV » exige une masse correcte (avec une masse excessive, la caisse plongeait trop peu).

### Équilibre dans les virages rapides (2026-11-25)

Constat de départ : en virage stabilisé à vitesse tenue (`CAL_BALANCE=1`), l’arrière saturait avant l’avant. À 185 km/h sur 160 m (1,65 g), le pneu arrière était à 99-100 % de son grip contre 87 % à l’avant, puis la voiture partait en tête-à-queue (dérive arrière de 88°) sans passer par un sous-virage. Le défaut ne tenait ni au grip ni à la masse, et un conducteur qui corrige tient l’essai de freinage en appui (`CAL_TRAIL_CLOSED=1`) : il s’agit bien de la voiture.

Trois leviers répartissent le transfert de charge et suivent le centre de gravité ; une seule des deux premières mesures ne suffisait pas (les barres seules réglaient le R80 mais pas le R160 à 185 km/h ; le centre de gravité seul non plus), et avancer davantage le centre de gravité (−0,19 m) ne change rien de plus :

1. barres anti-roulis (`antiRollRateNPerMeter`) : 33 900 N/m à l’avant, 11 300 N/m à l’arrière ;
2. centre de gravité avancé : composant `chassis` en X −0,22 m (environ 42 % de la masse sur l’avant avec pilote et demi-plein) ;
3. freins : 2 900 / 1 550 N·m par roue, soit 65 % à l’avant.

Résultat mesuré à la mise au point (barres de 24 000 / 8 000 N/m, à relever à nouveau avec les barres actuelles) : R80 tenu à 130 km/h (1,65 g, dérive AV 5,3° / AR 4,1°), R160 tenu à 185 km/h (1,68 g, AV 4,6° / AR 3,7°), R300 tenu à 240 km/h (1,44 g). Au-delà de la limite de la voiture (R160 à 195 km/h, 1,84 g requis pour 1,78 g disponibles) l’arrière part encore en tête-à-queue : à étudier si une sortie progressive est souhaitée. Les valeurs de répartition de masse et de barres sont des estimations.

Limites : l’essai de freinage en appui en boucle ouverte à 1,3 g et 0,3 de frein donne encore une dérive arrière de 19°. Le seuil de reprise du couple FFB en virage lent sur mouillé (`FfbPhysicsScenarios.cs`) est de 93 % du couple établi.
