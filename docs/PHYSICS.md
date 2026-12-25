# Physique du véhicule

Vue d’ensemble du solveur `RacingGame.Physics`. Les détails de chaque sous-système sont dans les documents liés ; ce fichier fixe le cadre commun : pas de temps, unités, champs du manifeste et constantes codées en dur.

## Pas de temps et intégration

- La session appelle `IVehicleSimulation.Step` à pas fixe : 2,5 ms à 400 Hz, 1,25 ms à 800 Hz, 1 ms à 1 000 Hz, 0,5 ms à 2 000 Hz (`SimulationRate`). Le jeu démarre à 1 000 Hz ; 400 Hz est la cadence de référence des scénarios et de l’IA. Le pas effectif est `PhysicsSession.Rate`.
- Pour un appel à `Step` plus long que 2,5 ms, le solveur découpe en sous-pas de 2,5 ms au maximum ([détails](../src/RacingGame.Physics/README.md#terrain-empreinte-des-pneus-et-suspension)).
- Déroulement d’un pas : [physique, § Déroulement d’un pas](../src/RacingGame.Physics/README.md#déroulement-dun-pas).

## Repères et unités

Repère ISO 8855 : **+X avant, +Y gauche, +Z haut**. Unités SI : mètres, kilogrammes, secondes, newtons, radians ; régimes en tr/min, températures en °C, pressions en bar. Les valeurs du manifeste suivent les unités de leur nom de champ (`...Meters`, `...Kg`, `...NPerMeter`, `...Radians`). Conversion vers Godot : `(x, y, z) → (-y, z, -x)` ([architecture](ARCHITECTURE.md)).

## Sous-systèmes

| Sous-système | Document |
|---|---|
| Gomme sur la piste : grille de session et modulation d’adhérence | [Physique § Gomme](../src/RacingGame.Physics/README.md#gomme-sur-la-piste) |
| Eau sur la piste, adhérence mouillée, aquaplanage | [Physique § Eau](../src/RacingGame.Physics/README.md#eau-sur-la-piste) |
| Dégâts | [degats.md](degats.md) |
| Aérodynamique (traînée, appui, effet de sol, ouvertures actives) | [aerodynamics.md](aerodynamics.md) |
| Méthode de calibrage d’un véhicule (banc, ligne, temps quasi-statique, pilote de référence) | [vehicle-calibration.md](vehicle-calibration.md) |
| Pneus : empreinte, courbe de force, thermique, usure | [tire-model.md](tire-model.md) |
| Châssis, masses, inertie, contacts de caisse | [Physique § Châssis](../src/RacingGame.Physics/README.md#châssis-et-répartition-des-masses) |
| Essence : charge de départ, consommation, panne sèche (à 0 kg le moteur s’arrête et ne redémarre pas), masse variable par paliers de 0,25 kg | [Guide des véhicules § fuel](../content/vehicles/README.md#caractéristiques-physiques) |
| Suspension et terrain | [Physique § Terrain](../src/RacingGame.Physics/README.md#terrain-empreinte-des-pneus-et-suspension) |
| Transmission, différentiels, boîte | [Physique § Transmission](../src/RacingGame.Physics/README.md#transmission) |
| Météo : chronologie, intensité de pluie, préréglages | [Physique § Météo](../src/RacingGame.Physics/README.md#météo) |
| Direction et couple de retour de force | [Physique § Direction](../src/RacingGame.Physics/README.md#direction-et-retour-de-force), [force-feedback.md](force-feedback.md) |

## Barrières de pneus fixes

Le fichier facultatif `trackside_physics.json`, voisin de `stage.json`, active les segments et les mobiles validés par `TireBarrierManifest`. L'absence de fichier conserve la géométrie et les calculs existants. Une entrée invalide produit un diagnostic et garde sa collision d'origine. Le chargeur vérifie les empreintes des sources utilisées, les identités et références exclusives, les bornes des indices, les axes, les dimensions et le profil physique. Les obstacles rigides gardent leur solveur.

Le segment fixe possède une face extérieure, une normale vers la chaussée, une course et une butée. Seule la hauteur validée de la collision frontale est remplacée ; ses portions supérieure et inférieure et les autres boîtes restent actives. La butée utilise les requêtes continues et le solveur de châssis existants. Les estimations initiales de Sebring sont dans [le manifeste](../content/stages/sebring/trackside_physics.json) : courbe force/course par tronçons (N et fraction de course), amortissements en compression et retour (N·s/m), récupération libre (s).

`PhysicsSession` possède la compression commune de chaque segment. Avant le pas des voitures, elle sélectionne l'appui limitant de chaque voiture, puis partage une seule charge entre les appuis simultanés limitants. La réponse normale est résolue implicitement avec la masse effective des appuis et le gradient discret de l'énergie élastique. La force est unilatérale ; l'amortissement dissipe de l'énergie, et le retour libre est exponentiel. Les segments coplanaires attribuent un appui à la portion la plus proche, avec départage par identifiant, pour éviter de doubler la charge à une jonction. Le modèle est une compression globale par segment : il ne simule pas chaque pneu ni sa rupture et n'ajoute pas de frottement tangentiel à la couche.

`TireBarrierCompressions` expose les mètres de compression dans l'ordre des identifiants après chaque pas. Godot reçoit la compression et la pose dans le même instantané via `IHostBuffers.TracksideObjects`. Le redémarrage annule les compressions et la sauvegarde de session les conserve. Les scénarios `barrières pneus` vérifient notamment les chocs frontaux et de biais à 1 000 et 2 000 Hz et le maintien de la butée.

## Objets mobiles de bord de piste

`PhysicsSession.MobileObjectIds` et `MobileObjects` donnent les poses et les vitesses de la tentative en repère ISO 8855. Chaque voiture exerce une impulsion sur le même corps et reçoit l'impulsion opposée. La géométrie des mobiles et des pièces est une boîte orientée. Le profil fournit la masse en kg, la diagonale d'inertie en kg·m², le frottement au sol, la restitution et les deux seuils de vitesse de sommeil en m/s et rad/s. Un corps au repos se réveille au contact.

Le panneau de Sebring cède quand la somme des impulsions normales sur les 20 dernières millisecondes simulées atteint 16 N·s, soit une force moyenne de 800 N. Sa plaque et ses deux montants occupent trois emplacements réservés dès la composition de la session. Leur séparation conserve la quantité de mouvement et le moment cinétique. Le rétablissement d'une sauvegarde restaure les pièces et la fenêtre de mesure. Le redémarrage remet le panneau entier et le plot à leur pose de départ. [Profils et géométrie de Sebring](../content/stages/sebring/trackside_physics.json)

Les contrôles headless `mobiles bord de piste` couvrent le balayage, les chocs entre voitures et objets, le sommeil, le réveil, la rupture et le redémarrage aux cadences prises en charge.

Le pilote active un segment de pneus, un plot et un panneau sur Sebring. La publication réserve six états en comptant les trois pièces du panneau. Sur la machine du banc, le maximum mesuré en charge pour deux voitures est de 40,39 µs par pas, avec zéro allocation et zéro abandon aux cadences de 1 000 et 2 000 Hz. Cette mesure couvre la charge du pilote. Le profil de départ du plot et du panneau utilise une résistance au roulement sans dimension de 0,08.

## Champs du manifeste

Le manifeste `vehicle.json` (bloc `physics`) est lu par le client et par le headless. Champs principaux : `massComponents` (obligatoire : véhicule vide, `driver`, `fuel`, `ballast`), `fuel` (dont `capacityKg`), `wheelbaseMeters`, `drivetrain`, `suspension`, `tires` (`frontModel` / `rearModel`), `steering`, `aerodynamics`, `engine`, `gearbox`, `differentials`, `surfaces`. La description champ par champ est dans le [guide des véhicules](../content/vehicles/README.md#caractéristiques-physiques).

Point d’attention : deux inerties de roue coexistent ([Inertie des roues](#inertie-des-roues)).

## Surfaces hors piste

Les débris apportés par les pneus forment une couche de piste persistante, balayée par les roues et lessivée par la pluie. Ils réduisent l’adhérence sur l’asphalte et les vibreurs ; leurs coefficients et le format de carte sont décrits dans [Gomme sur la piste](../src/RacingGame.Physics/README.md#gomme-sur-la-piste).

Les pneus utilisent les courbes du catalogue et les facteurs facultatifs par essieu `offTrackGrip`. Les vibreurs restent rigides et reprennent le profil d'asphalte sec ou mouillé avec leurs facteurs propres. Les vibreurs à dents (`kerbs.json`) ajoutent une hauteur moyennée sur l'empreinte du pneu : le pas (`pitchMeters`) et la hauteur (`heightMeters`) sont fixés par bande, et la couverture de l'empreinte module le profil sinusoïdal existant. Les joints de dalles béton (`slabs.json`, relevés par `build_slabs.py`) entrent aussi dans le solveur (révision 9) : chaque joint est une raie de hauteur périodique le long de la route, de pas et d'amplitude fixés par le relevé ; l'amplitude est plafonnée à une fraction de la charge de la roue et l'inclinaison à 0,66°. Le coût du pas augmente d'environ 1 µs avec ces joints. La contamination de chaque roue est publiée en télémétrie et réduit temporairement l'adhérence sur les surfaces dures ; voir [modèle de pneus](tire-model.md#modèle-defforts-à-brosses).

Le catalogue partagé [surfaces.json](../content/surfaces/surfaces.json) décrit herbe, gravier, sable et terre indépendamment du véhicule. Les coefficients de pic initiaux sont respectivement 0,50, 0,60, 0,53 et 0,70 ; ce sont des estimations à calibrer. Les paramètres de sable et de limon sableux s’appuient sur J. Y. Wong, *Theory of Ground Vehicles* ; ceux de gravier et d’herbe sont estimés. Le scénario « surfaces : catalogue, bornes et matériaux » couvre chargement, bornes et matériaux. Un manifeste qui déclare des profils hors piste (`surfaces.<gravel|dirt|mud|snow|ice>`) est refusé : ils viennent du catalogue.

#### Références de calibrage hors piste

Le tableau donne les cibles actuellement explicites dans les scénarios. Les mesures de la Porsche 992 GT3 R sont produites par `python -I tools/content/surfaces/calibrate_offtrack.py` : roue libre initialisée à 150 km/h pour la décélération, l’arrêt et l’enfoncement ; cercle constant à 60 km/h pour le g latéral; essais freinage et cercle vibreur sec/mouillé (à 80 km/h dans le scénario, pour saturer l'adhérence au sec); vérification des facteurs déclarés aux deux essieux. « — » indique qu’aucun seuil n’est fixé par les contrats ou scénarios actuels.

| Surface / essai | Décélération (g) | Distance d’arrêt (m) | g latéral | Enfoncement maximal (m) |
|---|---:|---:|---:|---:|
| Herbe | — | — | — | < 0,020 |
| Gravier | 0,50–1,10 | 50–150 | — | 0,040–0,120 |
| Sable | — | inférieure au gravier | — | — |
| Terre | — | — | 0,55–0,80 | — |
| Vibreur sec / mouillé | — | — | rapport vibreur/sec 0,88–0,98; rapport mouillé inférieur au rapport sec | rigide (0) |
| Facteur Porsche sur herbe | rapport de distance avec facteur 0,85 : 1,10–1,25; défaut implicite identique au facteur 1 | — | — | — |
| Facteurs Porsche par essieu (herbe, gravier, sable, terre, vibreur) | — | — | valeurs du manifeste : 0,85 / 1,00 / 1,00 / 0,90 / 1,00; bornes admises 0,5–1,5 | — |

### Sol meuble

L'enfoncement de chaque roue suit l'équilibre de Bekker calculé avec la charge et l'aire de l'empreinte.

- La vitesse réduit cet équilibre, le glissement l'augmente et l'épaisseur de couche le borne. Les parts de l'empreinte pondèrent les propriétés du sol et l'enfoncement revient progressivement à zéro sur route.
- Le support de roue est abaissé d'autant, tandis que le fond plat rencontre la surface d'origine avec le frottement du catalogue.
- La résistance de compactage et la poussée du sol s'ajoutent aux forces du pneu après leur limite d'adhérence. La poussée s'oppose à la vitesse du contact dans les deux directions. La télémétrie expose l'enfoncement en mètres et la résistance en newtons.
- Les valeurs du catalogue sont des estimations initiales, à calibrer.

La poussée par roue vaut ρ·b·z·(C_b·g·z + C_i·v²).

- C_b (`bulldozingCoefficient`) est la poussée passive 0,5·K_pγ (Wong, *Theory of Ground Vehicles*, Terzaghi), d'environ 70 pour un gravier roulé (φ ≈ 40°) et 30 pour le sable sec (φ ≈ 30°).
- C_i (`soilInertiaCoefficient`, facultatif, 0 par défaut) est la part du flux de quantité de mouvement du sol déplacé, estimée à 0,15 pour le gravier et 0,4 pour le sable. Ce terme freine fort à l'entrée du bac et s'annule au pas : sans lui, une résistance assez forte pour arrêter la voiture en moins de 150 m l'empêcherait aussi de rouler au pas dans le sable (motricité d'environ 6,7 kN).
- Mesures Porsche 992 depuis 150 km/h : gravier 112 m (0,69 g), z max 0,040 m ; sable 84 m, z max 0,032 m (k_φ de Wong, allègement en vitesse à 100 m/s).
- Le fond plat (environ 4 cm) porte sur le gravier dès 0,035 m d'enfoncement.
- En glisse à 30°, la poussée latérale du sol l'emporte et fait rouler la caisse plus que sur l'herbe.

## Relief fin de chaussée

Un circuit peut livrer `road_profile.json` (facultatif, [format et relevé](../content/stages/README.md#relief-fin-de-chaussée-road_profilejson)). `RoadProfileField` (`RacingGame.Physics`) y lit, par tronçon de station, une amplitude efficace (RMS) par bande de longueur d'onde (0,2-1, 1-3, 3-10, 10-30 m) et ne complète que les bandes que le maillage ne contient pas. La hauteur est fonction de la seule position projetée sur l'axe (station, décalage) : continue, dérivable, déterministe, identique pour le joueur, les adversaires, la copie du rejeu et le serveur, sans état ni allocation.

**Ondes** (`RoadProfileWaves`). Chaque bande porte 8, 7, 6 et 5 sinusoïdes (de la plus courte à la plus longue). Les nombres d'onde longitudinaux n = 1/λ sont jitterés dans des tranches de même largeur logarithmique de la bande (incommensurables, tirés de la graine). La puissance d'une onde est celle de sa tranche sous la pente ISO 8608 (densité G(n) ∝ n⁻², soit 1/n_bas − 1/n_haut), et les gains sont normalisés pour que Σ g²/2 = 1 : le RMS de la bande est exactement celui du fichier (convention inchangée : « amplitude efficace » est un RMS, deux ondes d'amplitude A donnaient A). Chaque onde reçoit aussi une dérive lente de phase β·W(station) (nœuds aléatoires tous les 10, 30, 100 et 300 m selon la bande, β de 0,22 à 0,67 cycle) qui supprime les retours à l'identique d'un sinus pur sans toucher au RMS ni au spectre. Le nombre d'onde latéral κ de chaque onde est tiré d'une loi normale d'écart-type σ de la bande (1,75 ; 1,2 ; 0,63 ; 0,07 rad/m, **estimations** : cohérence visée à 1,6 m de 0,02 ; 0,15 ; 0,6 ; 0,99), par quantiles stratifiés puis permutés, la graine retenant parmi 256 tirages celui dont la cohérence Σ p cos(κ d)/Σ p suit le mieux exp(−σ²d²/2) sans devenir négative. La cohérence entre les deux traces de roues décroît donc de façon monotone avec la longueur d'onde, au lieu de l'oscillation de l'ancienne construction à deux ondes d'angle fixe (−0,57 à 1,6 m en bande 0,2-1 m, jusqu'à −0,77 en bande 1-3 m). L'empreinte du pneu (demi-longueur et demi-largeur du manifeste) filtre chaque onde par le passe-bas rationnel 1/(1 + x²/6 + x⁴/120), x = k·demi-taille. Sur une piste fermée les longueurs d'onde sont ajustées à un nombre entier de périodes sur le tour et les nœuds de dérive se referment : le relief se referme à la ligne. Le sinus est un polynôme de Taylor d'ordre 11 en virgule flottante simple (erreur < 10⁻⁷, indépendante de la bibliothèque mathématique et de la largeur vectorielle de la machine).

**Modulation d'intensité** (`variation`, `RoadProfileVariation`). Un multiplicateur de variance v = exp(depth·z) par nœud (un tous les `wavelengthMeters`), z gaussien tiré de la graine et en partie commun aux quatre bandes (corrélation 0,5), interpolé par une marche lissée ; l'amplitude de la bande est multipliée par √v. La moyenne des v sur le tour est ramenée à 1 : la variance moyenne de chaque bande est conservée (exactement sur une piste fermée). Absente, aucune modulation.

**Raccords et rapiéçages** (`patches`, `RoadProfilePatches`). Plaques rectangulaires (station × décalage) de hauteur signée H à bords en marche lissée S(u) = 3u² − 2u³ sur `rampMeters` : h = H·A(station)·L(décalage), A = S((s − début)/r) − S((s − (fin − r))/r). La moyenne sur l'empreinte (fenêtre 2a × 2w) est exacte, par la primitive de S (u³ − u⁴/2 sur [0, 1], u − ½ au-delà) et parce que la moyenne d'un produit séparable est le produit des moyennes. Plaques triées par station de début, recherche binaire puis remontée bornée par la plus longue plaque. Les rubans `joint` de `ribbons.json` ne sont pas lus : `slabs.json` (Sebring) porte déjà les joints de dalles.

La hauteur s'ajoute à celle du contact au même endroit que les dents de vibreur et les joints de dalles (`ApplySurfaceProfiles`) ; seule la hauteur est ajoutée (la pente d'une onde de quelques millimètres n'incline pas la normale). Les dents de vibreur la remplacent. Là où le profil agit, la rugosité générique à trois ondes du catalogue sur l'asphalte est retirée au prorata de sa couverture (`_wheelRoadProfileCoverage`), pour ne jamais compter le relief deux fois ; le sol meuble garde son profil. Sans fichier, ou sans axe de route (ni gomme ni eau), rien ne change : résultat identique au bit près. Un fichier ancien sans `variation` ni `patches` reste lisible, mais la nouvelle construction des ondes change volontairement son relief.

Vérification de la loi (script Python fermé, miroir de la construction, **non mesuré en jeu**) : RMS par bande 1,000 mm pour 1 mm demandé ; pente de G(n) −1,99 (ISO 8608 : −2 ; ancienne construction : sans objet, huit raies) ; cohérence gauche/droite à 1,6 m +0,03 / +0,16 / +0,60 / +0,99 par bande (avant : −0,57 / −0,05 / +0,73 / +1,00) ; autocorrélation maximale sur 2 km 0,33 pour le profil complet (avant 0,85) et ≈ 0,4 par bande (avant 0,97-0,99). Coût visé : moins de 5 µs par pas pour les quatre roues (au plus 26 ondes × 4 roues, un `Math.Floor`, un polynôme de sinus, deux passe-bas rationnels chacune, plus la dérive, la modulation et les plaques voisines), **à mesurer** au banc : non mesuré.

## Température de la route

`RoadTemperature.Of` donne l'équilibre instantané (air + 12 °C × ciel dégagé × temps sec − 2 °C sous pluie). `RoadTemperatureTrack` y ajoute l'inertie thermique du premier ordre `dT/dt = (Téq − T)/τ`, τ = 45 min au soleil (estimation, 30 à 60 min pour une chaussée épaisse), 5 min sous pluie pleine, interpolé par l'intensité. C'est une fonction pure du temps simulé, construite une fois par chronologie (`WeatherTimeline.RoadTemperatureAt`) : exponentielle exacte au pas fixe de 1 s de temps simulé, lue par interpolation linéaire, puis relaxation analytique après la dernière clé. L'état initial est l'équilibre à t = 0 ; une météo constante donne exactement l'ancien résultat. Aucune donnée à sauvegarder : la session, la copie du rejeu (`ShadowRun`) et le rétablissement d'un instantané lisent la même valeur au même instant simulé, à toute cadence. La mise à jour de la thermique des pneus reste toutes les 64 ticks.

## Vibreurs par bande

Clé facultative `physicsModel.<essieu>.contactPatch.groundHeightPerRib` (booléen, 3 bandes au moins ; actif sur les deux essieux des trois GT3, absent des adversaires, qui n'ont qu'une ligne, et de l'IndyCar). Clé absente, ou sol plan : le résultat est celui d'avant, au bit près. Mordre un vibreur de 5 cm ou de 20 cm n'engage pas les mêmes bandes : la charge, son décalage latéral, le moment de renversement et le couple au volant diffèrent.

- **Hauteur de sol par bande.** Près d'un vibreur (empreinte élargie de 4 cm) ou d'une marche latérale (écart du sol aux bords du contact supérieur à 2 mm au-delà du plan tangent, montée progressive jusqu'à 6 mm), `SampleRibGround` (`VehicleSimulator.RibGround.cs`) lit le maillage de contact en `2b + 1` points sur la largeur du pneu (10 requêtes de plus par roue, le centre est déjà lu) ; la hauteur d'une bande est la règle des trapèzes sur ses trois points (bord ¼, milieu ½, bord ¼), donc continue quand le bord d'un vibreur passe sous elle. Les dents de vibreur sont lues à part par bande (centre de la bande, demi-largeur de la bande). Les points gauche et droit de l'ancien contact sont remplacés par les bandes ; la ligne centrale (avec son enveloppe longitudinale) reste la référence et le plan tangent au centre est retiré : la pente passe par la normale et le carrossage, jamais par ici. Le relief fin de chaussée et les joints de dalles restent lus une fois au centre ; la couverture de vibreur retire toujours le relief fin d'autant.
- **Charge verticale** (`RibGroundLaw`). Le pneu est `b` ressorts côte à côte de raideur `k / b` ; la bande `i` est écrasée de `max(0, δ_c + e_i)` (`e_i` : hauteur de la bande relative au centre, bornée à ±10 cm : mur ou trou, composante verticale de la normale), la force verticale est `k δ_eq` avec `δ_eq = Σ δ_i / b`. `δ_eq` remplace l'écrasement unique en aval (suspension, ceinture, rayon chargé) : tout y reçoit une force cohérente, aucun écrasement négatif, aucun saut quand une bande touche (la force est continue en `δ_c` et en position latérale). Sur sol plan, `δ_eq` est exactement `δ_c`. La raideur tangente de l'intégration implicite de la roue est celle des seules bandes qui touchent (`TireTangentScale`). Une bande sans sol ne porte rien.
- **Brosse.** `DiscreteBrushModel.StepBands` reçoit la part d'appui de chaque bande et le poids des surfaces sous elle : l'écrasement de la bande (donc sa charge et sa demi-longueur) devient `part × b × écrasement moyen` plus le terme de carrossage existant ; l'adhérence, la chute au glissement et la vitesse de glissement de la bande sont celles des surfaces réellement sous elle (vibreur, asphalte, herbe), avec les mêmes facteurs de pression et de carrossage que l'empreinte entière, dont les surfaces sont la moyenne des bandes pondérée par leur part (aucune surface comptée deux fois).
- **Moments.** Le centre de poussée de la charge est décalé de `d = Σ part_i y_i` (`y` positif à gauche) : la force au contact plus le moment `d Fz` autour de l'axe de roulement équivaut à la force appliquée à ce centre. Ce moment s'ajoute au moment de la roue (caisse, guidage cinématique, et, par la géométrie de direction existante, chasse et inclinaison de pivot, pivot de direction ou crémaillère), sans nouveau bras ; il est compté dans `NormalForcePivotMomentNm`, donc dans `SteeringPivotMomentNm`. Les bras existants ne sont pas touchés : le bras du contact à sa position de carrossage (`GetTireSupport`), le bras de levier des efforts de brosse par bande (moment d'auto-alignement) et la poussée et le moment de carrossage empiriques. Le moment de renversement n'est donc pas un second effet de carrossage : il ne dépend que du décalage dû au sol. Aucune protection du retour de force ne change.
- **Coût et état.** Hors zone, rien ne s'exécute au-delà de la lecture de l'écart latéral et d'une requête de champ de vibreurs par roue. Tampons de roue réécrits à chaque pas, aucun état : ni Reset ni instantané (exclusion `VehicleSimulator._ribGround`, `SnapshotScenarios`). Budget cible : moins de 15 µs par pas pour les quatre roues, à mesurer. Calcul fermé : `artifacts/campagne/ressenti-rf2/calculs/vibreurs/loi_vibreurs.py` (vibreur de 3 cm à chanfrein de 2 cm, 5 bandes de 6,5 cm, 4 200 N : 5 cm, 5 334 N et 148 N·m ; 10 cm, 6 366 N et 248 N·m ; 20 cm, 8 944 N et 315 N·m ; décalage du centre de poussée de 28, 39 et 35 mm) ; ce sont des chiffres de la loi, estimations de hauteur et de raideur comprises, pas des mesures.
- **Limites.** Une marche verticale reste une marche pour l'échantillonnage (3,25 cm entre points) : la force y croît par paliers d'au plus un quart de bande ; l'enveloppe longitudinale (avant, arrière) reste commune à toutes les bandes ; les joints de dalles ne sont pas par bande ; l'écrasement retranché après coup (relief fin, enfoncement, méplat) s'applique à l'écrasement équivalent sans refaire la part des bandes.

## Inertie des roues

Deux valeurs coexistent :

- **L’inertie du manifeste** (`tires.frontModel.inertiaKgM2` et `rearModel.inertiaKgM2`, `InertiaKgM2` de `TireModelSettings`) : rotation de chaque roue et thermique des freins.
- **L’inertie de roue du solveur**, `tires.wheelInertiaKgM2` (kg·m², **1,35** si le champ est absent, strictement positive et finie) : limite de transfert des différentiels, inertie ramenée à l’arbre de boîte, régularisation du glissement à basse vitesse, résolution implicite de l’adhérence statique. Elle est lue une fois par `SetVehicleSpecs`.

## Constantes de pneu du manifeste

Ces quatre valeurs sont des constantes du solveur. Elles se règlent dans `physics.tires`, sont facultatives, doivent être strictement positives et finies (sinon le chargement échoue), et valent les constantes par défaut quand elles sont absentes : la Porsche ne les renseigne pas.

| Champ | Rôle | Unité | Défaut |
|---|---|---|---|
| `wheelInertiaKgM2` | Inertie de roue du solveur ([Inertie des roues](#inertie-des-roues)) | kg·m² | 1,35 |
| `staticStiffness` | Raideur de l’empreinte à l’arrêt, par unité de charge | 1/m | 95 |
| `staticVelocityDamping` | Amortissement de l’empreinte à l’arrêt, par unité de charge | s/m | 0,85 |
| `longitudinalSlipStiffness` | Raideur longitudinale des profils de surface qui n’ont pas la leur (`surfaces.<profil>.longitudinalSlipStiffness`, 0 à 60, reste prioritaire) | par unité de glissement | 5,2 |

Scénario de vérification : `tests/RacingGame.Audio.Tests/Pneus/TireConstantsScenarios.cs` (défauts explicites identiques à l’absence de champ, surcharges prises en compte, valeurs négatives, nulles ou non finies refusées).

## Calibrage réel

Le calibrage des véhicules se fait par des valeurs de manifeste (masses, rapports, profils de pneu, couples de frein), pas par des lois du solveur. `PhysicsModelRevision.Current` vaut 24 : toute retouche qui change l'empreinte `fingerprints/solver-m1.json` l'incrémente.

Hors solveur, le processeur de retour de force (`ForceFeedbackProcessor`) filtre l'accélération de l'inertie simulée à 10 Hz (`AccelerationFilterHertz`) et élargit la zone de frottement (`FrictionPreSlidingRadians`, pré-glissement de 0,02 rad) pour ne pas amplifier le bruit de quantification de l'angle de volant. `CalibrationScenarios.MeasureEnvelope` dose accélérateur et frein sur l'eau pour une voiture sans ABS ni antipatinage.

Procédure et cibles : [vehicle-calibration.md](vehicle-calibration.md), [calibration-references.md](calibration-references.md).

## Constantes codées en dur

Ces valeurs sont des choix de calibration du jeu, pas des mesures. Les rechercher par nom dans les fichiers indiqués.

| Constante | Valeur | Fichier |
|---|---|---|
| Thermique des freins (diviseur de chauffe / refroidissement / plafond) | 7000 / 0,003 / 950 °C | `VehicleSimulator.cs` |
| Part avant du couple AWD (vitesse de roue motrice et aides) | 0,5 | `VehicleSimulator.cs` |
| Traînée par défaut | 0,62 kg/m | `VehicleSimulator.cs` (`DefaultAirDrag`) |
| Seuils d’impact audio | 22 / 120 N·s | `PhysicsSession.cs` |

Toute modification de ces valeurs demande la validation complète d’`AGENTS.md`.

## Aides électroniques et charge nominale des pneus

- **ABS** (`driverAids.abs`) : chaque roue garde une fraction de pression entre 0 et 1, relâchée quand le glissement au freinage dépasse la cible, puis réappliquée. Sans `cycle`, c’est l’intégrateur continu (relâche à `releaseRatePerSecond`, remontée à `applyRatePerSecond`), qui se stabilise au lieu de cycler. `VehicleSimulator.DriverAids.cs`.
- **Modulateur ABS à cycles** (`driverAids.abs.cycle`, facultatif : absent = intégrateur continu ; valeurs par défaut ci-dessous) : chaque roue passe par quatre phases.
  - `Apply` : pression 1.
  - `Dump` : relâche à `releaseRatePerSecond` × échelle de vitesse du niveau, jusqu’à ce que le glissement absolu repasse sous `recoverySlipFraction` (0,6) × cible.
  - `Hold` : `holdSeconds`, 0,012 s.
  - `Reapply` : première marche à `applyRatePerSecond` × `reapplyStepSeconds`, puis marches de `reapplyStepFraction` (0,12) toutes les `reapplyStepSeconds` (0,010 s) divisées par l’échelle de vitesse du niveau ; un glissement au-dessus de la cible reprend une relâche.
  - Le plancher de relâche vaut `minimumPressure` (0,05) au niveau 1 et s’interpole linéairement jusqu’à `minimumPressureAtHighestLevel` (absent = `minimumPressure`) au niveau maximal. Une relâche bloquée sur ce plancher pendant `floorRelaxSeconds` (0,025 s) descend jusqu’à `minimumPressure` (surface glissante).
  - Le glissement utilisé pour les seuils est extrapolé de 2,5 pas pour compenser la latence. Toutes les durées sont en secondes, jamais en pas. Niveau 0 : pression 1, phases `Apply`.
  - État publié dans `PhysicsTelemetry.AbsModulator` (phase, nombre de relâches, instant de la dernière, profondeur du cycle, couple de freinage retiré par roue).
- **ABS et volant** : les cycles du modulateur n'agissent sur le volant que par les moments de pivot des forces longitudinales (`LongitudinalNm`) ; aucune impulsion n'est ajoutée au volant.
- **Antipatinage** (`driverAids.tractionControl`) : la demande de gaz est multipliée par une fraction réduite tant que le glissement de motricité des roues motrices dépasse la cible. Les télémétries `AbsBrakePressure` et `TractionTorqueFraction` exposent l’état.
- **Charge nominale** (`tires.frontModel.nominalLoadNewtons`, `rearModel`) : la sensibilité à la charge est relative à la charge nominale du pneu de l’essieu. Un pneu arrière plus gros, dimensionné pour une voiture à moteur arrière, perd ainsi moins de coefficient d’adhérence sous la même charge.
