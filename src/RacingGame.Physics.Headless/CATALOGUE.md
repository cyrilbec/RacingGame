# Catalogue des contrôles headless

Fichier généré par `tools/headless-catalogue.ps1` ; ne pas modifier à la main.

## Suite

#### Surfaces, gomme et autobloquant

- traces de glisse : espacement, interruptions, roulement normal et file SPSC
- gomme : dépôt et rejeu
- gomme : tour enregistré et rejoué
- gomme : format, interpolation, adhérence et publication
- surfaces : catalogue, bornes et matériaux
- débris : retour sur piste et balayage
- débris : adhérence en virage
- débris : format et rejeu
- sol meuble : texture et chasse du retour de force (Porsche 992)
- surfaces : contamination et bilan de dépôt
- surfaces : freinage, virage, vibreurs et pneus sales (Porsche 992 à roue coulissante)
- gomme : déterminisme du solveur
- autobloquant à rampes : formule
- autobloquant à rampes : manifeste
- autobloquant à rampes : virage lent en traction
- banc réel : 2024_porsche_992_gt3_r
- banc réel : mercedes_amg_gt3

#### Calibrage réel

- banc réel : porsche_992_gt3_cup
- banc de limite : déterminisme, pneu synthétique, signes et mesures finies
- retour de force : ligne droite et arrêt sans vibration de la mécanique de direction (angle à ±1 pas de codeur, 2024_porsche_992_gt3_r)
- retour de force : ligne droite et arrêt sans vibration de la mécanique de direction (angle à ±1 pas de codeur, porsche_992_gt3_cup)
- retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h (base simulée, codeur, retard d'envoi, filtre 0/10/25 Hz, 2024_porsche_992_gt3_r)
- retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h (base simulée, codeur, retard d'envoi, filtre 0/10/25 Hz, mercedes_amg_gt3)
- retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h (base simulée, codeur, retard d'envoi, filtre 0/10/25 Hz, porsche_992_gt3_cup)
- cibles : fichiers valides, uniques, sourcés
- filtre RG_ONLY : plusieurs fragments, casse ignorée, aucun contrôle retenu = échec
- mode chantier : RunTuned rapporte sans échouer, Run échoue
- météo : échelle d'intensité, interpolation, préréglages, Random, validation, zéro allocation
- drainage : format RWB1, cuvette synthétique, pentes et repli
- drainage : carte d'Imola (chargement, cuvettes, dévers)

#### Météo et eau

- eau sur la piste : bilan de masse, équilibre, cuvette, séchage, trajectoire des roues, états initiaux, déterminisme
- eau sur la piste : coût de Step et zéro allocation (mesuré seul, hors lot parallel)
- adhérence mouillée : eau continue, freinage, virage, aquaplanage par roue, passage des roues, allocation
- aquaplanage gradué : λ croît entre 0,5, 1,0 et 2,5 mm d'eau (saturation)
- IA mouillée : Imola I 50 (slick, pneus pluie), profil sec inchangé, couple au volant sous 2 mm d'eau
- météo et rejeu : averse x20 enregistrée puis rejouée (solveur et eau), replay sec sans champ, composé inconnu refusé
- json : configuration, empreintes des véhicules, des surfaces et des spéciales (identiques avant et après le JSON généré)
- frontend : repères moteur (Godot, Unreal, Unity) : positions, directions, rotations, bits Godot et aller-retour
- frontend : caméra (cycle des vues, poursuite, convergence du lissage, FOV, zéro allocation)
- frontend : météo et gomme (extrêmes sec et pluie maximale, lissage monotone, bande droite de 100 m)

#### Frontend, hôte et frontière

- frontend : catalogues (véhicules et spéciales via DirectoryContentStore, identifiants et ordre)
- frontend : réglages (aller-retour JSON, fichier absent et JSON corrompu ramenés aux défauts, bornes)
- host : frameview (tailles, absence de référence, cas Unreal, ordre des roues, version, zéro allocation)
- host : gamehost (Create, Start, 120 Tick, zéro allocation, Dispose sans thread, empreinte au bit contre SessionComposer)
- architecture : dépendances des projets, code natif, types internes, sens solveur/présentation, taille des fichiers, conversions de repère
- frontière : accès directs du client (jetons interdits contre frontiere-acces.txt, comparaison pure)
- frontière : références du client (ProjectReference contre la liste attendue)
- frontière : surface de l'hôte (réflexion : aucun type de Physics, Session, Frontend dans une signature publique ; exception « plan 23 » : ControlsService)
- frontière : champs consommés (chaque champ feuille de FrameView écrit par l'hôte et lu par le client, chemin depuis le bloc ; session de 10 s)
- défaut de simulation : NaN injecté (boucle temps réel, retour de force nul en moins de 35 ms, Porsche 992)
- défaut de simulation : publié par l'hôte (un événement SimulationFault, Health.Faulted = 1)
- frontière : client factice (ProbeClient : RacingGame.Host seul, 10 s en pluie, collision, reset ; 0 octet par Tick et par lecture)
- frontière : adversaires (GameHost avec 3 adversaires : OpponentCount, SessionInfo.Opponents, poses finies, roues, 0 octet par Tick)
- hôte : adversaires IA roulent (GameHost avec 2 adversaires et la capacité de conduite : plus de 30 m depuis la grille en 5 s, 0 octet par Tick)
- frontière : équivalence chargement véhicule(VehicleInfo contre VehicleSpecs, zones de dégâts, pose de départ Godot, section visuelle)
- frontière : équivalence chargement piste (longueur, points de contrôle, grilles de gomme et d'eau, maillage de superposition, météo programmée, composé)
- frontière : équivalence caisse (vitesse angulaire et carrossage des roues, mouvement de caisse, drapeaux, hub, repli sans vitesse mesurée ; 600 images)
- frontière : équivalence tableau de bord (29 signaux et masque, identifiants jumeaux par réflexion, chrono, entrées ; 600 images)
- frontière : équivalence dégâts et essuie-glaces (poids de zone, becquet et aileron, quatre lames ; 200 images)
- frontière : équivalence configuration et tableau de bord (essuie-glaces, écrans, noms de pages ; Porsche et AMG)
- frontière : équivalence gomme et eau (textures publiées contre FoldRubber et FoldWater, taille et format, maillage prêt, Tick sans allocation)
- frontière : équivalence météo (aspect lissé, débit, tendance, état de piste en piste et hors piste, composé ; 3 chronologies, 20 s)
- frontière : équivalence caméra et rejeu (vues, siège, regard arrière, caméra libre en orbite et en vol, statut du rejeu)
- frontière : équivalence entrées (actions, caméra libre, ancrages, pose affichée, vitesse, rejeu, file d'événements, jumelles par réflexion ; 0 octet par appel)
- frontière : équivalence réglages et menus (météo, gomme, simulation, importation, réglages du véhicule, conditions de session, jumelles par réflexion)
- frontière : équivalence simulations (corps du pilote, peluche, filet de vitre, eau du pare-brise, voyants ; hachés des bits, 1 200 pas)
- frontière : équivalence rejeu et catalogues (véhicules, spéciales, scène visuelle, repère de Godot, verdicts de rejeu : exact, 2 avertissements, 2 refus, 5 erreurs)
- natif : composition (NativeHost : Porsche 992 Cup sur Imola, 240 images, double Dispose, échec de création sans thread résiduel)
- natif : API C (exports par pointeurs de fonctions : cycle, erreurs -1, -2, -3, journal)
- natif : touches (62 éléments clavier aux codes Godot 4, profil clavier par défaut)
- natif : informations de session (rg_host_session_info, égalités au bit près)
- natif : en-tête à jour (rg_frame_view.h régénéré en mémoire et comparé au fichier versionné)

#### Audio, pneus, suspension et solveur

- natif : empreinte du solveur (Porsche 992 Cup, Imola, 20 000 pas ; appel direct et export identiques, répétable)
- conditionnement audio, surfaces, file d’événements et resets
- audio FMOD Studio : bornes des paramètres, rupteur, rapport unique, glissement, bascule de caméra, manifeste Porsche
- audio FMOD Studio : manifeste de la Mercedes-AMG GT3 (banque, vibration d’habitacle, rôles, mappage sur son profil)
- carrossage du pneu : poussée, optimum de μ(γ), répartition sur 3 bandes, cohérence 400/4 000 Hz, zéro allocation (Porsche 992 à roue coulissante)
- cinématique de suspension : double triangle (parallélogramme, angles statiques, Ackermann, braquage induit, centre de roulis, leviers), dérivées, tables, zéro allocation
- cinématique intégrée : égalité sans bloc, manifeste et refus, guide vertical équivalent au guide coulissant (Porsche 992)
- cinématique intégrée : centre de roulis, transfert de charge géométrique et anti-plongée au freinage (Porsche 992)
- cinématique intégrée : conservation de l'énergie, cohérence 400/2 000 Hz, zéro allocation (Porsche 992)
- cinématique intégrée : direction par la crémaillère (pivot équivalent, Ackermann émergent, butée, partition du couple, zéro allocation) (Porsche 992)
- hub de suspension : instantané identique aux grandeurs du solveur (roue coulissante et double triangle), lecture sans effet (Porsche 992)
- cinématique des véhicules : points d'ancrage de la Porsche 992 (raideurs à la roue, assiette, période de caisse, roulis, plongée, couple au volant, braquage, contre la voie coulissante)
- cinématique des véhicules : points d'ancrage de la Mercedes-AMG GT3 (raideurs à la roue, assiette, période de caisse, roulis, plongée, couple au volant, braquage, contre la voie coulissante)
- carcasse du pneu : relaxation longitudinale, ressort-amortisseur latéral, cohérence 400/4 000 Hz, zéro allocation, défaut inchangé (Porsche 992)
- constantes physiques des pneus dans le manifeste : défauts à l’identique, surcharges, valeurs refusées
- contrat des véhicules : chaque package se charge, se pose, accélère, freine, tourne, couple FFB borné
- Empreinte du solveur au bit près : 2024_porsche_992_gt3_r, 400 et 1 000 Hz, dix manœuvres
- Empreinte du solveur au bit près : mercedes_amg_gt3, 400 et 1 000 Hz, dix manœuvres
- Empreinte du solveur au bit près : porsche_992_gt3_cup, 400 et 1 000 Hz, dix manœuvres
- pas léger : identique au bit à Step (dix manœuvres de l'empreinte, 400 et 1 000 Hz)
- session : pas léger identique au bit (joueur, 5 adversaires, essuie-glaces, 400, 1 000 et 2 000 Hz)
- révision du solveur : écriture refusée sans incrément (empreinte modifiée à révision égale)

#### IA et rejeu

- IA : couloir roulable (boucle, spéciale en ligne, matériaux autorisés)
- gomme : tour de référence le long d'un mur proche de l'axe
- IA : continuité du braquage (le volant ne fait pas d’à-coups au passage des nœuds de la ligne)
- IA : limites de piste (Strict, Curbs, Free, marge d’une demi-largeur de voiture) et coefficients de vitesse du profil
- IA : ligne au chrono (bornes du couloir, pente, boucle refermée, premier nœud d’une spéciale, déterminisme, plafond)
- IA : chrono optimal sur l’ovale (valide, jamais plus lent que le régulier, plus rapide, échauffement, rejeu exact)
- IA : chrono optimal sur la spéciale en ligne (valide, jamais plus lent que le régulier, plus rapide, rejeu exact)
- IA : chrono optimal, mêmes options et même tour (parallèle ou séquentiel, graine), budget et repli sur le tour régulier
- IA : chrono optimal en limites strictes (marge d’une demi-largeur de voiture, ligne et trajectoire dans le couloir)
- Replay : aller-retour d’écriture et de lecture, toutes les commandes au bit près
- Replay : taille bornée d’un flux de 160 000 pas qui varient à chaque pas
- Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Porsche 992)
- Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Porsche 992)
- Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Mercedes-AMG GT3)
- Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Mercedes-AMG GT3)
- Replay : fichiers tronqués, de signature ou de version fausse, altérés ou aux comptes incohérents refusés
- Replay : compatibilité (exact, avertissement, refus)
- enregistrement : tour du joueur rejoué à l'identique
- enregistrement : zéro allocation par pas
- enregistrement : réserve vide
- enregistrement : hôte (essai de plus de 0,5 s écrit sous replays/, rechargé avec un verdict Exact)

#### Dégâts

- Dégâts : zone automatique d'une sphère sans champ
- Dégâts : manifeste sans section (Damage == null)
- Dégâts : mode dans le rejeu v3, version 2 refusée, mode transmis au solveur
- Dégâts : choc frontal à 5, 30, 60 et 100 km/h (écrasement par zone, énergie dissipée bornée)
- Dégâts : glissade le long d'un mur et choc de coin avant gauche
- Dégâts : modes Off, VisualOnly et Full (trajectoire au bit près), reset, zéro allocation
- Dégâts : roues faussées, direction, rupture et fuite de pneu
- Dégâts : deux chocs frontaux successifs à 30 km/h (géométrie de collision écrasée, second contact plus tard)
- Dégâts : aéro, refroidissement et moteur (appui, eau sur 60 s, surrégime, casse, moteur serré, VisualOnly)
- Dégâts : tableau de bord damageWarning, force audio et réglage du mode
- vibrations des roues dans l’habitacle : filtre, file, rééchantillonnage, stéréo, fondu, robustesse, configuration, Porsche
- vibrations des roues dans l’habitacle : configuration et réponse à la bosse de 30 mm (Mercedes-AMG GT3)
- aérodynamique GT3 : loi quadratique, masses non suspendues et grip

#### Aérodynamique, calibrage et pneus

- aérodynamique GT3 : rake, décrochage, roulis, braquage et saut
- virage à grand rayon avec appui aéro (Porsche 992)
- virage à grand rayon avec appui aéro (Mercedes-AMG GT3)
- sondes de caisse au repos : aucune au contact (Porsche 992 et Mercedes-AMG GT3)
- vibreurs : Porsche sur le vibreur rapide d’Imola
- bosses : balayage de mesure (Porsche 992)
- échauffement de la bande au freinage et en virage (Porsche 992)
- courbes du modèle de pneu à brosses : Fy, Mz, glissement combiné (Porsche 992)
- angle de saturation selon la charge (Porsche 992)
- frontière du modèle de pneu : adaptateur à brosses à l’identique, modèle injecté pris en compte (Porsche 992)
- température, pression, usure spatiale et allocations du modèle de pneu
- émissions : burnout à l’arrêt (Porsche 992)
- émissions : mouillé, vapeur et gerbe (Porsche 992)
- émissions : patinage mouillé, vapeur (Porsche 992)
- émissions : gravier et terre (Porsche 992)
- émissions : roue en l’air, reset, déterminisme et zéro allocation (Porsche 992)
- émissions : publication des compteurs (Porsche 992)
- émissions : coût à 4 000 Hz (Porsche 992)

#### Émissions, plats et déformations de pneus

- plats de pneu : état, formation, absence de motif au roulement, lecture et validation
- plats de pneu : coût par pas à 4 000 Hz (Porsche 992, mesuré seul, hors lot parallel)
- plats de pneu : charge au roulement (Porsche 992)
- plats de pneu : ressenti au volant et dans l’habitacle (Porsche 992)
- interpolation entre publications espacées
- rejeu en pause : l'horloge de présentation et la rotation des roues s'arrêtent
- mouvement de caisse : repos, accélération et validité
- transmission et interpolation de la déflexion des pneus
- transmission du plat de pneu à la présentation
- émissions : transmission à la présentation sans interpolation
- émissions : conversion des compteurs en particules (reste, plafond, remise de référence)
- transmission et interpolation des déformations de pneus (contrat)
- déformations de pneus : estimateur à brosses pur
- déformations de pneus : publication du solveur (Porsche 992)
- déformations de pneus : moteur visuel seul (géométrie, invariants, continuité, gains, bornes, lissage)
- déformations de pneus : visual.tireDeformation du vehicle.json (bloc complet, absent, clé inconnue, bornes)
- déformations de pneus : contours du HUD (même Displace que le pneu 3D, magnification, bornes)
- réinitialisation de l’interpolation au changement d’essai
- mouvements de la tête du pilote : repos, freinage, virage, choc, bornes
- filet de vitre : repos, virage, oscillation, ondulation, bornes
- peluche capybara : repos, virage, freinage, oscillation, fil détendu, vrille, contacts, reproductibilité
- déformations de pneus : visual.tireDeformation du vehicle.json (Mercedes-AMG GT3)
- rétroviseur central : visual.centerMirrorMode (défaut mirror, camera lu, valeur invalide rejetée, Porsche = mirror)
- habitacle sombre : visual.cabinLighting (Porsche lue, absente = pas de sonde, défauts, valeurs invalides rejetées)
- peluche capybara : visual.keychain du vehicle.json (Porsche, absente, désactivée, surcharges invalides)
- rétroviseur central : visual.centerMirrorMode (Mercedes-AMG GT3 = mirror)

#### Caisse, habitacle, essuie-glaces et pare-brise

- habitacle sombre : visual.cabinLighting (Mercedes-AMG GT3)
- peluche capybara : visual.keychain et visual.nodes du vehicle.json (Mercedes-AMG GT3)
- essuie-glace : repos, contact permanent sur la vitre, vent de travers, accélérations
- essuie-glaces : moteur, tringlerie, parking, intermittent, balayage, deux balais, Off = passif
- essuie-glaces : frottement (repos, vitesse, adhérence-glissement, décollage, indépendance, sans allocation)
- essuie-glaces : données du moteur (rotor, courant, événements)
- pare-brise mouillé : couverture, essuyage, décrochage par le vent, frottement des balais sur vitre mouillée, séchage
- pare-brise : glissement des gouttes (vitesse, vent, mouvements de la caisse)
- pare-brise : eau poussée par les balais (charge, dépôt, traces, remplissage)
- pare-brise simulé : impacts
- pare-brise simulé : adhérence et gravité
- pare-brise simulé : traînée et écoulement
- pare-brise simulé : inertie et vibrations
- pare-brise simulé : coalescence
- pare-brise simulé : budget
- pare-brise simulé : film et sillages
- pare-brise simulé : balai
- essuie-glaces : session physique (mode de la commande, balais publiés, file audio, 400 et 2000 Hz, replay)
- essuie-glaces : son (silence, porte, tentative, borne, déterminisme, extérieur, sifflement, frottement, clac, allocation, audio.wipers, runtime)
- pluie : son (silence au sec, niveau croissant, toit, déterminisme, gerbe des pneus, crissement mouillé, balais sans broutement, runtime, allocation)
- essuie-glaces : audio.wipers du vehicle.json (Mercedes-AMG GT3, absente = silence, valeurs physiques exclues)
- essuie-glaces : visual.wipers du vehicle.json (Porsche, absente, 0 et 5 balais, champs inconnus, ancienne forme)
- essuie-glaces : visual.wipers du vehicle.json (Mercedes-AMG GT3 : deux balais, pivots WiperPivot et WiperPivot2)
- filtrage du reset et arrêt du thread temps réel
- pause du chrono et reprise du couple au pas suivant
- Rattrapage borné après un retard à 400 Hz
- Cadence physique à 400 Hz : fenêtre stable entre deux lectures
- Fréquence physique 2 000 Hz : lots de 2 pas, cadence temps réel, replays 2 000 et 400 Hz (Porsche 992)
- fréquences configurées 400/800/1000/2000 Hz, temps, reset et pause
- Fréquence FFB : ForceFeedbackRate, défaut, liste, rejets, fréquence effective et FollowsBatches
- Fréquence FFB : décimation à 360 Hz depuis 400 et 2 000 Hz (lots, moyenne, composante à 19 Hz)

#### Cadences, instantané, adversaires et collisions

- Fréquence FFB : débordement de la file, 36 lots sautés puis reprise
- Fréquence FFB : un lot par lecture, télémétrie identique au bit près
- échelle de temps de la boucle : cadence proportionnelle, états identiques au pas près (Porsche 992)
- franchissements chronométrés et reset de la spéciale
- corridor et ordre des points de passage
- instantané : écriture et lecture (StateWriter, StateReader, mode mesure, comparaison profonde)
- instantané : aller-retour au bit (Porsche 992, choc frontal, 1 000 pas après chargement)
- instantané : tous les champs (comparaison profonde du solveur chargé)
- instantané : piste et chrono (eau, gomme, StageTiming)
- instantané : zéro allocation (1 000 couples SaveState/LoadState)
- instantané : session avec deux adversaires (aller-retour au bit, taille)
- adversaires : solo identique (0 adversaire, liste vide, empreinte et état de la session)
- adversaires : voitures indépendantes (2 voitures à 200 m, empreinte de chacune égale à la voiture seule)
- adversaires : l'eau n'est avancée que par le solveur du joueur (AdvancesTrackState)
- adversaires : coût par voiture (0, 1, 5 et 15 adversaires, µs par pas, sans seuil)
- adversaires : charge à 31 adversaires (1 000 et 2 000 Hz, % du budget, sans seuil)
- adversaires : charge sur circuit (31 adversaires, gomme et eau, 2 000 Hz, réparti et en peloton, sans seuil)
- grappes : règle de fusion (six cas numériques)
- gomme et eau : portée d'accès (aucune cellule modifiée au-delà de AccessReachMeters)
- adversaires parallèles : identiques au bit à la série (31 adversaires IA, circuit, gomme et eau sous pluie, 2 000 Hz, 3 s)
- adversaires parallèles : 0 octet par lot (31 adversaires, 4 travailleurs)
- adversaires parallèles : défaillance au plus petit indice (adversaires 7 et 3 non finis, même message qu'en série)
- adversaires : grille IA (5 adversaires à AiDriver derrière le joueur, 60 s, états finis, 4 à plus de 500 m)
- collisions : choc frontal (10 m/s face à face, quantité de mouvement, séparation = e × approche, interpénétration)
- collisions : sans contact (à 200 m, identique au bit à voitures indépendantes)
- collisions : zéro allocation (5 voitures en contact)
- rampes clavier, marche arrière et délais au pas fixe

#### Commandes et transmission

- aide clavier selon la surface et fronts du volant
- direction clavier progressive à haute vitesse
- plage de rotation base et angle mécanique par véhicule
- calage moteur : rapport engagé, frein tenu, embrayage relâché, sans gaz (Porsche 992)
- changement de rapport au volant avec convertisseur
- commandes normalisées et transmission séquentielle
- rétrogradage séquentiel jusqu’au neutre et à la marche arrière
- transmission en H, diagnostic et reconnexion
- contrat du solveur natif : mesures de roue et couple de direction
- composition de session : pilote, injection, rejeu et fabrique
- assemblage partagé de la piste et de la pose de départ
- terrain : requête par emprise identique au bit et majorant des hauteurs (sondes de caisse)
- rejeu de la spéciale indépendant de la cadence de lecture

#### Retour de force

- Porsche 992 GT3 R : couple FFB au début de dérive du train arrière à 400 Hz
- Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur sec
- Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur mouillé
- Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 50 ms après +1° (gauche)
- Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 50 ms après +1° (droite)
- Porsche 992 GT3 R : composante longitudinale du freinage sans ABS nulle sans frein et active au-delà du glissement de saturation
- Porsche 992 GT3 R : composantes verticale et longitudinale immobiles voiture arrêtée
- Porsche 992 GT3 R : volant lâché sans oscillation entretenue à 50 km/h
- Porsche 992 GT3 R : volant lâché sans oscillation entretenue à 150 km/h
- Porsche 992 GT3 R : volant lâché sans oscillation entretenue à 250 km/h
- Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le processeur n’ajoute plus rien) à 50 km/h
- Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le processeur n’ajoute plus rien) à 150 km/h
- Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le processeur n’ajoute plus rien) à 250 km/h
- Porsche 992 GT3 R : mesure de la voie physique de l’ABS (niveaux 2, 8, 12 et 0, sec et mouillé)
- Porsche 992 GT3 R : ABS ressenti au volant (niveaux 2, 8, 12 et 0, arrêtée, 400, 800, 1 000 et 2 000 Hz)
- Porsche 992 GT3 R : FFB en physique pure, efforts longitudinaux (blocage, ABS, patinage) : contenu fréquentiel du couple physique à 400 Hz
- manifeste : la clé physics.steering.cues supprimée est refusée avec un renvoi à la spécification
- Porsche 992 GT3 R : FFB en physique pure, partition exacte du couple (latéral, vertical, longitudinal)
- Porsche 992 GT3 R : FFB en physique pure, alignement Mz(α) jusqu’à la limite avant
- Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (gauche)
- Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (droite)
- Porsche 992 GT3 R : garde de pureté du FFB, consigne = NominalGain × T + mécanique de direction
- Porsche 992 GT3 R : garde de pureté du FFB, linéarité des curseurs et consigne nulle à l’arrêt
- Porsche 992 GT3 R : référence « physique seule » du FFB, rapport des écarts par manœuvre (version actuelle contre physique seule)
- Porsche 992 GT3 R : composantes cohérentes entre 400 et 2 000 Hz
- traitement, rejeu et cycle de vie du retour de force
- FFB : processeur remplaçable (catalogue, repli, équivalence au bit)
- FFB : processeur injecté (runtime simulé, profil, repli)
- runtime DirectInput : cadence configurée, statut et arrêt du travailleur
- boucle pilote : retard des axes par l'image (mesuré seul, hors lot parallel)
- axes rapides : équivalence avec la résolution de l'image, canal sans allocation
- boucle pilote : retard des axes rapides (mesuré seul, hors lot parallel)
- axes rapides : priorités
- temps réel : zéro allocation sur le thread de simulation (session complète, mesuré seul, hors lot parallel)
- temps réel : zéro allocation du worker FFB (mesuré seul, hors lot parallel)
- temps réel : pire cas du retard à 1 000 Hz (mesuré seul, hors lot parallel)
- Fréquences temps réel par défaut : physique 1 000 Hz et FFB 360 Hz (mesuré seul, hors lot parallel)
- Fréquence FFB temps réel : 2 000/1 000 Hz un envoi par lot, 400/360 Hz sans lot sauté (mesuré seul, hors lot parallel)
- profils, affectations, calibration et reconnexion simulée
- contrôles : banque d'échantillons sans allocation
- réglages utilisateur par véhicule : FOV, siège, magasin et migration

#### Réglages, tableau de bord, cockpit et carburant

- commandes hors client : réglages du véhicule
- commandes hors client : commande de conduite
- tableau de bord : logique des LED, config invalide et config fictive
- tableau de bord : LED du package Porsche
- tableau de bord : écran amg, chrono et LED de la Mercedes-AMG GT3
- tableau de bord : écran gt3 de la 992 Cup
- tableau de bord : signaux solveur, présentation et mémorisation ABS/TC
- point de passage optimal selon la courbe de couple
- tableau de bord : seuils de l'état de piste et tendance de pluie
- limiteur de vitesse de stand
- tableau de bord : signal rainLight
- cockpit : niveaux d’aides, répartition de freinage et signaux
- cockpit : 992 Cup sans ABS ni TC
- cockpit : section cockpit, écran et chrono de la Mercedes-AMG GT3
- cockpit : ABS et antipatinage réglables (Mercedes-AMG GT3)
- cockpit : répartition de freinage (Mercedes-AMG GT3)
- cockpit : cartographie de pédale (Mercedes-AMG GT3)
- cockpit : cartographies moteur (Mercedes-AMG GT3)
- cockpit : signaux (Mercedes-AMG GT3)
- tableau de bord : signaux, point de passage optimal, limiteur de stand, carburant et températures (Mercedes-AMG GT3)
- cockpit : ABS et antipatinage réglables (Porsche 992)
- cockpit : répartition de freinage (Porsche 992)
- cockpit : cartographie de pédale (Porsche 992)
- cockpit : cartographies moteur (Porsche 992)
- cockpit : commandes, réglages par véhicule et transmission au solveur
- consommation de carburant et voyant de réserve
- essence : charge par défaut au demi-plein
- essence : FuelTankSpecs.At cohérent avec Combine
- essence : charge variable, pilote combiné et refus
- températures moteur et alarme
- delta chrono par rapport à la meilleure spéciale

## Spéciale imola_2024

- imola_2024 : 4940,4 m, 142682 triangles, chrono et rejeu
- gomme Imola : carte de référence et distribution
- IA : tour d’Imola piloté par le module d’IA
- IA : continuité du braquage à Imola (vibreurs et bosses compris)
- IA : chrono optimal d’Imola (ligne au chrono, apprentissage en boucle fermée, jamais plus lent que le tour régulier)
- Imola : vibrations de l’habitacle sur le vibreur rapide

## Spéciale sebring

- sebring : 5843,2 m, 663200 triangles, chrono et rejeu
