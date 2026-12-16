# Couverture des correctifs par le palier références (prompt 09)

Mesures autorisées par l'utilisateur (`contrat-couverture.md`). Rejeu : worktree temporaire frère détaché sur HEAD (194fb8b4), `git apply -R` du diff `parent..commit` limité à `src/RacingGame.{Physics,Session,AI,ForceFeedback,Host}` et `content`, puis `./tools/test.ps1 -Palier reference` (build Release de `tests/reference.slnf` compris) ; `-Palier unit` si les références passent. Chaque worktree est retiré par `tools/worktree-remove.ps1`. 12 tentatives sur les 52 lignes `rejouable=oui`, choisies parmi les correctifs de comportement physique (les correctifs d'hôte, de rendu et d'options n'ont pas de course de référence qui les observe).

**Résultat : 2 correctifs couverts sur 12 rejoués ; le seuil de 10 n'est pas atteignable.** Les 12 tentatives du contrat sont consommées, et 2 couvert + 4 `couvert-par-test` au plus font 6. Statut du prompt : `Bloqué (échec : couverture 2/10)`.

## Tableau

| commit | domaine | palier en échec | tests en échec | statut |
|---|---|---|---|---|
| 7f1201f4 | pneus | reference | 19 échecs dont 17 `Course_conforme_a_sa_reference` (b-sebring-vent-orage-gt3r, b-sebring-pluie-gt3r, a-traction-virage-cup, b-sebring-ia-gt3r ...), météo et rejeu, parc silentblocs ; première ligne d'écart : b-sebring-vent-orage-gt3r, 12 canaux hors tolérance, `x à t=1 s : obtenu 135.107 m, attendu 135.05, tolérance ±0.05` | couvert |
| 46c2be92 | suspension | reference | `aérodynamique : vol, écoulement transversal` (vitesse limite 46.6811 au lieu de 47.573, ε 0.05), `Course_conforme_a_sa_reference(b-sebring-adversaires-gt3r)` ; première ligne d'écart : 16 canaux, `x à t=3.9 s : obtenu 90.2051 m, attendu 90.1278, tolérance ±0.05` | couvert |
| 6da2edbd | pneus | aucun | aucun (références et unit passent) | exception:aucun échec |
| 0bf6417d | eau | unit seulement | `essuie-glace : repos, contact permanent sur la vitre, vent de travers, accélérations` | exception:unit seulement |
| 6653ecd5 | ffb | unit seulement | 4 échecs : `Porsche 992 GT3 R : le couple physique de l'avant annonce le sous-virage sur sec`, `retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h` (3 variantes) | exception:unit seulement |
| 38d775de | ia | aucun | aucun (références et unit passent) | exception:aucun échec |
| b1ad3853 | pneus | aucun (build) | `RubberBaselineLap.cs(19,38) CS1501` : l'inversion rend le Harness incompilable | exception:non:conflit (build) |
| f30df3eb | ffb | aucun | aucun (références et unit passent) | exception:aucun échec |
| 9406b190 | ffb | aucun | aucun (références et unit passent) | exception:aucun échec |
| b40b4d26 | ia | aucun | aucun (références et unit passent) | exception:aucun échec |
| caa03c17 | ffb | aucun (application) | `git apply -R` refusé : lignes modifiées depuis par des correctifs postérieurs | exception:non:conflit |
| 55338a72 | transmission | aucun (application) | `git apply -R` refusé : idem | exception:non:conflit |

Durée du palier références, build compris : 311 à 362 s par rejeu (4 min 53 s à 5 min 21 s de tests), soit au-dessus du critère de 2 minutes de la fiche (à signaler au prompt 12, sans correction ici).

## Sensibilité

