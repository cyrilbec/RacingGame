# IndyCar 2026 Road — fiche de spécifications

## Source et droits

- Variante annoncée dans les caractéristiques UI du mod : Dallara IR-18 Aeroscreen Road Course, année 2026 (description source : 2020–2026).
- Auteur déclaré : Loganmanex ; source : `https://www.patreon.com/c/LoganmanexACMods`.
- Aucun fichier LICENSE, NOTICE, README ou CREDIT n’a été trouvé à la racine du mod. L’utilisateur confirme disposer de l’autorisation de redistribution du modèle, des textures et de l’audio (10 décembre 2026).
- 79 dossiers de livrées sont présents. Le GLB livré utilise `2026 10 Alex Palou DHL`; les autres livrées, KN5, `data.acd` et banque audio restent hors du dépôt.

## Conversion et géométrie

- Source visuelle : `dallara_ir18_aeroscreen_road_course.kn5` (151 509 320 octets). Conversion avec `tools/content/assetto_corsa/import_ac_car.py`, skin `2026 10 Alex Palou DHL`, plafond texture par défaut 2048 px.
- Sortie : `indycar_2026_road.glb`, 31,7 Mo, 244 maillages, 61 matériaux et 52 images intégrées.
- Repère source AC converti par rotation 180° autour de Y : avant `-Z`, haut `+Y`, droite `+X`; déterminant positif, sans miroir.
- Emprise GLB : min `(-1,021; 0,008; -2,592)` m, max `(1,023; 1,181; 2,641)` m; dimensions `2,045 × 1,173 × 5,232` m.
- Quatre ensembles distincts et hiérarchisés : `HUB_LF/WHEEL_LF`, `HUB_LR/WHEEL_LR`, `HUB_RF/WHEEL_RF`, `HUB_RR/WHEEL_RR`. Chaque ensemble conserve sa géométrie de pneu et de jante sous le nœud de roue.
- Cockpit présent : `COCKPIT_HR`, `COCKPIT_LR`, `AEROSCREEN_IN`, `DISPLAY_mesh`, volant, palettes et nœuds LED. L’écran a des UV dans `u=0,0049..0,9865`, `v=-0,9941..-0,3895`.
- Dix animations KSAnim sont fournies par le mod (direction, suspensions, halo et passages de rapports); elles ne sont pas converties ni validées dans Godot à cette étape.

## Données absentes et contrôles restants

- Le mod ne contient pas de dossier de données décompressées ; les fichiers physiques restent regroupés dans l’archive `data.acd` (660 102 octets). L’importeur omet donc le marqueur `DriverEye`, ajouté par estimation dans `model.tscn`. L’orientation, l’emprise, les roues et le cockpit du GLB ont été inspectés; la position de vue et le rendu en jeu restent à confirmer.
- Aucun enregistrement audio n'est livré : tous les sons sont calculés.
- Valeurs affichées dans les caractéristiques UI du mod (non converties en physique) : 767 bhp, 549 Nm, 781 kg, 300 km/h et accélération annoncée d’environ 2,8 s.

## Paramètres physiques déclarés

