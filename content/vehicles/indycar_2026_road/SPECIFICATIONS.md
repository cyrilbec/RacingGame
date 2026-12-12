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
- La banque audio source (84 526 528 octets) est livrée après confirmation de l’autorisation de redistribution. La liste de GUID fournie avec le mod associe les événements aux rôles ; le contenu et l’instanciation ont été contrôlés avec FMOD Studio 2.04.
- Valeurs affichées dans les caractéristiques UI du mod (non converties en physique) : 767 bhp, 549 Nm, 781 kg, 300 km/h et accélération annoncée d’environ 2,8 s.

## Paramètres physiques déclarés

| Catégorie | Valeur, unité et conversion | Provenance et statut |
|---|---|---|
| Masse | Minimum Road/Street de 1 785 lb, soit 809,662 kg hors pilote, lest d’équivalence, carburant et contenu de la gourde. Pilote de référence 80 kg et lest d’équivalence 3,915 kg pour atteindre 185 lb. Masse de départ de 921,24 kg au demi-plein. | Minima et équivalence réglementaires. Le manifeste regroupe la masse réglementaire en un composant. Le lest est fixe dans la configuration de référence. L’équivalence est exacte avec le pilote de 80 kg. [Règlement INDYCAR § 14.4](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=63) |
| Centre de masse et inertie | Caisse à X = −0,08 m et Z = 0,45 m. La somme pondérée à 921,24 kg donne X = −61 mm, Z = 464 mm dans le repère du manifeste et 48,0 % de masse à l’avant. | Positions estimées. Inertie de caisse estimée par boîte englobante du modèle 3D, mise à l’échelle de la masse réglementaire. Centre de masse, inerties et répartition réelle à confirmer. |
| Empattement, voies et collisions | 3,029 m, voies 1,676 m AV et 1,587 m AR, trois sphères pour les obstacles et six sondes de soubassement. | Empattement mesuré sur le modèle 3D et cohérent avec la plage de 2,985 à 3,086 m. Voies issues du modèle de jeu. Sondes estimées pour éviter le frottement prématuré des sphères sous l’appui. Les largeurs d’inspection entre extérieurs de jantes ne se reportent pas directement aux centres de roue. [Règlement § 14.6](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=64) · [Convention Honda Racing US](https://direct.hondaracing-us.honda.com/Series/Indycar) |
| Moteur | V6 biturbo 2,2 L, limite 12 000 tr/min, pression absolue maximale de plénum de 1,50 bar en mode Road de base. | Régime, cylindrée et pression tirés des références officielles. Courbe du mod réduite uniformément jusqu’à environ 520 kW (697 hp) à 11 500 tr/min, dans l’enveloppe indicative publiée par la série. Ralenti, seuils et délais du turbo estimés. La configuration représente le thermique en mode Road de base. Le Push-to-Pass et l’hybride ne sont pas simulés. [Honda Racing 2026](https://honda.racing/ja/indy-car-series/machines/car-specifications-26) · [Règlement moteur § 3.3](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/regulations/250210-indycar-engine-regulations-2024-2026.pdf?sfvrsn=2d76f397_13#page=6) |
| Transmission | Propulsion, séquentielle à crabots à six rapports commandée par palettes, marche arrière et différentiel arrière à disques et rampes. | Architecture officielle. Étagement, pont, marche arrière, rendement, phases de passage et paramètres de différentiel estimés. La sixième de 1,21 est un réglage de simulation choisi au banc. [Xtrac P1011](https://www.xtrac.com/product/p1011-indycar-series-gearbox/) |
| Carburant | 18,5 gallons US, soit 70,03 L. Le manifeste utilise 55,324 kg de capacité et 27,662 kg au départ. | Volume officiel. Densité estimée à 0,790 kg/L pour le mélange Shell et consommation estimée à 400 g/kWh. [Fiche technique INDYCAR](https://www.indycar.com/Fan-Info/INDYCAR-101/Additional-Updates) · [Carburant Shell](https://www.indycar.com/news/2023/05/05-19-schwitzer) |
| Suspension et direction | Course 65 mm, masses non suspendues 22/26 kg par roue AV/AR, raideurs à la roue 145/160 kN/m, amortissement 4,5/5,0 kN·s/m et barres 24/18 kN/m. Direction 10:1 et carrossage avant −0,035 rad (−2,0°, haut des roues vers l’intérieur). | Réglages équivalents à la roue, estimés. Aucun relevé de points d’ancrage, de rapports de levier ou de courbes d’amortisseurs. Le troisième élément autorisé par le règlement n’est pas représenté séparément. [Règlement §§ 14.9–14.10](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=75) |
| Freins | 2 500/1 800 N·m par roue AV/AR, répartition de base 58,1 % AV et réglage cockpit de ±5 points. | Couples et plage estimés. Les freins PFC et le réglage de répartition sont documentés par le règlement. L’ABS et l’antipatinage sont absents. [Règlement § 14.13](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf#page=76) |
| Aérodynamique | Carte synthétique de traînée, d’appui et de balance AV selon les hauteurs de caisse. À 45/65 mm, SCx total 1,27 m², appui du kit 3,10 m² équivalents et balance AV 44 %. | Estimations pour un kit Road. La carte augmente l’appui à faible hauteur et avance la balance lorsque l’avant se rapproche du sol. Le kit réel produit une part importante de son appui sous la voiture. Les coefficients ne proviennent pas de la soufflerie. [Présentation du kit Dallara par INDYCAR](https://www.indycar.com/news/2017/06/06-06-dallara-universal-kit-supplier) |

### Montes Firestone Firehawk

Honda Racing publie des diamètres gonflés de 635–660,4 mm à l’avant et de 673,1–698,5 mm à l’arrière à 35 psi. Les rayons physiques de référence sont de 327,43 mm à l’avant et de 347,50 mm à l’arrière. L’avant est mesuré sur le modèle 3D et compris dans la plage publiée. L’arrière est une estimation située dans cette plage. Le solveur en déduit un rayon sous charge. Les jantes annoncées sont des 15 × 10 pouces AV et 15 × 14 AR. Les largeurs de section de 270 et 370 mm sont estimées. Les rayons du maillage restent propres au rendu. [Honda Racing 2026](https://honda.racing/ja/indy-car-series/machines/car-specifications-26)

| Monte | Paramètres distinctifs au manifeste |
|---|---|
| Primaire (`slick`, défaut) | Grip latéral de pic AV/AR 1,75/1,81 sur asphalte sec, fenêtre 65–100 °C, taux d’usure 0,002. |
| Alterné (`alternate`) | Grip latéral de pic AV/AR 1,84/1,90 sur asphalte sec, fenêtre 60–94 °C, taux d’usure 0,0032. |
| Pluie (`wet`) | Sculptures 3 mm et évacuation 0,45 mm, fenêtre 40–75 °C, taux d’usure 0,005. Profil mouillé plus adhérent que le slick et profil sec moins adhérent. |

Firestone confirme les trois usages et adapte ses spécifications à chaque épreuve. Les valeurs numériques de gomme, les courbes de glissement, la chasse, la relaxation, la rigidité, la masse, l’inertie, la pression, la thermique et l’usure sont des estimations de simulation. La pression de référence de 1,65 bar sert au modèle. Les 35 psi de la fiche sont la condition de mesure des diamètres. [Technologie INDYCAR](https://www.indycar.com/Fan-Info/INDYCAR-101/Technology) · [Firestone Racing](https://www.firestonetire.com/firestone-racing/indycar-experience/)

### Bancs headless

- `--calibrate indycar_2026_road`, pneus primaires et demi-plein. Masse 921 kg, 0–100 km/h en 5,70 s, 100–200 km/h en 4,06 s et pointe de 287,0 km/h sur sol plat. Freinage 200–0 km/h en 95,9 m. À 200 km/h, SCx 1,28 m², appui équivalent à 3,20 m² et balance AV 44,5 %.
- Avec `CAL_BALANCE=1`, tous les points de virage testés sont tenus. À 195 km/h sur R160, 1,87 g et dérives AV/AR de 4,1°/2,6°.
- Le scénario « véhicule IndyCar : banc des trois montes Firestone » mesure un gain latéral de l’alterné d’environ 5 % au sec sur les deux essieux et vérifie son taux d’usure supérieur. Il mesure aussi le gain du pneu pluie sur asphalte mouillé et au freinage au seuil à 150 km/h sous 0,5 mm d’eau, avec 1,51 g pour le pluie contre 0,93 g pour le primaire.
- Ces mesures valident le comportement simulé. Le coefficient de roulement équivalent ajusté en roue libre ressort à −0,0014 et reste inexploitable pour valider la résistance au roulement. Il faut une référence de télémétrie comparable pour valider les performances réelles, notamment le départ arrêté, l’aéro et le grip absolu.

## Intégration visuelle et audio

- `model.tscn` référence `assets/model.glb` (images incorporées) avec les options d’import `gltf/embedded_image_handling=3`, comme les packages GLB existants. La scène normalise l’emprise mesurée `2,044815 × 1,173363 × 5,232371 m`, attache quatre groupes de roues distincts et anime le volant par le pivot `SteeringWheel`.
- L’import Godot 4.7.2 et un contrôle headless isolé du package passent : 13/13/14/14 maillages sous les pivots de roues, chemins du volant, de l’écran, des cinq LED et des marqueurs de vue résolus. Le normaliseur n’émet pas d’avertissement de proportions dans ce contrôle.
- `DriverEye` `[0; 0,91; -0,17] m` et `HoodCamera` `[0; 0,74; -1,52] m` sont des positions estimées à confirmer en jeu. Le volant utilise une inclinaison de colonne de 10° estimée. Le groupe de cockpit basse résolution est exclu de l’import pour éviter son double rendu.
- L’écran est décrit dans `dashboardDisplay` (pages `race`, `tyres`, `timing`, reprises de l’ancien gabarit codé `generic`). Son chemin est `SteeringWheel/STEER_HR/Object1007/DISPLAY_mesh`. Les cinq LED de régime s’allument à 9 000, 9 500, 10 000, 11 000 et 11 500 tr/min, puis clignotent au limiteur.
- La déformation des pneus n’est pas déclarée. Les quatre nœuds `TIRE_*_mesh` sont séparés du moyeu et portent deux surfaces `StandardMaterial3D` opaques. La mesure des sommets donne des rayons extérieurs de 0,328 m à l’avant et 0,357 m à l’arrière, mais une largeur visuelle arrière de 0,418 m, au-dessus de la plage de vérification du client (0,20–0,40 m). Le seuil reste inchangé et la fonction reste désactivée.
- Les rétroviseurs restent désactivés (un seul maillage `L_MIRROR` vérifié); essuie-glace, feux et échappement restent désactivés car aucun nœud exploitable n’a été identifié. Aucun audio de vitre n’est ajouté.
- Audio : banque IndyCar 84,5 MB plus `Master.strings.bank` et `Master.bank` partagées (copiées du package Mercedes déjà livré). Les 19 événements s’instancient sans erreur. Le test d’écoute NOSOUND charge les échantillons ; `engine_ext` pic 0,1767, `engine_int` 0,1481, `gear_ext` 0,0684, `gear_int` 0,2705, `backfire_ext` 0,0920, `transmission` 0,0217 et `wind` 0,1087. Les événements dédiés `limiter`, `skid_int`, `tractioncontrol_*` sont silencieux au test d’échantillon ; le mapper conserve le comportement de la couche audio commune.
- `--check-vehicle indycar_2026_road`, le schéma, `RG_ONLY="véhicule IndyCar"`, `RG_ONLY="contrat des véhicules"` et `RG_ONLY="audio FMOD Studio"` passent. La preview principale Godot ne démarre pas : le build client échoue sur `RacingGameRoot.cs(424)` (argument `hud` nullable) et `Gameplay/PhotoModeView.cs(69)` (API `Directory` interdite par l’analyseur). Le contrôle isolé de `model.tscn` passe malgré l’erreur de certificat système Godot.

## Revue d’intégration

- `tools/unreal/prepare.ps1` passe avec Unreal Engine 5.8 après désactivation temporaire de l’audit de vulnérabilité NuGet, dont l’accès réseau échouait. Hôte natif publié (58 exports), cible Unreal `RacingGameEditor` compilée, matériaux construits, puis 4 voitures et 4 circuits importés ; IndyCar figure dans la passe Daytona. Les imports de circuits signalent 0 erreur et respectivement 699, 1 327, 99 et 76 avertissements d’éditeur, notamment des noms d’assets renommés et deux appels Python dépréciés. La vérification finale des empreintes rapporte les 4 voitures et 4 spéciales prêtes.
- Revue du package : ID unique `indycar_2026_road`, GLB autonomisé sous `assets/`, dimensions et chemins de roues cohérents avec la fiche. Le test Godot isolé confirme 4 pivots garnis (13, 13, 14 et 14 maillages) et résout les chemins du volant, de l’écran, des LED et des marqueurs. La preview complète de l’application reste indisponible pour les deux erreurs de build client citées ci-dessus. Vérifications en jeu restantes : position de l’œil, UV écran/LED, animation des roues, son réel et éclairage.

## Clôture documentaire

- Redistribution : l’utilisateur a confirmé le 10 décembre 2026 disposer de l’autorisation pour le modèle, les textures et l’audio redistribués dans ce package.
- Résultats finaux déjà obtenus avant la mise à jour de `origin/main` : le contrôle des plans a relevé 0 erreur et un avertissement préexistant; la suite headless a exécuté 597 contrôles et terminé avec 33 échecs. Plusieurs contrôles de catalogue, de scène, d’empreintes et d’essuie-glaces ne couvrent pas encore le nouveau package. `verify-quick.ps1 -Client all` s’est arrêté au build Godot sur `RacingGameRoot.cs(425)` (nullable `hud`) et `Gameplay/PhotoModeView.cs(69)` (API `Directory` interdite). Après intégration des commits récents de `origin/main`, `verify-quick` rapporte encore ces deux erreurs; à la demande de l’utilisateur, aucune nouvelle validation n’a été exécutée et la relance headless a été interrompue.
- Essai en jeu à demander : depuis le menu, sélectionner l’IndyCar et un circuit routier; vérifier démarrage et comportement, braquage et rotation des quatre roues, cockpit et vues, écran et cinq LED, rapports et aides, puis son réel. La position de l’œil, les UV, l’éclairage et l’absence de miroir droit restent à observer; cet essai n’a pas été effectué.

## Mode nouveau (plan 109, prompt 05)

Le manifeste porte le bloc `physicsModel` (révision 1, producteur `tables`) et `kinematics` sur les deux essieux (pushrod à basculeur). Manifeste d'origine (sans bloc), pour le A/B et le retour arrière : `src/RacingGame.Physics.Headless/variants/indycar_2026_road.historique.json` (ses 20 empreintes restent dans `fingerprints/solver.json`, celles du mode nouveau dans `fingerprints/solver-m1.json`). Retour arrière : recopier cette variante sur `vehicle.json` ; une grille mixte relit alors la voiture en historique à la composition suivante.

| Donnée | Valeur et source | Incertitude | Confiance |
| --- | --- | --- | --- |
| Triangles, rotules, biellette de direction, pushrod (extrémité roue et extrémité basculeur) | Sommets extrêmes des maillages de suspension du GLB livré (`SUSP_*`), convertis dans le repère du manifeste (origine au milieu de l'empattement, hauteurs du moyeu ramenées au rayon sous charge AV 0,318 m et AR 0,338 m) | ±10 mm par coordonnée (hypothèse de la décision), ±25 mm sur l'abscisse de la rotule supérieure avant | `estimate` |
| Rotule supérieure avant | Placée pour retrouver chasse 0,10 rad et pivot 0,15 rad du manifeste d'origine (les sommets donnaient −0,02 rad de chasse) | ±25 mm en X, ±12 mm en Y | `estimate` |
| Biellette de direction avant, point intérieur | Hauteur relevée +12 mm pour annuler le pincement parasite en débattement (0,000° à ±30 mm) | ±15 mm | `estimate` |
| Axe, pivot et ressort du basculeur | Non visibles dans le modèle : axe longitudinal, bras de tringle 70 mm AV / 75 mm AR, bras de ressort 100/103 mm, choisis pour un rapport de levier d'environ 0,58 | ±40 mm ; rapport de levier ±0,1 | `estimate` |
| Ressort, amortisseur, barre | Raideurs à la roue du manifeste d'origine (145/160 kN/m, 4 500/5 000 N·s/m, 24/18 kN/m) converties au combiné par le rapport de levier (÷ 0,585² AV, ÷ 0,578² AR) : 423,7/478,9 kN/m, 13 150/14 970 N·s/m, barre 46,7/42,7 kN/m. Rapports mesurés : 0,585/0,578 (ressort), 0,717/0,649 (barre) | ±15 % | `estimate` |
| Carrossage statique | −0,035 rad AV (repris du manifeste d'origine, porté par l'axe de roue), 0 AR (aucune donnée) | — | `estimate` |
| Crémaillère | 0,0065 m/rad de volant, butée 0,030 m (bras de biellette 65 mm, 0,42 rad de braquage) | ±20 % | `estimate` |
| Pneu (`physicsModel`) | `k_z0` 225/260 kN/m, `c_z` 900/1 000 N·s/m et masses 22/26 kg du manifeste ; `c_py` 6,4/7,0 MN/m² et `c_px` 5,6/6,1 MN/m² tirés de `C_α/Fz` = 37,4 rad⁻¹ (pic à 8°, μ 1,75) et `C_κ/Fz` = 32,6 (pic de glissement 0,15, μ 1,63) à la charge nominale ; carcasse `c_y` 304/337 kN/m et `c_x` 489/528 kN/m par `σ` du manifeste (0,24/0,27 m et 0,13/0,15 m) ; `c_ψ` 350 N·m/rad ; freins hors-bord | ±25 % (brosses), ±30 % (carcasse), ±50 % (`c_ψ`) | `estimate` |

Modifications du manifeste : le bloc `steering.front` (chasse, pivot, fuite, carrossage, pincement, Ackermann 0,8) est retiré, les tables le remplacent (règle de validité du bloc `kinematics` avant). Géométrie obtenue : chasse 5,74°, pivot 8,60°, fuite 66 mm (manifeste d'origine 15 mm, estimation non sourcée), chasse mécanique 26 mm ; centre de roulis 62 mm AV, 65 mm AR (±30 mm de course : 46 à 78 mm AV, 48 à 84 mm AR) ; carrossage −1,79° à −2,23° AV sur ±30 mm.

Correction de code liée : `VehicleSpecs.EstimateStaticRideHeight` (affaissement statique, utilisé par le point d'application de l'aéro et le placement initial) lisait le ressort du combiné comme une raideur à la roue ; avec un rapport de levier de 0,58 la hauteur aéro calculée était 9 mm trop basse. En mode nouveau, elle utilise désormais la raideur à la roue (`k` × rapport de levier² au repos) ; le mode historique est inchangé.

### Contrôles (`RG_ONLY="parc : IndyCar"`, mode nouveau contre manifeste d'origine)

- Trains : raideur, amortissement et barre à la roue égaux à ceux du manifeste d'origine (écart < 0,2 %), pincement ≤ 0,26° sur −30 mm, centre de roulis dans [20 ; 150] mm, chasse et pivot du manifeste d'origine.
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


## Groupe motopropulseur (plan 112, prompt 10)

Sources : `docs/plans/etudes/groupe-motopropulseur/sources.md` (S1 à S12). Aucune mesure exécutée au prompt 10 : les paramètres sont à leur valeur sourcée ou estimée, non ajustés sur une voiture complète. Essais d'identification G1 à G6, H, B1 à B3 à lancer par `RG_ONLY="calibrage groupe motopropulseur"`.

| Paramètre | Valeur | Source | Incertitude / statut |
|---|---|---|---|
| Cylindrée, course | 2,2 L ; course 51,9 mm (alésage max 95 mm) | S3, S5, calcul | ± 2 mm ; estimation |
| Frottements A, C, D, PMEP | A 0,6 bar ; C 0,04 bar/(m/s) ; D 0,0025 bar/(m/s)² ; PMEP 0,6 bar (FMEP ≈ 2,5 bar à 12 000 tr/min) | S1, S2 ; les coefficients de forme Chen-Flynn sont convertis à la forme A + C·v + D·v² du schéma par ordre de grandeur, G2 non exécuté | A ± 0,2 ; D ± 0,04 ; estimation |
| Inertie moteur | 0,08 kg·m² (défaut précédent 0,42) | littérature par architecture | plage 0,05 à 0,10 ; estimation |
| Wastegate, courbe de compresseur | 1,50 bar absolu ; 1,0 bar à 2 600 tr/min, 1,7 bar de 6 000 à 12 000 | fiche IndyCar (S5, pression non retrouvée en ligne) ; courbe : presse technique | pression ± 0,05 ; courbe estimation (± 500 tr/min) |
| Push-to-pass | +0,08 bar, quota 200 s, 20 s par poussée, délai 0 s | S3, S6, S7 | Δp estimé (0,05 à 0,12) ; quota 150 à 200 s selon l'épreuve |
| Hybride | 60 kW en déploiement (120 N·m), 100 kW en récupération, 750 kJ utiles, rendements 0,92, récupération pédale 0,3 | S3, S4 | ± 20 % ; énergie et rendements estimés |
| Rapports, pont, rendement | inchangés (2,8 à 1,21 ; 4,0 ; 0,92) | S5, Xtrac P1011 | rendement dans la plage 0,90 à 0,94 ; rapports estimés |
| Couple de frein | inchangé : 2 500 / 1 800 N·m | catalogue d'étrier non retrouvé | ± 20 % ; estimation |
| Frein thermique | disque acier ou fonte, 6 / 5 kg, c 470 J/kg·K, surface 0,15 / 0,12 m², h0 20, 8·v^0,8, ε 0,8, f 0,9 ; μ 0,35 à 20 °C, 0,45 de 150 à 450 °C, 0,25 à 700 °C, μ nominal 0,45 | S5 § 14.13, S12 | matériau (acier ou carbone-carbone) à trancher au règlement ; estimation |

Reste à faire : essais G1 à H, B1 à B3 et contrôles de voiture complète ; régénération de l'empreinte `solver.json` de l'IndyCar ; essai en jeu à Road Atlanta (sortie de virage avec et sans push-to-pass et déploiement, freinage avec récupération, quota et charge au HUD). Écarts de contrôle à consigner ici après exécution.
