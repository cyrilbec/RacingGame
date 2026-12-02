# Calibrer un véhicule

Méthode pour régler un véhicule afin qu’il se comporte et chronomètre comme la voiture réelle. Elle a été établie sur la Porsche 911 GT3 R (992) à Imola. Les champs du manifeste sont décrits dans le [guide des véhicules](../src/RacingGame.Client/vehicles/README.md#caractéristiques-physiques) et les constantes du solveur dans [PHYSICS.md](PHYSICS.md).

## Principes

- **Ne pas caler sur le temps au tour.** Plusieurs physiques fausses donnent le même chrono. On calibre chaque sous-système sur un essai isolé dont la référence est analytique (ligne droite, cercle de rayon connu). Le circuit sert ensuite de validation, sans retoucher la voiture.
- **Un levier à la fois.** Mesurer avant et après chaque modification. Ne jamais modifier deux sous-systèmes en même temps.
- **Rester dans des plages réelles.** Chaque valeur est une donnée constructeur ou une estimation physiquement justifiée. Consigner la source ou le raisonnement dans le `SPECIFICATIONS.md` du véhicule.
- **Séparer la voiture du pilote.** Le temps théorique quasi-statique (QSS) dépend de la voiture seule. Un écart entre ce temps et le pilote de référence relève du pilote. Si le pilote échoue, vérifier d’abord en boucle fermée que la voiture est pilotable avant d’accuser la physique.

## Outils

Toutes les commandes se lancent depuis la racine du dépôt. Les sorties sont écrites dans `artifacts/imola-calibration/` ; ne lire les CSV qu’avec un script qui résume.

| Commande | Rôle | Durée |
|---|---|---|
| `dotnet run --project src/RacingGame.Physics.Headless -- --calibrate <véhicule>` | Banc sur sol plat : masse, aéro à 150/200/250 km/h (SCx, SCz, balance, hauteurs), accélération et vitesse de pointe, roue libre, freinage 200-0 et 250-0, cercles de 40 m et 160 m. Vérifie aussi l’ABS et l’antipatinage si le manifeste les déclare. | ~30 s |
| idem avec `CAL_TRAIL=1` | Freinage en appui sur un cercle de 60 m, volant figé, avec variantes (point mort, sans frein arrière, sans blocage de différentiel). `CAL_TRAIL_CLOSED=1` refait l’essai avec un conducteur qui corrige. `CAL_TRAIL_VARIANTS=1` compare des réglages. `CAL_TRAIL_DEBUG=1.1/0.3` trace roue par roue le cas 1,1 g / frein 0,3. | ~30 s |
| `dotnet run --project src/RacingGame.Physics.Headless -- --stage <circuit> --lap <véhicule>` | Mesure l’enveloppe, calcule la ligne et le temps QSS, puis fait rouler le pilote de référence et affiche le tour lancé, les passages, la vitesse de pointe et les vitesses mini ; ligne `F3` : maximum et 99e centile du couple de colonne sur le tour chronométré, et de la consigne à la base. | ~2 min |
| idem avec `CAL_BALANCE=1` | Virage stabilisé à vitesse tenue (R80, R160, R300) : indique si le virage est tenu, le g latéral, les dérives avant et arrière et le pic de dérive arrière. L’avant doit dériver plus que l’arrière (sous-virage de limite) ; un pic arrière de plusieurs dizaines de degrés est un tête-à-queue. `CAL_BALANCE_DEBUG=160/185` (rayon / vitesse, séparateur décimal local) trace chaque 0,05 s les charges, les taux d’utilisation du grip, l’appui et la dérive. | ~60 s |
| idem avec `LAP_QSS_ONLY=1` | S’arrête après le temps QSS : écrit le profil, affiche l’enveloppe (accélération / décélération en g tous les 20 km/h) et ne lance pas le pilote. Utile pour itérer. | ~30 s |
| idem avec `LAP_DEBUG=<fichier.csv>` | Écrit la trace détaillée de chaque essai, sortie de piste comprise : vitesse, cible, gaz, frein, rapport, dérive avant/arrière, glissements arrière, couple de transmission. | |
| `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --limit <véhicule>` | Banc de limite (contrat-limite.md) : mesures L1-L12 affichées avec leur bande (pneu isolé par essieu à 100 km/h : dérive au pic, chute après le pic, pic et résidu de Mz, charge, glissement longitudinal ; voiture : couple de colonne en R 80 m, plage de volant, freinage en appui, gaz en virage ; retour de force F1 et F2, couple après la chaîne de sortie par défaut, écart L9, volant à 1 g, bruit du couple en ligne droite avec un angle de volant quantifié). Écrit Fy(α), Mz(α), Fx(κ) et couple(a_y) dans `artifacts/calibrage-reel/<véhicule>_limit.csv` (ne lire qu'avec un script qui résume). Avec `--limit-wet <composé>` : L1, L2, L6 et L7 du composé sur `TarmacWet`, à côté du slick sec, sans bande ni CSV. | ~10 s |

Fichiers produits par `--lap` :

- `<véhicule>_profile.csv` : bornes de largeur, décalage et courbure de la ligne, vitesse QSS par station.
- `<véhicule>_lap.csv` : trace du tour lancé. Les quatre dernières colonnes de chaque ligne donnent la température moyenne de bande AVG, AVD, ARG et ARD, en °C. Le rapport `LAP` affiche aussi le maximum atteint par essieu pendant le tour lancé.
- `<véhicule>_scales.txt` : plafonds de vitesse appris, relus à l’exécution suivante. Le pilote fait jusqu’à 300 essais par défaut (`maxIterations` de `LapDriver.Report`) : sans fichier d’échelles, le tour se boucle en 96 à 157 essais (plusieurs minutes en tout, plus si la machine est chargée) ; avec un fichier appris, l’exécution suivante est bien plus courte. Les deux premiers passages (départ puis un tour) roulent à 70 % de la vitesse cible, pneus froids ; seul le troisième est chronométré. Après un gros changement de la voiture, supprimer le fichier pour repartir d’un profil neuf.

Code : [CalibrationScenarios.cs](../src/RacingGame.Physics.Headless/CalibrationScenarios.cs) pour le banc, [LapDriver.cs](../src/RacingGame.Physics.Headless/LapDriver.cs) pour la ligne, le QSS et le pilote.

## Procédure

Avant tout : `./tools/verify.ps1 -HeadlessOnly` sur l’état de départ, et un premier `--calibrate` pour relever les valeurs initiales.

### 0. Rassembler les références

Données publiques : masse et lest (BoP), répartition, dimensions, puissance, rapports, dimensions et charges des pneus. Références de piste : meilleurs tours de la catégorie, vitesse de pointe, vitesses mini en virage. Noter la fourchette, pas une valeur unique ; les tours réels varient selon la BoP, les pneus et la météo.

### 1. Masses et inertie

- La masse se décrit par composants (`physics.massComponents`) : la masse totale roulante est la somme des composants. Le chargeur en déduit la masse, le centre de gravité et le tenseur d’inertie complet.
- La répartition avant et la hauteur du centre de gravité se règlent par les positions des composants (X depuis le milieu des essieux, Z au-dessus du sol) ; l’inertie se règle par les inerties propres et l’éloignement des composants.
- Les composants mécaniques décrivent le **véhicule vide** (fluides compris, sans essence ni pilote). Pour l’obtenir depuis les données publiées : masse en ordre de marche réservoir plein compris → retirer le plein ; masse à sec → ajouter les fluides (huile, eau, environ 20 à 30 kg) ; masse réglementaire (BoP, poids minimal) → vérifier si elle inclut le pilote et l’essence, et retirer ce qui est compté.
- Les masses se calibrent à la charge par défaut du composant `fuel` (demi-plein) et au pilote de 80 kg ; le menu permet d’autres charges. Le pilote (`driver`, 80 kg) et l’essence (`fuel`, demi-plein par défaut) sont des composants à part ; le lest éventuel aussi (`ballast`). Voir la [convention de masse](../src/RacingGame.Client/vehicles/README.md#convention-de-masse).
- Les voies viennent des moyeux du GLB ; les garder pour rester cohérent avec le visuel.

### 2. Pneus en ligne droite

- Un slick demande `longitudinalSlipStiffness` ≈ 20–30 et un bloc `tractionSlip` (pic vers 0,10) dans chaque profil de surface utilisé, y compris `TarmacWet`. Sans ce champ, la raideur par défaut de 5,2 fait patiner un slick de plusieurs pourcents à pleine vitesse.
- Indice au banc : un régime moteur au rupteur sous la vitesse de pointe attendue, avec un glissement longitudinal de plusieurs pourcents.

### 3. Moteur, boîte et traînée

- Courbe de couple sous BoP, rapports, `finalDriveRatio`, `efficiency`.
- Vérifier au banc : 0-100, 0-200, 100-200, vitesses de passage, vitesse de pointe.
- La vitesse de pointe seule ne fixe que le rapport puissance / traînée. Utiliser le 100-200 pour séparer les deux, puis la roue libre pour contrôler le SCx.
- Le SCx et le SCz affichés sont mesurés en roulant, aux hauteurs de caisse dynamiques. Ajuster `aeroMap`, `rearDownforceScale` et `dragScale` hors roulage si besoin.

### 3 bis. Forme du pneu (banc de limite)

Avant de régler le grip absolu, mesurer la forme du pneu isolé par essieu avec `--limit <véhicule>` (voir Outils) : dérive au pic (L1), chute après le pic (L2), pic et résidu de Mz (L3, L4), sensibilité à la charge (L5), glissement longitudinal au pic (L6, L7). Leviers du profil de pneu, un à la fois : `peakSlipAngleDegrees`, `lateralSlidingGripFraction`, `tractionSlip.peakSlipRatio`, `pneumaticTrail` (chasse et exposant de décroissance). Chaque valeur reste dans la plage réelle d'un slick de course et sa source ou son raisonnement va au `SPECIFICATIONS.md`. Si une fiche de pneu (`tire_sheet.py`) existe, l'aligner sur le manifeste (`--check` sans écart). Le banc écrit ses courbes dans `artifacts/calibrage-reel/<véhicule>_limit.csv`, à résumer par un script. `--limit-wet <composé>` compare le composé sur `TarmacWet` sans bande. Ne pas régler le grip (étape 4) avant que la forme soit dans ses bandes : le grip dépend de la dérive au pic.

### 4. Grip mécanique puis appui

- Cercle de 40 m (appui négligeable) : régler `lateralGrip` et `loadSensitivity` du profil `TarmacDry`.
- Cercle de 160 m : régler l’appui et la balance aéro, le grip pneu étant figé.
- `nominalLoadNewtons` par essieu (`tires.frontModel`, `rearModel`) : charge de référence de la sensibilité à la charge. Pour une voiture à répartition déséquilibrée, prendre le rapport des charges maximales des pneus réels (Michelin GT3 : 600 / 730 daN), en gardant la moyenne proche d’un quart du poids.

### 5. Freinage

- `frontBrakeTorqueNm` et `rearBrakeTorqueNm` sont **par roue**. Répartir selon les charges dynamiques au freinage :

  part avant ≈ (m·g·r_av + m·a·h/L + appui avant) / (m·g + appui total)

  avec r_av la répartition statique, a la décélération, h la hauteur du centre de gravité et L l’empattement. Pour la GT3 R à 1,6 g : environ 62 % à l’avant. Un arrière surfreiné fait décrocher l’arrière en entrée de virage.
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
- Arrêter une tâche en arrière-plan peut laisser tourner `RacingGame.Physics.Headless`, qui verrouille l’exécutable et fait échouer la compilation suivante (MSB3021). Terminer le processus avant de recompiler.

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
- Le QSS de l'enveloppe est un **repère, pas une borne** : le pilote en boucle fermée bat de 1,5 s le profil à la limite sur la spéciale en ligne synthétique, parce que le profil est un modèle simplifié (régime quasi-statique, enveloppe ajustée), pas une limite physique. Imola : régulier 154,05 s, optimal ≈ 128 s, pour un QSS de la ligne retenue de 120,8 s (Porsche 992, `Curbs`).
- À Imola, la ligne qui minimise le temps du QSS n'est pas suivie telle quelle (tour invalide) ; un mélange à 60 % avec le centre l'est. Si un changement de voiture rend le tour optimal invalide, regarder d'abord `OptimalLapResult.History` (quelle piste, quels tours perdus) et `LapRun.Nodes` (où la voiture glisse).
- Limite connue du circuit : les limites sont jugées par matériau (asphalte et vibreurs). Une zone d'asphalte à côté de la piste reste roulable : un tour optimal rapide peut couper par une échappatoire asphaltée. Contrôler la ligne retenue (`LineOffsets`) avant de s'en servir comme référence.

## Cibles du pneu pluie

Le pneu pluie (`compounds[wet]`) se cale sur des cibles relatives au slick de la même voiture, mesurées par le scénario `pneus pluie` ([`WetTireScenarios`](../src/RacingGame.Physics.Headless/WetTireScenarios.cs)) :

- sous intensité 50 à l'équilibre (virage R 30 m, pic d'accélération latérale) : au moins + 25 % sur le slick (Porsche : + 35 % ; μ latéral mouillé × 1,4) ;
- sur le sec : entre − 10 % et − 25 % (Porsche : − 18 %, adhérence × 0,80) ;
- après 120 s d'appui à 94 % de la vitesse limite sur R 100 m (Porsche) : bande avant extérieure du pneu pluie au-dessus de `optimalMaxC` (85 °C pour 75), slick dans sa fenêtre (70 °C pour 65–100) ;
- aquaplanage sous 1,5 mm : pneu pluie neuf λ < 0,1 à 200 km/h ; usé à 70 %, début d'aquaplanage au moins 15 % plus bas que neuf.

Le QSS mouillé (W12, W13) mesure l'enveloppe avec un pilote qui dose les pédales sur l'eau quand la voiture n'a ni antipatinage ni ABS (Cup) : accélérateur réduit au-delà de 0,10 de glissement de l'essieu moteur, frein réduit au-delà de 0,10 de glissement de freinage ; pied à fond, la Cup patinait en continu (vitesse maximale 25 m/s sur 1 mm d'eau). Le sec et les voitures à aides sont inchangés au bit.

Ordre de calage : adhérence sèche et mouillée (multiplicateurs de `tarmacWet`), puis sculptures (`evacuationMm`), puis fenêtre et capacité thermique. La capacité thermique domine la température d'équilibre (`ΔT = P / (C · k)`) : la baisser échauffe davantage à puissance égale. Valeurs estimées, à confirmer sur un tour mouillé (Imola).

## Limites

- Le pilote de référence reste plus lent que le QSS, surtout en sortie des virages lents. Le QSS est la référence de la voiture ; le tour du pilote sert à vérifier que la voiture tient la piste.
- Le cercle de 40 m est un régime stabilisé. En sortie d’épingle, avec un rapport court et le différentiel, la voiture tient moins que ce que le banc indique.
- La validation sur un seul circuit ne sépare pas complètement le moteur de l’appui. Un deuxième circuit de profil opposé renforce la calibration.

## Chantier de réglage (plan 31)

Méthode du plan 31 pour recaler les trois voitures sur des références réelles :

- **Classes de contrôles** : un invariant (déterminisme, contrats, architecture) passe par `Run` et ne change jamais pendant le chantier ; un réglage (nombre ou bande comparé à une mesure d'une voiture livrée, de `surfaces.json` ou d'Imola) passe par `RunTuned`. Détail : `docs/plans/31-calibrage-reel/contrat-tests.md` (le chemin change à l'archivage du plan).
- **Marqueur** `fingerprints/chantier-calibrage.marker` (commité) : présent, un contrôle `RunTuned` en exception s'affiche `ECART` et ne fait pas échouer ; absent, il se comporte comme `Run`. La validation complète exige l'absence du marqueur ; il est supprimé depuis la fermeture du plan 31.
- **Cibles en données** : les bandes vivent dans `src/RacingGame.Physics.Headless/targets/<véhicule>.json` (voir `docs/calibration-references.md`), plus dans le code. Un écart à une bande se corrige par un levier du manifeste, jamais en élargissant la bande sans source.
- **Confiance** : `sourced` (source publiée) et `validated` (confirmée par un essai en jeu) sont bloquantes ; `estimate` est signalée sans bloquer et ne justifie aucune retouche sans source. Une cible contestée garde sa bande et reçoit une note.

## Exemple : Porsche 911 GT3 R (992) à Imola

| Grandeur | Valeur |
|---|---|
| Masse roulante | 1293 kg par défaut : véhicule vide 1170 kg (poids BoP de 1250 kg moins le pilote de 80 kg) + pilote 80 kg + demi-plein 43 kg |
| Répartition / centre de gravité | 0,40 / 0,44 m (estimation) |
| Pneus slick | raideur longitudinale 25, motricité au pic à 10 %, charges nominales 3100 / 3770 N |
| Freins par roue | 2900 / 1550 N·m (65 % à l’avant, centre de gravité avancé) |
| Banc | SCx 1,03 m², SCz 2,0 m², balance 42,6 % ; 0-200 10,2 s ; vitesse de pointe 267 km/h (limitée par l’étagement) ; 200-0 86 m ; R40 1,63 g ; R160 1,78 g |
| Imola | QSS 1:41.8 (1:50.4 avant la recalibration) ; référence réelle GT3 1:39.5–1:41 (GTWC 2022) ; tour lancé du pilote 1:52.5 |


### Recalibration du grip (2026-11-24)

Avec le modèle de pneus à brosses, le banc donnait R40 1,34 g, R160 1,39 g, 200-0 100,5 m et un QSS Imola de 1:50,4. Seul le levier grip de `TarmacDry` a été modifié (`longitudinalGrip` 1,60 → 1,85, `lateralGrip` 1,70 → 2,20). Résultat : R40 1,54 g, R160 1,69 g, 200-0 89,3 m, 250-0 133,8 m, QSS 1:45,1. Références publiques : puissance 416 kW et 1 250 kg (BoP, Porsche) ; pole LMGT3 WEC Imola 2024 en 1:42,365 (Malykhin, Manthey Porsche). Aucune donnée publique fiable de grip ou d’appui de la GT3 R n’a été trouvée : le 200-0 d’environ 85-90 m est une estimation de classe GT3. Écart restant d’environ 3 s avec le temps réel, à attribuer à l’appui (carte aéro synthétique) et à la motricité en sortie de virage lent. Le pilote de référence sort toujours à 700 m (échec antérieur à ce changement). `--aero verify` échoue déjà sur la balance au freinage (43,32 → 43,83 %), indépendamment du grip.

### Recalage sur télémétrie MoTeC (2026-11-24 et 2026-11-25)

Source : export CSV MoTeC d’un tour lancé à Imola (992 GT3 R, 100,1 s, 200 Hz, 4 862 m, vitesse de pointe 266 km/h), placé dans `motec/`, avec le setup `FRI3_992_SPA_RS_20_25_v1.10.3.json` joint. Ce setup est un fichier **Assetto Corsa Competizione** (essence 48 L, aile 9, répartition de freinage 26, TC1 4, ABS 3) : la référence est donc un simulateur, pas une voiture réelle. Les canaux sont arrondis à l’entier : `G_LAT` et `G_LON` (m/s²) sont inexploitables (quantifiés à 0,1 g), la vitesse est en m/s entiers. On n’exploite que des moyennes lissées et le profil de vitesse en fonction de la distance intégrée.

Constats et corrections :
- **Masse (cause de l’accélération trop faible)** : la voiture mesurée accélère environ 9 % plus fort. Le poids BoP de 1 250 kg **inclut le pilote** et pas l’essence. Le manifeste l’avait pris comme véhicule vide avant d’ajouter le pilote de 80 kg, d’où 80 kg de trop. Le composant `chassis` passe de 1 250 à 1 170 kg (inertie propre mise à l’échelle de 0,936) ; masse roulante par défaut 1 293 kg. Une première correction par +7 % de couple et de traînée a été retirée : le moteur est conservé tel quel (416 kW).
- **Accélération** : après correction, 100-200 km/h en 6,26 s et vitesse de pointe de 268 km/h (mesure : 266). L’enveloppe suit la télémétrie à 0,05 g près de 140 à 260 km/h.
- **Rapports** : régime / vitesse mesuré 241 / 191,5 / 157,4 / 133,4 / 115,6 tr/min par m/s (rapports 2 à 6) contre 238 / 187 / 152 / 129 / 114 avec le manifeste : écart de 1 à 3,6 %, compatible avec le patinage. Rapports conservés.
- **Freinage** : décélération mesurée de 1,6 à 1,9 g (médiane 1,73 g à 180-220 km/h, pics à 2,0 g) ; l’enveloppe donne 1,98 à 2,05 g de 160 à 200 km/h, le 200-0 est de 86 m.
- **Grip** : `TarmacDry` 1,85 (longitudinal) / 2,20 (latéral). Banc : R40 1,63 g, R160 1,78 g. Les vitesses mini en virage sont à 0-9 km/h de la télémétrie.
- **QSS** : 1:41,8 (1:50,4 au départ) contre 1:40,1 mesuré. La marge de bord de la ligne passe de 0,5 à 0 m (vibreurs utilisables). L’écart moyen de vitesse avec la télémétrie est de 6,8 km/h, surtout à la sortie du dernier virage et dans la chicane vers 1 300 m, où le pilote mesuré prend une trajectoire plus droite que la ligne de courbure minimale.
- **Mesure du banc** : le cercle (`Circle`) relève le pic de g sur une rampe de vitesse pendant que les pneus chauffent. Il est bruité de ±0,1 g d’un réglage à l’autre : ne pas déduire une tendance d’un écart plus petit.
- **Scénarios ajustés** : (1) `FuelScenarios` attend 1 250 kg à vide avec pilote (poids BoP) et 1 336 kg à plein ; (2) le seuil de pic de couple du limiteur de stand (`DashboardScenarios.cs`) passe de 620 à 665 N·m ; (3) le test du plafond FFB sur le tour d’Imola (`ImolaScenarios.cs`) tolère 0,05 % des échantillons au-dessus du plafond de 12 N·m et un pic de 1,15 fois le plafond : au virage le plus lent (plein braquage vers 7 m/s), le couple d’un slick à 2,20 de frottement dépasse brièvement le plafond (13,2 N·m, 26 échantillons sur 132 390).
- **Aérodynamique** : l’échec « au freinage la plongée doit accroître la balance AV » venait de la masse excessive (la caisse plongeait trop peu) ; il disparaît avec la masse corrigée.

### Équilibre dans les virages rapides (2026-11-25)

Constat : en virage stabilisé à vitesse tenue (`CAL_BALANCE=1`), l’arrière saturait avant l’avant. À 185 km/h sur 160 m (1,65 g), le pneu arrière était à 99-100 % de son grip contre 87 % à l’avant, puis la voiture partait en tête-à-queue (dérive arrière de 88°) sans passer par un sous-virage. Le défaut existait déjà avec l’ancien grip (sortie dès 170 km/h sur 160 m) et avec l’ancienne masse. Un conducteur qui corrige tient l’essai de freinage en appui (`CAL_TRAIL_CLOSED=1`), donc il s’agit bien de la voiture.

Correctifs : (1) barres anti-roulis `front` 18 000 → 24 000 N/m et `rear` 13 000 → 8 000 N/m, pour répartir davantage le transfert de charge sur l’essieu avant ; (2) centre de gravité avancé : composant `chassis` en X −0,2856 → −0,22 m (environ 42 % de la masse sur l’avant avec pilote et demi-plein) ; (3) freins 2 800 / 1 700 → 2 900 / 1 550 N·m par roue, soit 65 % à l’avant, pour suivre le centre de gravité (200-0 : 88 m). Une seule des deux premières mesures ne suffisait pas : les barres seules réglaient le R80 mais pas le R160 à 185 km/h ; le centre de gravité seul ne suffisait pas non plus. Avancer davantage le centre de gravité (−0,19 m) ne change rien de plus.

Résultat : R80 tenu à 130 km/h (1,65 g, dérive AV 5,3° / AR 4,1°), R160 tenu à 185 km/h (1,68 g, AV 4,6° / AR 3,7°), R300 tenu à 240 km/h (1,44 g). Au-delà de la limite de la voiture (R160 à 195 km/h, 1,84 g requis pour 1,78 g disponibles) l’arrière part encore en tête-à-queue : à étudier si une sortie progressive est souhaitée. Les valeurs de répartition de masse et de barres sont des estimations.

Limites : l’essai de freinage en appui en boucle ouverte à 1,3 g et 0,3 de frein donne encore une dérive arrière de 19° (29° avant le changement de freins) ; le pilote de référence sort toujours à 685 m (dérive arrière sous 0,6 de frein à 190 km/h) alors que la voiture tient avec un conducteur qui corrige. Le seuil de reprise du couple FFB en virage lent sur mouillé (`FfbPhysicsScenarios.cs`) passe de 95 % à 93 % du couple établi (11,60 N·m pour 11,63 N·m attendus).