| Catégorie | Valeur, unité et conversion | Provenance et statut |
|---|---|---|
| Masse | Minimum Road/Street de 1 785 lb, soit 809,662 kg hors pilote, lest d’équivalence, carburant et contenu de la gourde. Pilote de référence 80 kg et lest d’équivalence 3,915 kg pour atteindre 185 lb. Masse de départ de 921,24 kg au demi-plein. | Minima et équivalence réglementaires. Le manifeste regroupe la masse réglementaire en un composant. Le lest est fixe dans la configuration de référence. L’équivalence est exacte avec le pilote de 80 kg. [Règlement INDYCAR § 14.4](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=63) |
| Centre de masse et inertie | Caisse à X = −0,4068 m et Z = 0,307 m, pilote à Z = 0,33 m (allongé, bassin au ras du fond). La somme pondérée à 921,24 kg donne X ≈ −0,348 m, Z = 310 mm au-dessus du sol et 38,5 % de masse à l’avant ; seuil statique de retournement (demi-voie AR sur hauteur) 2,56 g. | Positions estimées : aucune hauteur absolue publiée, seul le relèvement de 27 mm dû à l’aeroscreen l’est ([Racer](https://racer.com/2020/06/06/insight-engineering-the-aeroscreen/)) ; ordre de grandeur d’une monoplace (0,28 à 0,32 m). Jusqu’au 12 décembre 2026, caisse à 0,45 m et pilote à 0,65 m (centre à 464 mm, au-dessus des GT3) : la voiture se retournait en appui à 1,7 g (replay du virage 6 de Long Beach, scénario « glisse avant de se retourner : replay du joueur »). Inertie de caisse estimée par boîte englobante du modèle 3D, mise à l’échelle de la masse réglementaire. Position de caisse calée sur rFactor 2 (15 décembre 2026) : environ 38 % de masse à l’avant au journal (régression des charges). Centre de masse, inerties et répartition réelle à confirmer. |
| Empattement, voies et collisions | 3,029 m, voies 1,676 m AV et 1,587 m AR, onze sphères de caisse (quatre roues, quatre pontons, nez, aileron arrière, coque) et six sondes de soubassement. | Empattement mesuré sur le modèle 3D et cohérent avec la plage de 2,985 à 3,086 m. Voies issues du modèle de jeu. Sondes estimées pour éviter le frottement prématuré des sphères sous l’appui. Les largeurs d’inspection entre extérieurs de jantes ne se reportent pas directement aux centres de roue. [Règlement § 14.6](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=64) · [Convention Honda Racing US](https://direct.hondaracing-us.honda.com/Series/Indycar) |
| Moteur | V6 biturbo 2,2 L, limite 12 000 tr/min, pression absolue maximale de plénum de 1,50 bar en mode Road de base. | Régime, cylindrée et pression tirés des références officielles. Courbe du mod réduite uniformément jusqu’à environ 520 kW (697 hp) à 11 500 tr/min, dans l’enveloppe indicative publiée par la série. Ralenti, seuils et délais du turbo estimés. La configuration représente le thermique en mode Road de base ; Push-to-Pass et hybride : section « Groupe motopropulseur ». [Honda Racing 2026](https://honda.racing/ja/indy-car-series/machines/car-specifications-26) · [Règlement moteur § 3.3](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/regulations/250210-indycar-engine-regulations-2024-2026.pdf?sfvrsn=2d76f397_13#page=6) |
| Transmission | Propulsion, séquentielle à crabots à six rapports commandée par palettes, marche arrière et différentiel arrière à disques et rampes. | Architecture officielle. Étagement, pont, marche arrière, rendement, phases de passage et paramètres de différentiel recalés sur le journal rFactor 2 (16 décembre 2026) : en virage établi, la roue AR intérieure pousse 0,11 à 0,14 de la poussée totale de plus que l'extérieure sous gaz, 0,55 du frein moteur au lever de pied ; d'où précharge 10 N·m, rampes 83,7° (blocage 0,11) et 63,4° (0,50). L'ancien blocage (0,60 sous gaz) faisait sous-virer : a_y max 1,70 → 1,75 g. La sixième de 1,21 est un réglage de simulation choisi au banc. [Xtrac P1011](https://www.xtrac.com/product/p1011-indycar-series-gearbox/) |
| Carburant | 18,5 gallons US, soit 70,03 L. Le manifeste utilise 55,324 kg de capacité et 27,662 kg au départ. | Volume officiel. Densité estimée à 0,790 kg/L pour le mélange Shell et consommation estimée à 400 g/kWh. [Fiche technique INDYCAR](https://www.indycar.com/Fan-Info/INDYCAR-101/Additional-Updates) · [Carburant Shell](https://www.indycar.com/news/2023/05/05-19-schwitzer) |
| Suspension et direction | Course 65 mm, masses non suspendues 22/26 kg par roue AV/AR, raideurs à la roue 195,8/216 kN/m, amortissement 7,2/8,0 kN·s/m et barres 24/18 kN/m. Direction 15:1 (540° de butée à butée, choix de pilotage du 15 décembre 2026 aligné sur rFactor 2, rapport mesuré dans le journal 15,0:1), carrossage avant −0,035 rad (−2,0°, haut des roues vers l’intérieur) et arrière −0,026 rad (−1,5°, `rearModel.staticCamberRadians`). | Réglages équivalents à la roue, estimés. Raideurs relevées de 35 % et amortissement de 60 % le 12 décembre 2026 pour porter l’appui recalé : sans cela l’avant descendait à 9,9 mm à 280 km/h, sous la carte aéro, et le pompage tombait sous ζ 0,15. Le troisième élément autorisé par le règlement, qui porte cet appui sur la voiture réelle, n’est pas représenté séparément. Carrossage arrière : ordre de grandeur des monoplaces à slicks, aucune donnée publiée. Aucun relevé de points d’ancrage, de rapports de levier ou de courbes d’amortisseurs. [Règlement §§ 14.9–14.10](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=75) |
| Mécanique de direction | Sans assistance. Vue du volant : inertie 0,0112 kg·m², frottement 0,12 N·m, amortissement 0,39 N·m·s/rad (`physics.steering.system`). | Estimations : valeurs vues du volant ramenées au rapport 15:1 à partir du journal rFactor 2 du 15 décembre 2026 (ancien frottement de 0,22 N·m avant le plan 134 obtenu par multiplication par 11,22/15, inertie et amortissement × (11,22/15)²) ; crémaillère sans assistance hydraulique, donc sans joints d'assistance, ancien `Lache50` 0,073 rad (cible 0,03, écart conservé : même zone morte de frottement). exposant de décroissance de la chasse 2 (avant 3 ; paramètre retiré au plan 123) sur les six composés : calé sur la bande de référence, provisoire, non sourcé (`R98` 90,9 %, `MzRatio` 0,526). Sources (plan 119, recherche web) : l'IndyCar n'a pas de direction assistée (indycar.com, « Inside INDYCAR Racing » ; Fox Sports 2024), ce qui confirme la ligne « sans assistance » ; aucune valeur publiée de rapport, d'inertie, de frottement ni de chasse (les réglages sont dans le manuel iRacing IR18, non consulté), le journal rFactor 2 du 15 décembre 2026 sert de référence de calage, et ces valeurs restent des estimations. Chasse statique géométrique de 6,45° sur les points du manifeste (voir Rotule supérieure avant), calée sur le comportement rFactor 2. Appliquées par le traitement du retour de force, sans effet sur le solveur. Sans elles, le volant lâché diverge à haute vitesse. |
| Freins | Carbone-carbone PFC. 3 410/2 790 N·m par roue AV/AR au μ nominal (somme inchangée, 55 % AV, réglage du journal rFactor 2), réglage cockpit de ±5 points. Disques 2,2/1,9 kg, 1 100 J/kg·K, μ 0,40 à 20 °C, 0,50 à 200 °C, 0,55 à 800 °C, 0,45 à 1 100 °C. | Matériau carbone-carbone et décélération de 3,5 à 4 g publiés par PFC ; couples dimensionnés pour environ 3,95 g à froid (banc B1). Masse, chaleur spécifique, surfaces et courbe μ(T) : ordres de grandeur des freins carbone de monoplace, aucune fiche PFC publique (diamètre de disque non publié). Seuils d’écran de température portés à 900/1 050 °C. L’ABS et l’antipatinage sont absents. [Règlement § 14.13](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=76) · [PFC, décélération IndyCar](https://www.motorsport.com/indycar/news/how-pfc-stepped-up-braking-performance-for-2018-indycar-976865/) · [Données de freinage PFC](https://pfcbrakes.com/indycar-data/) |
| Aérodynamique | Carte synthétique de traînée, d’appui et de balance AV selon les hauteurs de caisse. À 45/65 mm, SCx total 1,32 m², appui du kit 3,78 m² équivalents et balance AV 36,9 % à 200 km/h. Polaire en lacet (caisse et carte), pertes en roulis et au braquage, coefficients en l’air, traînée de refroidissement (`coolingDrag`). | Estimations pour un kit Road. Appui relevé de 22 % et traînée de 8 % le 12 décembre 2026 : environ 4 200 lb à 200 mph, déduit des quelque 6 500 lb des kits 2015-2017 en configuration maximale moins les 2 000 à 2 400 lb retirés par le kit universel de 2018. Polaires et pertes reprises des GT3, ajustées à une monoplace. La carte augmente l’appui à faible hauteur et avance la balance lorsque l’avant se rapproche du sol. Balance et surface équivalente recalées sur le journal rFactor 2 du 15 décembre 2026 (rFactor 2 : balance 37 %, SCz ≈ 3,9 à 4,1 m²). Les coefficients ne proviennent pas de la soufflerie. [Présentation du kit Dallara par INDYCAR](https://www.indycar.com/news/2017/06/06-06-dallara-universal-kit-supplier) · [Essai Road & Track, appui des kits](https://autos.yahoo.com/track-test-2018-dallara-dw-143000218.html) · [Appui retiré en 2018](https://www.motorsport.com/indycar/news/how-pfc-stepped-up-braking-performance-for-2018-indycar-976865/) |

### Montes Firestone Firehawk

Honda Racing publie des diamètres gonflés de 635–660,4 mm à l’avant et de 673,1–698,5 mm à l’arrière à 35 psi. Les rayons physiques de référence sont de 327,43 mm à l’avant et de 347,50 mm à l’arrière. L’avant est mesuré sur le modèle 3D et compris dans la plage publiée. L’arrière est une estimation située dans cette plage. Le solveur en déduit un rayon sous charge. Les jantes annoncées sont des 15 × 10 pouces AV et 15 × 14 AR. Les largeurs de section de 270 et 370 mm sont estimées. Les rayons du maillage restent propres au rendu. [Honda Racing 2026](https://honda.racing/ja/indy-car-series/machines/car-specifications-26)

| Monte | Paramètres distinctifs au manifeste |
|---|---|
| Primaire (`slick`, défaut) | Grip latéral AV/AR 1,58/1,62 et longitudinal 1,49/1,62 sur asphalte sec, fenêtre 65–100 °C, taux d’usure 0,002. |
| Alterné (`alternate`) | Grip latéral AV/AR 1,66/1,67 et longitudinal 1,55/1,69 sur asphalte sec, fenêtre 60–94 °C, taux d’usure 0,0032. |
| Pluie (`wet`) | Sculptures 3 mm et évacuation 0,45 mm, fenêtre 40–75 °C, taux d’usure 0,005, sensibilité à la charge 0,14 (0,15 avant le 12 décembre 2026 : avec l’appui recalé, le rapport de pic au primaire sortait de la tolérance du grip déclaré). Profil mouillé plus adhérent que le slick et profil sec moins adhérent. |

Communs aux trois montes (12 décembre 2026, estimations reprises de la 992 GT3 R faute de données Firestone) : thermique à trois nœuds (bande, carcasse, gaz ; capacités de bande 650/820 J/°C AV/AR, pression à froid 1,40 bar), méplats (4,5 mm/MJ, 3 mm au plus), carrossage (poussée 0,3 rad⁻¹, optimum 0,04 rad) et adhérence hors piste. Au calage du 15 décembre 2026 : grip latéral +8 % sur les trois composés, AV et AR (remplacé pour les deux montes sèches par le recalage du pneu ci-dessous) ; dérive au pic de 4,5° (slick, alterné) et 5,5° (pluie) ; effort latéral à 90 % du plateau vers 2,5°, 99 % vers 4,5°, sans chute jusqu'à 8° dans rFactor 2. Sur le banc de cercle R160, qui maintient le virage une minute, le pneu avant extérieur atteint 145 °C et la voiture sort du rayon vers 193 km/h ; la 992 GT3 R fait de même vers 183 km/h. C’est une limite du banc, les cibles D1 et D2 restant dans leur bande.

Firestone confirme les trois usages et adapte ses spécifications à chaque épreuve. Les valeurs numériques de gomme, les courbes de glissement, la chasse, la relaxation, la rigidité, la masse, l’inertie, la pression, la thermique et l’usure sont des estimations de simulation. La pression de référence de 1,65 bar sert au modèle. Les 35 psi de la fiche sont la condition de mesure des diamètres. [Technologie INDYCAR](https://www.indycar.com/Fan-Info/INDYCAR-101/Technology) · [Firestone Racing](https://www.firestonetire.com/firestone-racing/indycar-experience/)

### Bancs headless

- `--calibrate indycar_2026_road` (12 décembre 2026), pneus primaires et demi-plein. Masse 921 kg, 0–100 km/h en 5,07 s, 100–200 km/h en 3,63 s et pointe de 284,3 km/h sur sol plat. Freinage 200–0 km/h en 89,9 m (meilleure pédale constante, 60 %). À 200 km/h, SCx 1,33 m², appui équivalent à 3,91 m² et balance AV 44,6 %. Cibles (tests `parc : IndyCar` du palier `reference`) : P2 284,3 km/h, D1 1,58 g, D2 2,00 g, D6 0,35 °/g, D7 0,43 °/g dans leur bande ; D5 94,4 m hors de [65 ; 85] m. Les bancs freinent sans ABS à pédale constante ou à fond : la pédale qui ne bloque pas sans appui à basse vitesse laisse l’appui inutilisé à haute vitesse. D5 suppose un pilote qui module la pédale ; elle ne se corrigera que par un banc de freinage modulé, aucune donnée du manifeste n’y suffit.
- Avec `CAL_BALANCE=1`, tous les points de virage testés sont tenus. À 195 km/h sur R160, 1,87 g et dérives AV/AR de 4,1°/2,6°.
- Le scénario « véhicule IndyCar : banc des trois montes Firestone » mesure un gain latéral de l’alterné d’environ 5 % au sec sur les deux essieux et vérifie son taux d’usure supérieur. Il mesure aussi le gain du pneu pluie sur asphalte mouillé et au freinage au seuil à 150 km/h sous 0,5 mm d’eau, avec 1,51 g pour le pluie contre 0,93 g pour le primaire.
- Ces mesures valident le comportement simulé. Le coefficient de roulement équivalent ajusté en roue libre ressort à −0,0014 et reste inexploitable pour valider la résistance au roulement. Il faut une référence de télémétrie comparable pour valider les performances réelles, notamment le départ arrêté, l’aéro et le grip absolu.

## Intégration visuelle et audio

- `model.tscn` référence `assets/model.glb` (images incorporées) avec les options d’import `gltf/embedded_image_handling=3`, comme les packages GLB existants. La scène normalise l’emprise mesurée `2,044815 × 1,173363 × 5,232371 m`, attache quatre groupes de roues distincts et anime le volant par le pivot `SteeringWheel`.
- L’import Godot 4.7.2 et un contrôle headless isolé du package passent : 13/13/14/14 maillages sous les pivots de roues, chemins du volant, de l’écran, des cinq LED et des marqueurs de vue résolus. Le normaliseur n’émet pas d’avertissement de proportions dans ce contrôle.
- `DriverEye` `[0; 0,91; -0,17] m` et `HoodCamera` `[0; 0,74; -1,52] m` sont des positions estimées à confirmer en jeu. Le volant utilise une inclinaison de colonne de 10° estimée. Le groupe de cockpit basse résolution est exclu de l’import pour éviter son double rendu.
- L’écran est décrit dans `dashboardDisplay` (pages `race`, `tyres`, `timing`, reprises de l’ancien gabarit codé `generic`). Son chemin est `SteeringWheel/STEER_HR/Object1007/DISPLAY_mesh`. Les cinq LED de régime s’allument à 9 000, 9 500, 10 000, 11 000 et 11 500 tr/min, puis clignotent au limiteur.
- La déformation des pneus n’est pas déclarée. Les quatre nœuds `TIRE_*_mesh` sont séparés du moyeu et portent deux surfaces `StandardMaterial3D` opaques. La mesure des sommets donne des rayons extérieurs de 0,328 m à l’avant et 0,357 m à l’arrière, mais une largeur visuelle arrière de 0,418 m, au-dessus de la plage de vérification du client (0,20–0,40 m). Le seuil reste inchangé et la fonction reste désactivée.
- Le maillage `L_MIRROR` du mod réunit les deux boîtiers : `tools/content/assetto_corsa/split_mirror_glass.py <model.glb> L_MIRROR` isole leurs faces arrière en `1Parts/MirrorGlassLeft` et `MirrorGlassRight`, déclarés dans `visual.nodes.sideMirrors` (à relancer après une réimportation). Essuie-glace, feux et échappement restent désactivés car aucun nœud exploitable n’a été identifié. Aucun audio de vitre n’est ajouté.
- Audio : tous les sons sont calculés ([couche audio](../../../src/RacingGame.Audio/README.md#voiture-synthétisée)).
- `--check-vehicle indycar_2026_road`, le schéma et les tests de véhicule IndyCar, et de contrat des véhicules (colonne `test` de `docs/plans/archives/127-refonte-tests-references/inventaire-restes.tsv`) passent. La preview principale Godot ne démarre pas : le build client échoue sur `RacingGameRoot.cs(424)` (argument `hud` nullable) et `Gameplay/PhotoModeView.cs(69)` (API `Directory` interdite par l’analyseur). Le contrôle isolé de `model.tscn` passe malgré l’erreur de certificat système Godot.

## Revue d’intégration

- `tools/unreal/prepare.ps1` passe avec Unreal Engine 5.8 après désactivation temporaire de l’audit de vulnérabilité NuGet, dont l’accès réseau échouait. Hôte natif publié (58 exports), cible Unreal `RacingGameEditor` compilée, matériaux construits, puis 4 voitures et 4 circuits importés ; IndyCar figure dans la passe Daytona. Les imports de circuits signalent 0 erreur et respectivement 699, 1 327, 99 et 76 avertissements d’éditeur, notamment des noms d’assets renommés et deux appels Python dépréciés. La vérification finale des empreintes rapporte les 4 voitures et 4 spéciales prêtes.
- Revue du package : ID unique `indycar_2026_road`, GLB autonomisé sous `assets/`, dimensions et chemins de roues cohérents avec la fiche. Le test Godot isolé confirme 4 pivots garnis (13, 13, 14 et 14 maillages) et résout les chemins du volant, de l’écran, des LED et des marqueurs. La preview complète de l’application reste indisponible pour les deux erreurs de build client citées ci-dessus. Vérifications en jeu restantes : position de l’œil, UV écran/LED, animation des roues, son réel et éclairage.

## Clôture documentaire

- Redistribution : l’utilisateur a confirmé le 10 décembre 2026 disposer de l’autorisation pour le modèle, les textures et l’audio redistribués dans ce package.
- Résultats finaux déjà obtenus avant la mise à jour de `origin/main` : le contrôle des plans a relevé 0 erreur et un avertissement préexistant; la suite headless a exécuté 597 contrôles et terminé avec 33 échecs. Plusieurs contrôles de catalogue, de scène, d’empreintes et d’essuie-glaces ne couvrent pas encore le nouveau package. `verify-quick.ps1 -Client all` s’est arrêté au build Godot sur `RacingGameRoot.cs(425)` (nullable `hud`) et `Gameplay/PhotoModeView.cs(69)` (API `Directory` interdite). Après intégration des commits récents de `origin/main`, `verify-quick` rapporte encore ces deux erreurs; à la demande de l’utilisateur, aucune nouvelle validation n’a été exécutée et la relance headless a été interrompue.
- Essai en jeu à demander : depuis le menu, sélectionner l’IndyCar et un circuit routier; vérifier démarrage et comportement, braquage et rotation des quatre roues, cockpit et vues, écran et cinq LED, rapports et aides, puis son réel. La position de l’œil, les UV, l’éclairage et l’absence de miroir droit restent à observer; cet essai n’a pas été effectué.

## Mode nouveau

Le manifeste porte le bloc `physicsModel` (révision 1, producteur `tables`) et `kinematics` sur les deux essieux (pushrod à basculeur). Manifeste d'origine (sans bloc), pour le A/B et le retour arrière : manifeste d'origine retiré (variants/indycar_2026_road.historique.json) (ses 20 empreintes restent dans `fingerprints/solver-m1.json`, celles du mode nouveau dans `fingerprints/solver-m1.json`). Retour arrière : recopier cette variante sur `vehicle.json` ; une grille mixte relit alors la voiture en historique à la composition suivante.

| Donnée | Valeur et source | Incertitude | Confiance |
| --- | --- | --- | --- |
| Triangles, rotules, biellette de direction, pushrod (extrémité roue et extrémité basculeur) | Sommets extrêmes des maillages de suspension du GLB livré (`SUSP_*`), convertis dans le repère du manifeste (origine au milieu de l'empattement, hauteurs du moyeu ramenées au rayon sous charge AV 0,318 m et AR 0,338 m) | ±10 mm par coordonnée (hypothèse de la décision), ±25 mm sur l'abscisse de la rotule supérieure avant | `estimate` |
| Rotule supérieure avant | Abscisse avancée de 22 mm (1,4771 → 1,4991 m). La pente projetée en XZ vaut (1,5225 − 1,4991) / (0,3758 − 0,1688), soit 6,45° avant débattement. Dans rFactor 2, le bras de levier équivalent au sol vaut environ 55 mm à faible dérive et 25 mm à la limite (chasse pneumatique d'environ 30 mm qui s'épuise vers 3°). L'ancienne valeur (16°, 59 mm) répondait à un poids de 28 N·m à 1 g que rFactor 2 contredit : 12,6 à 13 N·m établis entre 1 et 1,75 g. Le scénario « direction IndyCar » exige désormais 9 à 17 N·m à 1 g (mesuré 10,4 N·m). Le pivot (0,15 rad) est inchangé. Aucune source publiée de chasse ; la valeur reste dans la tolérance de ±25 mm en X | ±25 mm en X, ±12 mm en Y | `estimate` |
| Biellette de direction avant, point intérieur | Hauteur relevée +12 mm pour annuler le pincement parasite en débattement (0,000° à ±30 mm) | ±15 mm | `estimate` |
| Axe, pivot et ressort du basculeur | Non visibles dans le modèle : axe longitudinal, bras de tringle 70 mm AV / 75 mm AR, bras de ressort 100/103 mm, choisis pour un rapport de levier d'environ 0,58 | ±40 mm ; rapport de levier ±0,1 | `estimate` |
| Ressort, amortisseur, barre | Raideurs à la roue du manifeste d'origine (195,8/216 kN/m, 7 200/8 000 N·s/m, 24/18 kN/m depuis le 12 décembre 2026) converties au combiné par le rapport de levier (÷ 0,585² AV, ÷ 0,578² AR) : 572/646,5 kN/m, 21 040/23 950 N·s/m, barre 46,7/42,7 kN/m. Rapports mesurés : 0,585/0,578 (ressort), 0,717/0,649 (barre) | ±15 % | `estimate` |
| Amortisseurs à quatre pentes, butées, troisième ressort | Méthode (estimations, aucune courbe d'amortisseur ni butée publiée ; à mesurer sur banc ou télémétrie) : masse suspendue par roue = masse × répartition / 2 − masse non suspendue ; raideur de roulement `k_r = k_roue · k_pneu / (k_roue + k_pneu)` avec `k_roue = k_combiné · rapport²` ; taux d'amortissement de caisse `ζ = c_roue / (2 √(k_r · m_s))`, `c_roue = c_combiné · rapport²`. Avant : `m_s` 155,3 kg, `k_roue` 195,8 kN/m, `k_r` 104,7 kN/m (4,13 Hz), `ζ` linéaire d'origine 0,89. Arrière : 257,3 kg, 216,0 kN/m, 118,0 kN/m (3,41 Hz), 0,73. Loi au combiné (N·s/m, genou 0,05 m/s, compression rapide 40 % de la lente, détente ×1,4, détente rapide 45 % de la détente) : AV 17 530 / 7 010 / 24 540 / 11 040 ; AR 19 960 / 7 980 / 27 940 / 12 570. La pente lente de compression vaut 1/1,2 de l'ancienne valeur linéaire (21 040 / 23 950) : l'énergie dissipée par cycle à 0,05 m/s est donc exactement celle d'avant (le journal rFactor 2 n'a servi qu'au calage de la raideur et de l'appui, pas à une courbe d'amortisseur ; la conserver à ce point limite le risque), puis 0,81 à 0,075 m/s et 0,71 à 0,10 m/s. `ζ` compression / détente : AV 0,74 / 1,04, AR 0,61 / 0,85. Butée de compression : engagement 0,90 de la course du combiné, exposant 3, 16 500 N AV / 21 500 N AR à pleine course (environ 2,5 fois la charge quasi statique maximale au combiné, 15 230 / 18 240 N, moins le ressort à pleine course, 21 750 / 24 290 N). Compression statique 7,8 mm AV (12 % de 65 mm) et 11,7 mm AR (18 %) ; compression maximale mesurée 45,5 mm AV (70 %, freinage depuis 280 km/h) et estimée 48,8 mm AR (75 %, ride height du scénario d'assiette à 280 km/h), sous l'engagement à 58,5 mm. Troisième ressort : non activé. Raideurs de pompage et de roulis conservées, la matrice de raideur d'un essieu symétrique (deux degrés : pompage et roulis) ne change pas, et avec elle ni la hauteur de caisse ni l'appui ; le bénéfice linéaire est nul. La clé `heaveSpring` reste disponible pour les réglages. | ±25 % (amortisseurs), ±30 % (butées) | `estimate` |
| Carrossage statique | −0,035 rad AV (repris du manifeste d'origine, porté par l'axe de roue), 0 AR (aucune donnée) | — | `estimate` |
| Crémaillère | 0,005786 m/rad de volant, butée 0,0272 m (rapport 15:1 ; 14,99:1 mesuré au point milieu du journal rFactor 2 ; braquage maximal des roues 0,3142 rad, soit 18°) | ±20 % | `estimate` |
| Pneu (`physicsModel`) | `k_z0` 225/260 kN/m, `c_z` 900/1 000 N·s/m et masses 22/26 kg du manifeste ; `c_py` 8,76/9,6 MN/m² et `c_px` 5,6/6,1 MN/m² tirés de `C_α/Fz` = 37,4 rad⁻¹ (pic à 8° avant calage sur rFactor 2, non recalculé ; μ 1,75) et `C_κ/Fz` = 32,6 (pic de glissement 0,15, μ 1,63) à la charge nominale ; carcasse `c_y` 304/337 kN/m et `c_x` 489/528 kN/m par `σ` du manifeste (0,24/0,27 m et 0,13/0,15 m) ; `c_ψ` 350 N·m/rad ; freins hors-bord | ±25 % (brosses), ±30 % (carcasse), ±50 % (`c_ψ`) | `estimate` |

Modifications du manifeste : le bloc `steering.front` (chasse, pivot, fuite, carrossage, pincement, Ackermann 0,8) est retiré, les tables le remplacent (règle de validité du bloc `kinematics` avant). Géométrie obtenue : chasse 5,4°, pivot 8,60°, fuite 66 mm (manifeste d'origine 15 mm, estimation non sourcée), chasse mécanique d'environ 25 mm ; pincement −0,20° à −30 mm de course ; centre de roulis 62 mm AV, 65 mm AR (±30 mm de course : 46 à 78 mm AV, 48 à 84 mm AR) ; carrossage −1,79° à −2,23° AV sur ±30 mm.

Correction de code liée : `VehicleSpecs.EstimateStaticRideHeight` (affaissement statique, utilisé par le point d'application de l'aéro et le placement initial) lisait le ressort du combiné comme une raideur à la roue ; avec un rapport de levier de 0,58 la hauteur aéro calculée était 9 mm trop basse. En mode nouveau, elle utilise désormais la raideur à la roue (`k` × rapport de levier² au repos) ; le mode historique est inchangé.

Carrossage (plan 120, prompt 08) : le carrossage agit désormais en mode `physicsModel` (changement de comportement voulu, clés migrées de `tires.*Model`). `camberThrustPerRad` 0,3 rad⁻¹, `camberOptimumRad` 0,04 rad, `camberCurvaturePerRad2` 5 rad⁻², identiques à l'avant et à l'arrière : valeurs du manifeste d'origine (estimation, pas de donnée Firestone), jusqu'ici lues par l'ancien mode seul. Courbe μ(γ) = μ (1 − k (γ − γopt)²) : −1,25 % de μ à γ = 0 par rapport à l'ancien facteur 1 + k γ² (maximum 1 à l'optimum).

### Contrôles (tests `parc : IndyCar`, mode nouveau contre manifeste d'origine)

- Trains : raideur, amortissement et barre à la roue égaux à ceux du manifeste d'origine (écart < 0,2 %), pincement ≤ 0,26° sur −30 mm, centre de roulis dans [20 ; 150] mm, chasse 0,094 rad, pivot du manifeste d'origine.
- Assiette (accélération pleine charge jusqu'à 282 km/h, puis freinage à fond) : repos AV/AR 44,4/65,4 mm (origine 44,5/65,5), 200 km/h 34,5/43,3 (34,4/44,2), 250 km/h 24,1/34,6 (22,6/36,0), 280 km/h 16,8/28,3 (16,5/28,8) ; toutes dans la carte aéro (AV 15 à 85 mm, AR 25 à 105 mm). Talonnage : au freinage à fond depuis 280 km/h le plancher touche le sol (−9,3 mm, −9,5 mm en historique, plongée sous l'appui), compression maximale 45,5 mm sur 65 mm (butée non atteinte).
- Pompage : 3,41 Hz, ζ 0,16 (origine 3,40 Hz, ζ 0,18 ; loi à la roue avec pneus en série 3,21 Hz).
- Montes : pic latéral à R 100 m primaire 2,02 g, alterné 2,14 g, pluie 1,62 g (origine 2,01/2,13/1,63) ; rapports au primaire 1,061 et 0,801 (grip de manifeste 1,051 et 0,840).
- Coût : 8,5 µs/pas à 1 000 Hz contre 7,4 pour le manifeste d'origine (banc de l'empreinte, un processus).
- Cibles (`targets/indycar_2026_road.json`, toutes `estimate`) : pointe 286,9 km/h, D1 1,57 g, D6 0,49 °/g, D7 0,89 °/g dans leur bande ; **D2** 1,83 g (bande 1,9 à 2,8 g) et **D5** 101,2 m (bande 65 à 85 m) hors bande, identiques à l'historique (1,82 g, 101,4 m). Issue : écarts rattachés à leur cible, hérités du manifeste d'origine (appui équivalent et couples de frein estimés), à traiter par la revue du parc (prompt 09) ; aucune cible n'a été alignée sur la mesure.

Reste à faire : essai en jeu à Road Atlanta (assiette sous charge et sur relief, vibreurs, freinage à fond, adversaires à 550 Hz) ; la bascule n'est confirmée qu'après cet essai.
## Sillage

- `aeroMap.wakeSensitivityFront` 1,6, `wakeSensitivityRear` 1,3 ; `VirtualOriginFactor` 4 (défaut, une seule fois pour les monoplaces : le rapport perte à 20 m / perte à 10 m, 0,78, tombe dans celui des chiffres FIA, 0,74 à 0,80).
- Mesuré à 250 km/h en suivant une voiture identique à 10 et 20 m (nez-queue) : perte d'appui totale 42,0 % et 32,9 %, gain de traînée 26,8 % et 20,6 % (S·Cx 1,270 m²).
- Source : FIA, voitures F1 2019-2021 : 35 % de perte à 20 m, 44 à 47 % à 10 m (Racecar Engineering ; Red Bull « Bull's guide to 2022 aerodynamics » ; The Race), transposées au kit IndyCar conventionnel. Incertitude : ± 5 points ; les sources divergent sur 44 ou 47 % à 10 m ; transposition F1 vers IndyCar non vérifiée ; `estimate`.


## Groupe motopropulseur

Sources : S1 à S12 (liste sources.md supprimée du dépôt, historique git : 0a6d8488). Aucune mesure exécutée au prompt 10 : les paramètres sont à leur valeur sourcée ou estimée, non ajustés sur une voiture complète. Essais d'identification G1 à G6, H, B1 à B3 à lancer par `./tools/test.ps1 -Palier unit -Only PowertrainBench`.

| Paramètre | Valeur | Source | Incertitude / statut |
|---|---|---|---|
| Cylindrée, course | 2,2 L ; course 51,9 mm (alésage max 95 mm) | S3, S5, calcul | ± 2 mm ; estimation |
| Frottements A, C, D, PMEP | A 0,6 bar ; C 0,04 bar/(m/s) ; D 0,0025 bar/(m/s)² ; PMEP 0,6 bar (FMEP ≈ 2,5 bar à 12 000 tr/min) | S1, S2 ; les coefficients de forme Chen-Flynn sont convertis à la forme A + C·v + D·v² du schéma par ordre de grandeur, G2 non exécuté | A ± 0,2 ; D ± 0,04 ; estimation |
| Inertie moteur | 0,08 kg·m² (défaut précédent 0,42) | littérature par architecture | plage 0,05 à 0,10 ; estimation |
| Wastegate, courbe de compresseur | 1,50 bar absolu ; 1,0 bar à 2 600 tr/min, 1,7 bar de 6 000 à 12 000 | fiche IndyCar (S5, pression non retrouvée en ligne) ; courbe : presse technique | pression ± 0,05 ; courbe estimation (± 500 tr/min) |
| Push-to-pass | +0,15 bar (1,65 bar absolu ; +0,08 avant le 25 décembre 2026), quota 200 s, 20 s par poussée, délai 0 s | fiche technique INDYCAR (1 650 mbar), lue par résultat de recherche, page non ouverte ; S3, S6, S7 | quota 150 à 200 s selon l'épreuve |
| Hybride | 45 kW en déploiement (45 N·m), 50 kW en récupération, 220 kJ utiles, relance du moteur calé, rendements 0,92, récupération pédale 0,3 (avant le 25 décembre 2026 : 60 kW, 120 N·m, 100 kW, 750 kJ, sans relance) | [Honda HI22TT 2026](https://honda.racing/indy-car-series/machines/hi22tt-series-26) : 60 ch, 45 N·m, charge et décharge en 4,5 s environ, relance après calage | énergie déduite de 45 kW pendant 4,5 s ; récupération et rendements estimés ; limite d'énergie par tour, propre à chaque circuit, non modélisée |
| Rapports, pont, rendement | inchangés (2,8 à 1,21 ; 4,0 ; 0,92) | S5, Xtrac P1011 | rendement dans la plage 0,90 à 0,94 ; rapports estimés |
| Couple de frein | 3 410 / 2 790 N·m (15 décembre 2026, somme inchangée) | décélération de 3,5 à 4 g publiée par PFC ; catalogue d'étrier non retrouvé | ± 20 % ; estimation |
| Frein thermique | carbone-carbone PFC, 2,2 / 1,9 kg, c 1 100 J/kg·K, surface 0,11 / 0,095 m², h0 20, 8·v^0,8, ε 0,85, f 0,9 ; μ 0,40 à 20 °C, 0,50 à 200 °C, 0,55 à 800 °C, 0,45 à 1 100 °C, μ nominal 0,52 | S5 § 14.13, S12, PFC | matériau tranché (carbone) ; masses et μ(T) estimés |

### Son du moteur (25 décembre 2026)

- **Allumages** : 0, 90, 240, 330, 480 et 570°, soit 90 puis 150° d'écart, bancs alternés, dans la physique (`engine.cylinders.firingAnglesDeg`) comme dans le son (`audio.pipeEngine.firing`). V à 90° pour les deux motoristes ([Chevrolet](https://en.wikipedia.org/wiki/Chevrolet_Indy_V6), [Honda](https://en.wikipedia.org/wiki/Honda_Indy_V6)). Le vilebrequin à trois manetons à 120° est une déduction, non confirmée par le règlement (illisible en ligne) : avec lui, chaque banc allume tous les 240° et les deux bancs sont décalés de 90°. Avant : allumages réguliers à 120°, impossibles sans manetons décalés.
- **Sifflement du turbo** (`whinePitch` 0,37 au lieu de 1,2) : environ 1 260 Hz à 1,5 bar, la fréquence de rotation calculée pour la roue de 71 mm de l'EFR7163 (rapport de pression 1,5, rendement 0,75, coefficient de travail 0,65, soit 275 m/s en bout de pale et environ 74 000 tr/min). Estimation à ± 15 %. Avant : environ 4 080 Hz.
- **Sifflement de la machine électrique** : il suit le couple calculé de l'hybride, au déploiement comme à la récupération, et se tait sinon.
- **Vent** (`carSynth.wind`) : 0,4 au lieu de 0,8, baissé à l'écoute à la demande de l'utilisateur.
- **Roulement des pneus** (`carSynth.tireRoll`) : 0,5, soit 6 dB sous le niveau calculé, à la demande de l'utilisateur.
- Longueurs des tubes, niveaux et prise de son : estimés, non mesurés sur la voiture.

Reste à faire : essais G1 à H, B1 à B3 et contrôles de voiture complète ; régénération de l'empreinte `solver-m1.json` de l'IndyCar ; essai en jeu à Road Atlanta (sortie de virage avec et sans push-to-pass et déploiement, freinage avec récupération, quota et charge au HUD). Écarts de contrôle à consigner ici après exécution.

## Données complétées (12 décembre 2026)

Données publiques uniquement. Toutes les valeurs ci-dessous sont des estimations (`estimate`), sauf la vitesse dans les stands.

| Bloc | Valeur | Source et statut |
|---|---|---|
| `pitLimiter` | 72,4 km/h, bande de 2 m/s, relâche 0,6 s | 45 mph sur les circuits routiers et urbains depuis 2020 (35 mph à Toronto, 60 mph sur ovale) : [INDYCAR, vitesses dans les stands 2020](https://www.indycar.com/news/2020/02/02-07-indycar-rule-changes-2020). Bande et relâche reprises des GT. |
| `engineThermal` | thermostat 90 °C, alarmes eau 118 °C et huile 145 °C | Ordres de grandeur d'un V6 de course, aucune donnée Honda ou Chevrolet publiée. |
| `cockpit.engineMaps` | COURSE (1 ; 1), ECO 1 (couple 0,97 ; débit 0,94), ECO 2 (0,93 ; 0,88) | Cartographies de mélange décrites qualitativement par la série ; écarts estimés. |
| `damage` | Zones dérivées de la GT3 R (forces de plateau réduites d'environ 25 % pour 921 kg), aileron avant détaché à 3 000 J (−55 % d'appui AV), aileron arrière à 5 000 J (−40 % AR), radiateur dans le ponton gauche, surrégime dès 12 400 tr/min, casse à 13 500 tr/min | Structure de monoplace (atténuateurs AV et AR, protections latérales). Le schéma ne prend qu'une zone de radiateur : le gauche est retenu, sans donnée pour trancher. |
| `engine.limiter`, `engine.dynamics`, `engine.cylinders` | coupure 11 900 à 12 000 tr/min, reprise 11 850 ; calage 800 tr/min, régulation du ralenti 60 N·m ; V6 à 90° allumant à 90/150° (voir « Son du moteur »), taux de compression 12, écart entre cylindres 0,02, variabilité 0,08 au ralenti et 0,015 à pleine charge | Limite de 12 000 tr/min du règlement moteur ; le reste estimé. Le frein moteur de `dynamics` n'est pas déclaré, car le bloc `engine.friction` le remplace. |
| `gearbox.inputInertiaKgM2` | 0,03 kg·m² | Estimation pour la Xtrac P1011. Embrayage laissé tel que réglé auparavant (capacité, perte d'efficacité à chaud). |
| `gearbox.driveshafts` | 16 500 N·m/rad, 11 N·m·s/rad, jeu total de 2°, vus aux roues | Estimation : deux demi-arbres d’acier, joints et boîte en série ; amortissement d’environ 1 à 2 % du critique (acier). |
| `fuel` | seuil bas 5 L, débit au ralenti 0,5 g/s | Estimation. |
| Direction, assistance, sondes | vitesse de braquage 2,6 rad/s, assistance numérique à 22 m/s², raideur de torsion à l'arrêt 180 N·m/rad, frottement des sondes de plancher 0,35 | Reprises des GT, ajustées à la monoplace. |
| `upshift` | indicateur actif | — |

Report dans manifeste d'origine retiré (variants/indycar_2026_road.historique.json) : carte aéro, couples de frein, raideurs et amortissements à la roue, modèles de pneu et sensibilité de la monte pluie, afin que les comparaisons nouveau/origine portent sur le seul changement de modèle.

Reste à faire :
- régénérer l'empreinte `solver-m1.json` : la régénération est refusée tant que `PhysicsModelRevision.Current` n'a pas été incrémenté ;
- un banc de freinage modulé pour D5 ;
- l'essai en jeu (freinage à froid et à chaud, limiteur de stand, cartographies, dégâts).

Visuel non traité : caméra de capot, éclairage d'habitacle, matériaux, feu de pluie arrière, déformation des pneus (bloquée par la largeur visuelle de 0,418 m).

## Frottement et recentrage de la direction

Frottement sec estimé de 0,12 N·m contre 0,22 auparavant. Cet essai réduit la résistance près du centre en conservant inertie et amortissement. Au banc à 1 000 Hz, angle résiduel à 50 km/h de 0,18421 à 0,095062 rad et à 150 km/h de 0,010927 à 0,001324 rad. R98 inchangé à 92,715 %. La cible interne de 0,03 rad à 50 km/h reste dépassée. Le banc utilise un poids de 0,19 contre 0,46 dans le cockpit. Contrôler ce dernier au volant avant de réduire davantage le frottement.

## Comparaison de la chasse et de la balance aérodynamique

Le banc [FfbIndyTests.CompareCasterAndBalance](../../../tests/RacingGame.Reference.Tests/Lents/FfbIndyTests.cs) utilise 20 L et les alternés. Un passage déterministe par variante sur asphalte sec à 1 000 Hz. Les essais en ligne droite et les rampes de braquage démarrent sur pneus préchauffés. Pour L8 et L9, le banc distinct `HandlingBench.TorqueAtLimit` part sans couvertures à 20 °C et augmente la consigne de vitesse de 0,1 m/s² sur un cercle de 80 m. Le braquage progresse à 0,55 puis 0,28 rad/s dans deux essais distincts. La médiane de |couple de colonne| / |force latérale avant| en mm est mesurée entre 1,8 et 2,2° de dérive moyenne. Les plages visées par le journal sont 2,0 à 2,6 mm sous 4 kN et 3,1 à 3,2 mm entre 5 et 6,5 kN.

| Variante | Charge basse, N / mm (échantillons) | Charge haute, N / mm (échantillons) | Charge AV à 228 km/h, N | Hauteur AV, mm | L8 / L9 |
|---|---|---|---|---|---|
| Initiale, rotule X 1,5021 m | 3803 / 2,414 (308) | 5530 / 2,631 (230) | 6356 | 36,45 | 0,888 / 0,859 |
| Rotule reculée de 3 mm | 3802 / 2,496 (318) | 5529 / 2,705 (237) | 6356 | 36,45 | 0,888 / 0,878 |
| Initiale avec balance avant +2 points | 3824 / 2,414 (307) | 5659 / 2,635 (214) | 6561 | 35,52 | 0,880 / 0,858 |

La rotule reculée réduit le déficit à forte charge de 16,5 à 14,1 % par rapport au milieu de bande de 3,15 mm, à 52,15 et 52,14 m/s. La faible charge reste dans sa bande à 22,08 m/s. La balance modifiée coûte 0,93 mm de garde au sol sans gain comparable sur le bras de levier. La carte reste inchangée. À 228 km/h en accélération, la charge est encore inférieure aux 7,2 kN du relevé. L8 et L9 viennent du banc de limite avec lissage de 0,5 s.

Le 70–130 km/h à plein gaz avec passage en deuxième donne 1,197 g avant et après le déplacement de la rotule, au-dessus des médianes de 1,02 à 1,14 g du journal. Le freinage à 50 % sur 0,5 s dès 228 km/h donne 1,958 g dans les deux cas. Avec la balance avancée, les valeurs sont 1,195 et 1,959 g. Aucun gain du processeur FFB ne participe à ce calage. Le compromis est un allègement moins net à chaud sur 24 m. R98 passe de 92,859 à 94,546 %. Sur le banc texture, R98 vaut 94,503 % et les lâchers à 50 et 150 km/h donnent 0,096937 et 0,0016019 rad. Comparer à la jante en ouvrant la direction.

Au [banc de restitution](../../../docs/force-feedback.md#restitution-physique-aux-poids-de-direction-des-voitures), le poids de direction de 0,46 donne un angle résiduel de 0,03651 rad à 50 km/h. L’essai à la jante reste à faire à effort établi égal. Vérifier que la hausse de l’effort en courbe rapide laisse sentir la limite du train avant et la reprise au débraquage.

Le rapport strict standard, distinct du comparatif sur alternés, donne L8 0,9292 et L9 0,8903, F1 9,951 N·m et F2 12,85 N·m. Cinq écarts indicatifs sur 27 bandes mesurées, dont D5 à 125,4 m. Trois bandes sans mesure.

## Calage sur rFactor 2 (15 décembre 2026)

Référence : journal de l'IR18 à Long Beach, enregistré par `tools/rf2/rf2_journal.py` (pneus alternés, 20 L d'essence, volant 540°). Les paramètres issus de ce journal (direction, rotule, masses, freins, aéro, pneus) sont décrits dans les tableaux ci-dessus ; ce sont des estimations.

Banc de limite : l'IndyCar y entre (classe `indycar`). Les bandes L1-L12 et F1-F3 se trouvent dans `targets/indycar_2026_road.json`, tirées du journal (confiance `estimate`).

### Recalage du pneu sur le journal

Le journal donne le plateau d'adhérence de l'IR18 selon la charge (gommes alternées, médianes) : latéral avant 1,56 à 1 950 N, arrière 1,58 à 2 430 N, traction arrière 1,61, avec une sensibilité à la charge de 0,06 à 0,09. Le plateau ne chute pas : Fx/Fz arrière vaut 1,60 de κ 0,05 à 0,30, Fy/Fz avant reste plat de 4,5 à 9° de dérive.

Le pneu d'origine laissait le frottement de glisse par défaut de la brosse (0,7 en latéral, 0,8 au patinage) et atteignait son pic longitudinal vers κ 0,13. L'arrière patinait donc à fond (κ 0,37, μ 1,26) et l'accélération restait à 0,92-1,00 g entre 70 et 130 km/h.

Manifeste recalé, montes sèches : frottement de glisse latéral 0,95 (vitesse de référence 8 m/s), au patinage 0,95, au blocage 0,93, glissement de pic 0,06, sensibilité à la charge 0,08, raideur longitudinale de brosse 13,8/15,0 MN/m² AV/AR (×2,46), grip ramené au plateau du journal (tableau ci-dessus). Le pneu pluie est inchangé.

Mesures après recalage :

| Mesure | Avant | Après | rFactor 2 |
|---|---|---|---|
| Accélération 70-130 km/h, alterné chaud | 1,00 g | 1,25 g | 1,02 à 1,14 g (médianes) |
| Dérive AR à 72 % de gaz en 1re, 1,29 g, 107 km/h | 2,0 à 2,6° | 1,9 à 2,4° | 1,7° médiane, 3,1° au 95e centile |
| Dérive AR à fond, même virage, primaire froid | 19° | 12° | non mesuré |
| D1 (primaire froid) | 1,67 g | 1,59 g | environ 1,8 g établi vers 93 km/h, alterné chaud |
| D2 (primaire froid) | 1,90 g | 1,89 g | 1,90 g au 90e centile entre 120 et 150 km/h |

L'écart de virage n'était pas un défaut de pneu : le μ total au pic est le même que dans rFactor 2. Les anciennes cibles D1 et D2 venaient d'échantillons en compression (+1,4 m/s² vertical) et ne tenaient compte ni de la gomme (primaire froide au banc) ni de la masse (921 kg contre environ 877 kg pour l'IR18, d'après les charges des pneus). Les bandes D1, D2, L7 et L12 sont corrigées en conséquence ; L12 n'est pas comparable, car le pilote rFactor 2 ne combine jamais 0,9·a_y max et 70 % de gaz en 1re.

Écarts restants :

- L8 0,933 et L9 0,895 sont dans les bandes de rFactor 2 (0,82 à 0,97 et 0,75 à 0,97) mesurées comme au banc, a_y et couple lissés sur 0,5 s. Les anciennes valeurs (0,775 et 0,67) prenaient des échantillons bruts, dont les pointes de compression. En virage stabilisé, le couple de colonne par newton d'effort latéral avant suit celui de rFactor 2 à charge égale : 2,0 vers 2° de dérive et 1,6 à saturation sous 4 kN sur l'essieu, contre 2,0 à 2,6 et 1,4 à 1,75. Sous 5 à 6,5 kN, il reste inférieur de 15 à 20 % aux faibles dérives (2,6 à 2,8 contre 3,1 à 3,2), et rFactor 2 porte environ 20 % d'appui avant de plus à 228 km/h (7,2 kN contre 6,5 kN).
- L10 101° hors de sa bande estimée ; D5 125 m (121 m avant) hors de [65 ; 85] m, écart préexistant du banc de freinage sans modulation.

Les empreintes IndyCar de `fingerprints/solver-m1.json` sont régénérées pour `PhysicsModelRevision` 14 (différentiel arrière recalé sur rFactor 2).

## Chauffe des pneus

`heatCapacityJPerC` ×2 par rapport à l'origine (avant 11 500 → 23 000 J/°C, arrière 14 600 → 29 200) : les pneus montent en température environ deux fois plus lentement, à température d'équilibre inchangée. Empreintes `solver-m1.json` régénérées pour `PhysicsModelRevision` 18. Réglage non mesuré en jeu ni sur un tour de référence de l'IndyCar.

`hysteresisLossFraction` (22 décembre 2026) : avant 0,6 → 0,18, arrière 0,4 → 0,12, et 0,30 / 0,20 pour la gomme pluie. Les anciennes valeurs créaient environ quatre fois l'énergie de la résistance au roulement et menaient l'arrière gauche à 145 °C en 10 tours de Long Beach. Bilan et mesures : [tire-model.md](../../../docs/tire-model.md#écart-de-température-avantarrière) et [ia-rythme-reel.md](../../../docs/mesures/ia-rythme-reel.md), § 8.4. Le doublement de `heatCapacityJPerC` ci-dessus compensait en partie cet excès : il rend maintenant la mise en température lente.

## Effets transitoires (campagne « physique 4 », 23 décembre 2026)

- **Retard d'écoulement de l'appui** : `aeroMap.flowLagLengthMeters` 3,5 m (fond à effet de sol plus long : empattement de 3,05 m). Le coefficient de la carte, la balance et les facteurs de sillage rejoignent leur valeur permanente avec une constante L / V (exponentielle exacte, vitesse plancher 10 m/s) ; la pression dynamique n'est pas retardée, et l'état permanent, donc les appuis et la vitesse de pointe, ne change pas. Valeur **estimation** : aucune mesure publique du temps de réponse de l'appui à l'assiette.

- **Carburant mobile** : volontairement absent (`fuel.slosh` non déclaré). Le réservoir est une vessie à mousse derrière le pilote, 27,7 kg à mi-niveau dont moins de 2 kg mobiles au plus, près du centre de masse : essayé avec 6 % de masse mobile, l'écart de lacet maximal sur un braquage de 0,025 rad à 45 m/s vaut 0,03 % du lacet (0,7 % sur la GT3 R, dont le réservoir est à 0,85 m en avant), sous tout seuil perceptible, pour un coût de pas non nul. À reprendre si la masse mobile ou le bras du réservoir sont un jour mesurés.

- **Inertie des bras de suspension** : non ajoutée. Ce fichier ne ventile pas la masse non suspendue (`unsprungWheel.massKg`, estimation) : aucune masse de triangle, de biellette ni de pousseur n'est publiée pour cette voiture. Ramenée à la roue (environ le tiers de la masse d'un bras), l'inertie des bras vaudrait 1 à 2 kg, soit moins de 5 % de la masse de roue, sous l'incertitude de ± 25 % de cette estimation, et se confond avec un recalage de `massKg` : l'ajouter à part compterait deux fois ce que ce calage absorbe. À reprendre si une ventilation publiée des masses de roue apparaît.

## Réglages du garage

Bloc `setup` du manifeste : bornes et pas des réglages proposés dans la page **Réglages** du launcher (pression à froid, ressorts, barres antiroulis, amortisseurs, carrossage, pincement, hauteur de caisse aéro, aileron arrière, précharge du différentiel, répartition de freinage de base, rapport final, troisième ressort). Les **plages sont des estimations** : aucune source publique vérifiée, centrées autour de la valeur d'origine du manifeste (±10 à ±40 % selon le réglage). Les valeurs d'origine ne changent pas. Les amortisseurs à quatre pentes et le troisième ressort n'apparaissent dans le garage que lorsque le manifeste porte ces données physiques (blocs `hydraulicDampers` et `heaveSpring`). La hauteur de caisse décale la hauteur lue par la carte aéro, pas la géométrie de suspension ni le centre de gravité. À mesurer : effet réel de chaque plage au volant, plages jugées trop larges ou trop étroites.