`./tools/test.ps1 -Palier reference -Only Sensibilite` (lancé par l'utilisateur) : 3 tests, 0 échec. Une perturbation de ×1,01 de la rigidité latérale des pneus, de la masse et de l'appui fait dévier au moins une course. Tolérances resserrées : aucune ; aucun réenregistrement.

## Exceptions

Aucun test ciblé `couvert-par-test` ajouté : même quatre n'amèneraient le total qu'à 6 sur 10.

- 6da2edbd, 38d775de, f30df3eb, 9406b190, b40b4d26 : aucun test des paliers références ni unitaire n'échoue avec le correctif inversé. Les courses n'observent pas le chemin corrigé (état de tampon du pneu à l'instantané, pilotage sous vent d'orage, couverture de rejeu, base de temps de l'âge des points FFB, travailleurs d'adversaires).
- 0bf6417d, 6653ecd5 : seul le palier unitaire échoue (« unit seulement »).
- b1ad3853, caa03c17, 55338a72 : rejeu impossible (build ou application du diff inverse).
- 40 correctifs non rejoués (limite de 12 tentatives).

## Sites que le prompt 10 retirera

Provisoire : à confirmer après décision de l'utilisateur sur le seuil de couverture ; ne rien retirer avant.

- `course:` AeroChecks.cs : aérodynamique GT3 : rake, décrochage, roulis, braquage et saut -> a-aero-haute-vitesse-mercedes
- `course:` CircuitChecks.cs : $"{stageId} : franchissements chronométrés et rejeu de la spéciale" -> b-sebring-passages-cup
- `course:` CircuitChecks.cs : vent : IA par orage (tour complet de Sebring en Storm de travers, sans sortie ni abandon) -> b-sebring-vent-orage-gt3r
- `course:` CircuitChecks.cs : gomme Sebring : carte de référence et distribution -> b-sebring-echauffement-gt3r
- `course:` CircuitChecks.cs : Sebring : chemins, vibreurs, stands et tour à 400 Hz -> b-sebring-ia-gt3r
- `course:` CircuitChecks.cs : IA : tour de Sebring piloté par le module d’IA -> b-sebring-ia-gt3r
- `course:` CircuitChecks.cs : IA : continuité du braquage à Sebring (vibreurs et bosses compris) -> b-sebring-ia-gt3r
- `course:` CircuitChecks.cs : fiche cible comportementale : tour de Sebring (Porsche 992, bandes estimées) -> b-sebring-echauffement-gt3r
- `course:` CircuitChecks.cs : Sebring : vibrations de l’habitacle sur le premier vibreur en ligne droite -> b-sebring-ia-gt3r
- `course:` CircuitChecks.cs : support de caméra capot : vibreur de Sebring -> b-sebring-ia-gt3r
- `course:` ControlsCockpitChecks.cs : tableau de bord : signaux solveur, présentation et mémorisation ABS/TC -> a-freinage-abs-gt3r
- `course:` ControlsCockpitChecks.cs : limiteur de vitesse de stand -> a-limiteur-stand-indycar
- `course:` ControlsCockpitChecks.cs : cockpit : modulateur ABS à cycles (Mercedes-AMG GT3) -> a-freinage-abs-gt3r
- `course:` ControlsCockpitChecks.cs : tableau de bord : signaux, point de passage optimal, limiteur de stand, carburant et températures (Mercedes-AMG GT3) -> a-carburant-temperatures-mercedes
- `course:` ControlsCockpitChecks.cs : cockpit : modulateur ABS à cycles (Porsche 992) -> a-freinage-abs-gt3r
- `course:` ControlsCockpitChecks.cs : consommation de carburant et voyant de réserve -> a-carburant-temperatures-mercedes
- `course:` ControlsCockpitChecks.cs : températures moteur et alarme -> a-carburant-temperatures-mercedes
- `course:` ControlsCockpitChecks.cs : delta chrono par rapport à la meilleure spéciale -> b-sebring-ia-gt3r
- `course:` FfbPhysicsChecks.cs : $"Porsche 992 GT3 R : volant lâché sans oscillation entretenue à {kmh:F0} km/h" -> a-virage-limite-mercedes
- `course:` FfbPhysicsChecks.cs : $"Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le processeur n’ajoute plus rien) à {kmh:F0} km/h" -> a-virage-limite-mercedes
- `course:` FfbPhysicsChecks.cs : Porsche 992 GT3 R : mesure de la voie physique de l’ABS (niveaux 2, 8, 12 et 0, sec et mouillé) -> a-freinage-abs-gt3r
- `course:` FfbPhysicsChecks.cs : Porsche 992 GT3 R : ABS ressenti au volant (niveaux 2, 8, 12 et 0, arrêtée, 400, 800, 1 000 et 2 000 Hz) -> a-freinage-abs-gt3r
- `course:` FfbPhysicsChecks.cs : Porsche 992 GT3 R : référence « physique seule » du FFB, rapport des écarts par manœuvre (version actuelle contre physique seule) -> a-virage-limite-mercedes
- `course:` ImpactAudioChecks.cs : contrat des véhicules : chaque package se charge, se pose, accélère, freine, tourne, couple FFB borné -> a-depart-passages-gt3r
- `course:` ImpactAudioChecks.cs : carrossage : poussée active en mode physicsModel (quatre voitures, ΔFy avec et sans clés, anciennes clés refusées) -> a-cercle-35m-gt3r
- `retire:` OptionsAndLinkChecks.cs : gel : gel.txt égal au registre -> gel (ne vérifie que l'ancienne suite)
- `course:` RealtimeAdversaireChecks.cs : franchissements chronométrés et reset de la spéciale -> b-sebring-passages-cup
- `course:` RealtimeAdversaireChecks.cs : corridor et ordre des points de passage -> b-sebring-passages-cup
- `course:` RealtimeAdversaireChecks.cs : adversaires : grille IA (5 adversaires à AiDriver derrière le joueur, 60 s, états finis, 3 à plus de 450 m et toutes à plus de 300 m) -> b-sebring-adversaires-gt3r
- `course:` RecordingDamageChecks.cs : Dégâts : calibration Porsche (tour propre de Sebring mesuré sans verdict, à recalibrer ; atterrissage, écrasement frontal à 60 km/h) -> b-sebring-degats-mercedes
- `course:` RecordingDamageChecks.cs : Dégâts : calibration Mercedes-AMG GT3 (tour propre de Sebring mesuré sans verdict, à recalibrer ; frontal 60 km/h entre 0,20 et 0,45 m) -> b-sebring-degats-mercedes
- `course:` RecordingDamageChecks.cs : vibrations des roues dans l’habitacle : configuration et réponse à la bosse de 30 mm (Mercedes-AMG GT3) -> a-vibreurs-bosses-dalles-gt3r
- `course:` RolloverKerbChecks.cs : glisse avant de se retourner : cercle de 35 m à vitesse croissante, inclinaison sous 12° (quatre voitures) -> a-cercle-35m-gt3r
- `course:` RolloverKerbChecks.cs : glisse avant de se retourner : replay du joueur, IndyCar au virage 6 de Long Beach (commandes rejouées, inclinaison sous 12°) -> b-long-beach-virage6-indycar
- `course:` RolloverKerbChecks.cs : virage à grand rayon avec appui aéro (Porsche 992) -> a-cercle-35m-gt3r
- `course:` RolloverKerbChecks.cs : virage à grand rayon avec appui aéro (Mercedes-AMG GT3) -> a-virage-limite-mercedes
- `course:` RolloverKerbChecks.cs : vibreurs : Porsche sur le premier vibreur en ligne droite de Sebring -> b-sebring-ia-gt3r
- `course:` RolloverKerbChecks.cs : bosses : balayage de mesure (Porsche 992) -> a-vibreurs-bosses-dalles-gt3r
- `course:` RubberSurfaceChecks.cs : traces de glisse mode nouveau : voiture dont la saturation publiée est plafonnée à 1, mêmes règles (appui tenu sans trace, sortie large et roue bloquée marquent) -> a-traction-virage-cup
- `course:` RubberSurfaceChecks.cs : débris : retour sur piste et balayage -> a-vibreurs-bosses-dalles-gt3r
- `course:` RubberSurfaceChecks.cs : débris : adhérence en virage -> a-cercle-35m-gt3r
- `course:` RubberSurfaceChecks.cs : gomme : adhérence en virage établi -> a-cercle-35m-gt3r
- `course:` RubberSurfaceChecks.cs : autobloquant à rampes : virage lent en traction -> a-traction-virage-cup
- `course:` RubberSurfaceChecks.cs : pont bloque : virage a rayon constant -> a-cercle-35m-gt3r
- `course:` RubberSurfaceChecks.cs : $"banc réel : {benchVehicle}" -> b-sebring-ia-gt3r
- `retire:` TerrainWildlifeChecks.cs : filtre RG_ONLY : plusieurs fragments, casse ignorée, aucun contrôle retenu = échec -> gel (ne vérifie que l'ancienne suite)
- `retire:` TerrainWildlifeChecks.cs : preuve : mesure d'allocation exacte sous collectes forcées par un autre fil (GC concurrente désactivée) -> gel (ne vérifie que l'ancienne suite)
- `retire:` TerrainWildlifeChecks.cs : preuve : empreinte d'une sortie indépendante de la culture d'affichage -> gel (ne vérifie que l'ancienne suite)
- `course:` TerrainWildlifeChecks.cs : dents : fréquence (pic à 74 Hz, amplitude, charge jamais nulle) -> a-vibreurs-bosses-dalles-gt3r
- `course:` TerrainWildlifeChecks.cs : dents : volant (raie 74 Hz du moment de pivot) -> a-vibreurs-bosses-dalles-gt3r
- `course:` TerrainWildlifeChecks.cs : dents : stabilité (volant droit 2 s) -> a-vibreurs-bosses-dalles-gt3r
- `course:` TerrainWildlifeChecks.cs : dalles : charge (raie 6,9 Hz, amplitude, charge jamais nulle) -> a-vibreurs-bosses-dalles-gt3r
- `course:` TerrainWildlifeChecks.cs : dalles : stabilité (volant droit 3 s) -> a-vibreurs-bosses-dalles-gt3r
- `course:` TerrainWildlifeChecks.cs : drainage : carte de Sebring (chargement, cuvettes, dévers) -> b-sebring-pluie-gt3r
- `course:` TerrainWildlifeChecks.cs : pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Porsche) -> a-pluie-essuie-glace-gt3r
- `course:` TerrainWildlifeChecks.cs : pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Mercedes-AMG GT3) -> a-pluie-essuie-glace-gt3r
- `course:` TerrainWildlifeChecks.cs : IA mouillée : Sebring I 50 (slick, pneus pluie), profil sec inchangé, couple au volant sous 2 mm d'eau -> a-pluie-essuie-glace-gt3r
- `course:` TireStateChecks.cs : thermique pneu : chauffe sur Sebring (départ à froid, 3 tours d'échauffement) -> b-sebring-echauffement-gt3r
- `course:` TireStateChecks.cs : brosse parasite : pas d'alternance de Fx et Mz au-delà du pic (rampe et départs à froid) -> a-traction-virage-cup
- `course:` TireStateChecks.cs : émissions : roulage sec, blocage et ABS (Porsche 992) -> a-freinage-abs-gt3r
- `course:` TireStateChecks.cs : émissions : burnout à l’arrêt (Porsche 992) -> a-traction-virage-cup
- `course:` TireStateChecks.cs : émissions : mouillé, vapeur et gerbe (Porsche 992) -> a-pluie-essuie-glace-gt3r
- `course:` TireStateChecks.cs : émissions : patinage mouillé, vapeur (Porsche 992) -> a-pluie-essuie-glace-gt3r
- `course:` TireStateChecks.cs : émissions : gravier et terre (Porsche 992) -> a-vibreurs-bosses-dalles-gt3r
- `course:` TireStateChecks.cs : émissions : publication des compteurs (Porsche 992) -> a-freinage-abs-gt3r
- `course:` TireStateChecks.cs : plats de pneu : formation au blocage (Porsche 992) -> a-freinage-abs-gt3r
- `course:` TireStateChecks.cs : plats de pneu : valeurs livrées de la Porsche (blocage de 0,5 s et de 1,5 s) -> a-freinage-abs-gt3r
- `course:` TireStateChecks.cs : plats de pneu : charge au roulement (Porsche 992) -> a-cercle-35m-gt3r
- `course:` TireStateChecks.cs : plats de pneu : ressenti au volant et dans l’habitacle (Porsche 992) -> a-freinage-abs-gt3r
- `course:` TireStateChecks.cs : peluche capybara : repos, virage, freinage, oscillation, fil détendu, vrille, contacts, reproductibilité -> a-cercle-35m-gt3r
- `course:` TracksideChecks.cs : barrières pneus : contacts et butée -> b-sebring-ia-gt3r
- `course:` TracksideChecks.cs : barrières pneus : état partagé et reset -> b-sebring-ia-gt3r
- `course:` TracksideChecks.cs : bord de piste : ConeProjete -> a-depart-passages-gt3r
- `course:` TracksideChecks.cs : bord de piste : PlotPercuteParRoue -> a-depart-passages-gt3r
- `course:` TracksideChecks.cs : bord de piste : PanneauCasseRapide -> a-depart-passages-gt3r
- `course:` VisualWiperChecks.cs : support de caméra capot : réponse, signes, bras de levier, moyenne d'image, robustesse -> a-vibreurs-bosses-dalles-gt3r
- `course:` VisualWiperChecks.cs : essuie-glaces : moteur, tringlerie, parking, intermittent, balayage, deux balais, Off = passif -> a-pluie-essuie-glace-gt3r
- `course:` VisualWiperChecks.cs : essuie-glaces : frottement (repos, vitesse, adhérence-glissement, décollage, indépendance, sans allocation) -> a-pluie-essuie-glace-gt3r
- `course:` VisualWiperChecks.cs : essuie-glaces : données du moteur (rotor, courant, événements) -> a-pluie-essuie-glace-gt3r
- `course:` VisualWiperChecks.cs : pare-brise mouillé : couverture, essuyage, décrochage par le vent, frottement des balais sur vitre mouillée, séchage -> a-pluie-essuie-glace-gt3r
- `course:` VisualWiperChecks.cs : pare-brise : eau poussée par les balais (charge, dépôt, traces, remplissage) -> a-pluie-essuie-glace-gt3r
- `course:` VisualWiperChecks.cs : essuie-glaces : session physique (mode de la commande, balais publiés, file audio, 400 et 2000 Hz, replay) -> a-pluie-essuie-glace-gt3r
- `course:` VisualWiperChecks.cs : pluie : son (silence au sec, niveau croissant, toit, déterminisme, gerbe des pneus, crissement mouillé, balais sans broutement, runtime, allocation) -> a-pluie-essuie-glace-gt3r
- `course:` ImpactAudioChecks.cs : parc : IndyCar embrayage : recolle pédale relâchée après un patinage à pleine charge -> a-limiteur-stand-indycar

Exceptions acceptées : oui
