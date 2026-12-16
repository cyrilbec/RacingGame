# Inventaire des contrôles de l’ancienne suite (plan 126, prompt 01)

**Attention (prompt 09) : 300 sites unitaires hors Physics, au-dessus de 70.**

Produit par `inventaire.py` (relançable) à partir de `controles-avant.txt` (763 libellés, lignes `LIST  <libellé>` de `RG_LIST=1`, sans `--bench`) et des registres. 731 sites, somme des `labels` = 763.

## Décomptes par catégorie et par cible

| Catégorie | Cible | Sites | Libellés |
|---|---|---|---|
| unitaire | AI | 12 | 12 |
| unitaire | Audio | 63 | 63 |
| unitaire | Controls | 10 | 10 |
| unitaire | ForceFeedback | 7 | 9 |
| unitaire | Frontend | 18 | 18 |
| unitaire | Host | 127 | 130 |
| unitaire | Physics | 179 | 194 |
| unitaire | Session | 63 | 63 |
| **unitaire** | total | **479** | **499** |
| architecture | test | 42 | 44 |
| **architecture** | total | **42** | **44** |
| reste | banc | 23 | 23 |
| reste | bout-en-bout | 7 | 7 |
| reste | natif | 22 | 22 |
| reste | simulation | 158 | 168 |
| **reste** | total | **210** | **220** |

Sites unitaires hors Physics : 300 (libellés : 305).

## Lots des sites unitaires de Physics

- Lot A : 88 sites, 97 libellés, registres : FfbPhysics, ImpactAudio, MateriauxNative, Powertrain, RecordingDamage, RolloverKerb, TerrainWildlife, Trackside.
- Lot B : 91 sites, 97 libellés, registres : Aero, AiOptimalReplay, Circuit, ControlsCockpit, DrivingSolver, FrontierePresentation, OptionsAndLink, RealtimeAdversaire, RubberSurface, SlopeSky, TireState, VisualWiper.

## Règles d’architecture et cible

Cible `test:<raison>` par défaut ; aucune ligne n’est `compilation:` ni `analyseur:` à ce stade (voir « Cas tranchés »).

- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereScenarios : frontière : accès directs du client (aucun jeton interdit, comparaison pure)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereScenarios : frontière : références du client (ProjectReference contre la liste attendue)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ContratHoteScenarios : contrat d'hôte : assemblage de données (aucune référence, types de données et interfaces s [tranché : réflexion sur l’assemblage du contrat ; « GameHost » n’y est qu’un nom de type]
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ContratHoteScenarios : contrat d'hôte : références des clients (fermeture des ProjectReference, interdits du cspr
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ContratHoteScenarios : contrat d'hôte : jetons interdits (contrat, client Godot, client factice, adaptateur)
- `test:réfléchit sur les assemblages, sans session` / ContratHoteScenarios : contrat d'hôte : interfaces implémentées (une seule implémentation sealed dans l'hôte) [tranché : réflexion sur les assemblages ; aucune session]
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ContratHoteScenarios : contrat d'hôte : aucune exception sans plan (ReadElsewhere et NotRead)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ContratHoteCompositionScenarios : contrat d'hôte : composition (racine chargée par nom, même identité de type, session ouver [tranché : charge la fabrique par nom et compare les identités de type]
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ContratHoteScenarios : contrat d'hôte : adaptateur natif (contrat seul, 60 exports, racine NativeAOT) [tranché : réflexion sur l’assemblage Host.Native et lecture du .csproj ; aucun appel natif, le marqueur n’est qu’un nom de type]
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / WallGroundScenarios : murs : grille (altitude au pied des murs : cas du contrat, long_beach égal à l'ancien calc
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereScenarios : frontière : launcher (aucun jeton de projet interdit, Host seule référence)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereScenarios : frontière : client image seule (aucun réglage, FMOD ni catalogue)
- `test:réfléchit sur les assemblages, sans session` / FrontiereSurfaceScenarios : frontière : surface de l'hôte (réflexion : aucun type de Physics, Session, Frontend dans u [tranché : réflexion sur les types exportés ; aucune session]
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereClientScenarios : frontière : champs consommés ({client.Name}) (chaque champ feuille de FrameView lu par son
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereCouvertureScenarios : frontière : couverture du contrat ({client.Name}) (chaque export de rg_host.h et chaque op
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereUnrealScenarios : frontière : client Unreal sans règle (aucun jeton supprimé, aucun fichier de contenu lu pa
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereGodotScenarios : frontière : client Godot sans fichier de contenu (aucun nom de content/ hors liste admise,
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereDoublonsScenarios : frontière : aucun client ne cite l'autre (aucune source Unreal ne nomme un fichier ou un t
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereDoublonsScenarios : frontière : formules en double (aucun littéral numérique caractéristique commun aux deux c
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereDoublonsScenarios : frontière : table de densité de l'herbe (taille du shader Godot et du matériau Unreal = Sc
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereParticulesScenarios : frontière : particules (rendus des deux clients alimentés par ParticleSpawns seul ; témoin
- `test:réfléchit sur les assemblages, sans session` / FrontiereVueCommuneScenarios : frontière : aucune exception transitoire (aucune valeur de table ne contient « transitoire
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / HoteCalculeScenarios : l'hôte calcule : Godot (aucune source ne cite un membre de IPresentationServices ni un ser
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / HoteCalculeScenarios : l'hôte calcule : Unreal sans port (pendule, pilote, filet, mesure de pneu, table de signau
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereConstantesScenarios : frontière : constantes de présentation (chaque constante lue par les deux clients, anciens
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereVueCommuneScenarios : frontière : champs lus par les deux clients (aucune exception de lecture lue par Unreal ho
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereVueCommuneScenarios : frontière : Godot lit les réglages de vue par la vue (aucun jeton de lecture hors vue dans
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereDegatsClientsScenarios : frontière : dégâts lus par tous les clients (bloc Damage, décisions en attente)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereDegatsClientsScenarios : frontière : dégâts des adversaires (non calculés par la session, documentés)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereSceneScenarios : frontière : réglages d'image par moteur (look.render : quatre circuits, bornes, clés absen
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereSceneScenarios : frontière : matrices de couleur (cas de référence, bornes, clés absentes, quatre circuits)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereMulticoucheTonScenarios : frontière : matrices de couleur sur les matériaux multicouches (calque RoadTone : shader G
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereSceneScenarios : frontière : équivalence scène de piste : matériaux et aspect (familles, look, passages cou
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereSceneScenarios : frontière : équivalence scène de piste : placement (hachages, herbe, plantes et bord de pi
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereSceneScenarios : frontière : équivalence scène de véhicule(œil du pilote, pivot du volant, nœuds de roue ; 
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereMateriauxScenarios : frontière : Godot ne lit pas materials_look.json (jetons hors liste justifiée, chaque prop
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereMateriauxScenarios : frontière : rôles de la description (listes égales aux anciennes expressions de Godot ; se
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereMateriauxScenarios : frontière : valeurs de la description (champs égaux aux valeurs de Godot ; sebring, sebrin
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereMateriauxScenarios : frontière : Unreal ne lit pas materials_look.json (tools/unreal/*.py)
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / FrontiereSceneVehiculeScenarios : frontière : scène de véhicule : données de model.tscn pour Unreal (dimensions cibles, grou
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ArchitectureScenarios : architecture : dépendances des projets [tranché : lit .csproj et sources de plusieurs projets ; « GameHost » n’y est qu’un nom de fichier ; RG0001 ne couvre que le graphe]
- `test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet` / ArchitectureScenarios : architecture : composants (dossier = espace de noms)

## Sites `reste` par raison

### simulation (158 sites, 168 libellés)

Raisons : marqueur c.Sebring ×31 ; marqueur RollingStart ×18 ; marqueur ScriptedDriver ×17 ; marqueur .rgreplay ×17 ; boucle de pas de 16000 ×11 ; boucle de pas de 8000 ×8 ; boucle de pas de 4000 ×5 ; boucle de pas de 12000 ×5 ; marqueur ReplayLapRecorder ×5 ; boucle de pas de 36000 ×5 ; boucle de pas de 20000 ×5 ; boucle de pas de 2400 ×4 ; boucle de pas de 3200 ×3 ; boucle de pas de 7200 ×2 ; boucle de pas de 160000 ×2 ; boucle de pas de 60000 ×2 ; boucle de pas de 24000 ×2 ; boucle de pas de 5600 ×2 ; boucle de pas de 3600 ×2 ; boucle de pas de 6000 ×2 ; boucle de pas de 3000 ×2 ; marqueur LoadStage ×1 ; boucle de pas de 48000 ×1 ; boucle de pas de 5000 ×1 ; marqueur LapDriver ×1 ; boucle de pas de 10000 ×1 ; boucle de pas de 4800 ×1 ; boucle de pas de 150000 ×1 ; boucle de pas de 40000 ×1.

- Aero : aérodynamique GT3 : rake, décrochage, roulis, braquage et saut
- Aero : aérodynamique active : DRS, reset, convergence et allocations
- Aero : aérodynamique : vol, écoulement transversal (563,5 N, vitesse limite 47,573 m/s,
- AiOptimalReplay : optimal : export piste (Sebring : nœuds du couloir Curbs, courbure intégrée 2π à
- AiOptimalReplay : Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à 
- AiOptimalReplay : Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identi
- AiOptimalReplay : Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à 
- AiOptimalReplay : Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identi
- Circuit : {stageId} : franchissements chronométrés et rejeu de la spéciale
- Circuit : gomme Sebring : carte de référence et distribution
- Circuit : Sebring : chemins, vibreurs, stands et tour à 400 Hz
- Circuit : IA : tour de Sebring piloté par le module d’IA
- Circuit : IA : continuité du braquage à Sebring (vibreurs et bosses compris)
- Circuit : fiche cible comportementale : tour de Sebring (Porsche 992, bandes estimées)
- Circuit : Sebring : vibrations de l’habitacle sur le premier vibreur en ligne droite
- Circuit : support de caméra capot : vibreur de Sebring
- ControlsCockpit : temps réel : zéro allocation sur le thread de simulation (session complète)
- ControlsCockpit : tableau de bord : signaux solveur, présentation et mémorisation ABS/TC
- ControlsCockpit : limiteur de vitesse de stand
- ControlsCockpit : cockpit : modulateur ABS à cycles (Mercedes-AMG GT3)
- ControlsCockpit : tableau de bord : signaux, point de passage optimal, limiteur de stand, carburan
- ControlsCockpit : cockpit : modulateur ABS à cycles (Porsche 992)
- ControlsCockpit : consommation de carburant et voyant de réserve
- ControlsCockpit : températures moteur et alarme
- ControlsCockpit : delta chrono par rapport à la meilleure spéciale
- DrivingSolver : composition de session : pilote, injection, rejeu et fabrique
- DrivingSolver : assemblage partagé de la piste et de la pose de départ
- DrivingSolver : terrain : requête par emprise identique au bit et majorant des hauteurs (sondes 
- FfbPhysics : Porsche 992 GT3 R : volant lâché sans oscillation entretenue à {kmh:F0} km/h
- FfbPhysics : Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le 
- FfbPhysics : Porsche 992 GT3 R : mesure de la voie physique de l’ABS (niveaux 2, 8, 12 et 0, 
- FfbPhysics : Porsche 992 GT3 R : ABS ressenti au volant (niveaux 2, 8, 12 et 0, arrêtée, 400,
- FfbPhysics : Porsche 992 GT3 R : FFB en physique pure, partition exacte du couple (latéral, v
- FfbPhysics : Porsche 992 GT3 R : garde de pureté du FFB, consigne = NominalGain × T + mécaniq
- FfbPhysics : Porsche 992 GT3 R : garde de pureté du FFB, linéarité des curseurs et consigne n
- FfbPhysics : Porsche 992 GT3 R : référence « physique seule » du FFB, rapport des écarts par 
- FrontiereClient : l'hôte calcule : équivalence (valeurs publiées = références du plan 79, session 
- FrontiereClient : frontière : client factice (ProbeClient : RacingGame.Host seul, 10 s en pluie, c
- FrontiereClient : frontière : adversaires (GameHost avec 3 adversaires : OpponentCount, SessionInf
- FrontiereClient : hôte : adversaires IA roulent (GameHost avec 2 adversaires et la capacité de con
- FrontiereClient : hôte : vue rejouée identique (session de pluie, deux adversaires, oiseaux, 600 i
- FrontiereClient : frontière : écrivain unique (chaque champ de premier niveau de FrameView a un se
- FrontierePresentation : fonctionnalités : désactivées (adversaires, eau, saisons, billes, oiseaux, audio
- FrontierePresentation : frontière : équivalence gomme et eau (textures publiées contre FoldRubber et Fol
- FrontierePresentation : frontière : équivalence entrées (actions, caméra libre, ancrages, pose affichée,
- FrontierePresentation : frontière : rejeu refusé au lancement (erreur rendue par la session, aucun proce
- FrontierePresentation : frontière : équivalence rejeu et catalogues (véhicules, spéciales, scène visuell
- FrontierePresentation : frontière : équivalence pilote et vue (torse, tête, angles et ViewMotionPercent 
- ImpactAudio : chocs de carrosserie : fenêtre, réfractaire, frottement, zones, 400 et 1000 Hz, 
- ImpactAudio : chocs de roue : butée, retombée, vibreur, réfractaire, 400 et 1000 Hz, allocatio
- ImpactAudio : rayon par essieu : hauteur de roue au repos, roue libre à 30 m/s, valeur par déf
- ImpactAudio : rayon par essieu : frontière (SessionInfo avant 0,3175, vitesse angulaire publié
- ImpactAudio : contrat des véhicules : chaque package se charge, se pose, accélère, freine, tou
- ImpactAudio : carrossage : poussée active en mode physicsModel (quatre voitures, ΔFy avec et s
- MateriauxNative : natif : rejeu à pas fixe (Porsche 992 Cup, Sebring, 20 s ; deux rejeux à 1/60 s 
- OptionsAndLink : options : livrée dans l'hôte (joueur, adversaires, rejeu)
- OptionsAndLink : lien : pause (Échap, FfbSettings, resume, couple nul, 0 octet par Tick)
- OptionsAndLink : lien : recommencer et quitter (restart, quit, ended)
- OptionsAndLink : lien : rupture (launcher détruit en PausedInLauncher)
- OptionsAndLink : lien : autonome (sans lien)
- OptionsAndLink : frontière : clavier de l'hôte (62 éléments, profil par défaut, HostOptions sans 
- OptionsAndLink : frontière : rejeu (Espace, PageUp, PageDown, Retour arrière)
- OptionsAndLink : frontière : caméra libre (W, Tab, bouton secondaire)
- OptionsAndLink : contrôles : télémétrie FFB (points publiés seulement HUD actif, 0 octet par Tick
- OptionsAndLink : contrôles : présentation (Transmission, GearDiagnostic, cadences)
- OptionsAndLink : frontière : refus de rapport (motif publié dans FrameView.GearDiagnostic et Host
- RealtimeAdversaire : franchissements chronométrés et reset de la spéciale
- RealtimeAdversaire : corridor et ordre des points de passage
- RealtimeAdversaire : trafic : contenu (joueur puis adversaires), nouvel essai et file pleine comptée
- RealtimeAdversaire : adversaires : solo identique (0 adversaire, liste vide, empreinte et état de la 
- RealtimeAdversaire : adversaires : charge sur circuit (31 adversaires, gomme et eau, 2 000 Hz, {wordi
- RealtimeAdversaire : adversaires parallèles : identiques au bit à la série (30 adversaires IA, circui
- RealtimeAdversaire : adversaires parallèles : identiques au bit à la série (31 adversaires IA dont un
- RealtimeAdversaire : adversaires : grille IA (5 adversaires à AiDriver derrière le joueur, 60 s, état
- RecordingDamage : enregistrement : tour du joueur rejoué à l'identique
- RecordingDamage : enregistrement : hôte (essai de plus de 0,5 s écrit sous replays/, rechargé avec
- RecordingDamage : Dégâts : mode dans le rejeu v3, version 2 refusée, mode transmis au solveur
- RecordingDamage : Dégâts : calibration Porsche (tour propre de Sebring mesuré sans verdict, à reca
- RecordingDamage : Dégâts : calibration Mercedes-AMG GT3 (tour propre de Sebring mesuré sans verdic
- RolloverKerb : glisse avant de se retourner : cercle de 35 m à vitesse croissante, inclinaison 
- RolloverKerb : glisse avant de se retourner : replay du joueur, IndyCar au virage 6 de Long Bea
- RolloverKerb : virage à grand rayon avec appui aéro (Porsche 992)
- RolloverKerb : virage à grand rayon avec appui aéro (Mercedes-AMG GT3)
- RolloverKerb : vibreurs : Porsche sur le premier vibreur en ligne droite de Sebring
- RolloverKerb : bosses : balayage de mesure (Porsche 992)
- RubberSurface : traces de glisse mode nouveau : voiture dont la saturation publiée est plafonnée
- RubberSurface : gomme : tour enregistré et rejoué
- RubberSurface : débris : retour sur piste et balayage
- RubberSurface : débris : adhérence en virage
- RubberSurface : gomme : adhérence en virage établi
- RubberSurface : autobloquant à rampes : virage lent en traction
- RubberSurface : pont bloque : virage a rayon constant
- RubberSurface : banc réel : {benchVehicle}
- SlopeSky : mode photo : optique et état
- SlopeSky : host : gamehost (Create, Start, 120 Tick, zéro allocation, Dispose sans thread, 
- SlopeSky : host : gamehost, peluche (volumes de contact renvoyés à chaque image : même état
- TerrainWildlife : dents : fréquence (pic à 74 Hz, amplitude, charge jamais nulle)
- TerrainWildlife : dents : volant (raie 74 Hz du moment de pivot)
- TerrainWildlife : dents : stabilité (volant droit 2 s)
- TerrainWildlife : dents : sans fichier (état identique au bit)
- TerrainWildlife : dents : allocation (0 octet par pas)
- TerrainWildlife : dalles : charge (raie 6,9 Hz, amplitude, charge jamais nulle)
- TerrainWildlife : dalles : stabilité (volant droit 3 s)
- TerrainWildlife : dalles : sans fichier (état identique au bit)
- TerrainWildlife : dalles : allocation du pas (0 octet par pas)
- TerrainWildlife : drainage : carte de Sebring (chargement, cuvettes, dévers)
- TerrainWildlife : eau sur la piste : bilan de masse, équilibre, cuvette, séchage, trajectoire des 
- TerrainWildlife : eau sur la piste : zéro allocation de Step et du passage des roues
- TerrainWildlife : oiseaux : allocation (20 groupes, 300 oiseaux, 32 voitures : 0 octet par Step + 
- TerrainWildlife : pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 
- TerrainWildlife : pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 
- TerrainWildlife : IA mouillée : Sebring I 50 (slick, pneus pluie), profil sec inchangé, couple au 
- TerrainWildlife : météo et rejeu : averse x20 enregistrée puis rejouée (solveur et eau), replay se
- TireState : thermique pneu : chauffe sur Sebring (départ à froid, 3 tours d'échauffement)
- TireState : température, pression, usure spatiale et allocations du modèle de pneu
- TireState : brosse parasite : pas d'alternance de Fx et Mz au-delà du pic (rampe et départs 
- TireState : émissions : roulage sec, blocage et ABS (Porsche 992)
- TireState : émissions : burnout à l’arrêt (Porsche 992)
- TireState : émissions : mouillé, vapeur et gerbe (Porsche 992)
- TireState : émissions : patinage mouillé, vapeur (Porsche 992)
- TireState : émissions : gravier et terre (Porsche 992)
- TireState : émissions : roue en l’air, reset, déterminisme et zéro allocation (Porsche 992)
- TireState : émissions : publication des compteurs (Porsche 992)
- TireState : plats de pneu : formation au blocage (Porsche 992)
- TireState : plats de pneu : valeurs livrées de la Porsche (blocage de 0,5 s et de 1,5 s)
- TireState : plats de pneu : zéro allocation par pas à 4 000 Hz (Porsche 992)
- TireState : plats de pneu : charge au roulement (Porsche 992)
- TireState : plats de pneu : ressenti au volant et dans l’habitacle (Porsche 992)
- TireState : mouvement caméra : hôte (décalage de pose par vue, intensité 0 au bit, habitacle
- TireState : peluche capybara : repos, virage, freinage, oscillation, fil détendu, vrille, co
- Trackside : barrières pneus : contacts et butée
- Trackside : barrières pneus : état partagé et reset
- Trackside : barrières pneus : empreinte sans configuration
- Trackside : mobiles bord de piste : sommeil réveil et snapshot
- Trackside : mobiles bord de piste : rupture et réinitialisation
- Trackside : mobiles bord de piste : empreinte sans configuration
- Trackside : mobiles bord de piste : GrilleIdentiqueBoucle
- Trackside : bord de piste : ConeProjete
- Trackside : bord de piste : PlotPercuteParRoue
- Trackside : bord de piste : PanneauCasseRapide
- Trackside : bord de piste : OptionCoupee
- Trackside : bord de piste : DebrisAbsentSansObjet
- Trackside : pilote Sebring : rejeu à 60 et 144 images/s
- VisualWiper : support de caméra capot : réponse, signes, bras de levier, moyenne d'image, robu
- VisualWiper : essuie-glaces : moteur, tringlerie, parking, intermittent, balayage, deux balais
- VisualWiper : essuie-glaces : frottement (repos, vitesse, adhérence-glissement, décollage, ind
- VisualWiper : essuie-glaces : données du moteur (rotor, courant, événements)
- VisualWiper : pare-brise mouillé : couverture, essuyage, décrochage par le vent, frottement de
- VisualWiper : pare-brise : eau poussée par les balais (charge, dépôt, traces, remplissage)
- VisualWiper : essuie-glaces : session physique (mode de la commande, balais publiés, file audi
- VisualWiper : pluie : son (silence au sec, niveau croissant, toit, déterminisme, gerbe des pne
- ImpactAudio : physique : V2 coin sans amortissement : périodes propres 346,43 et 55,05 ms (400
- ImpactAudio : physique : T12 post-pic continu : l'effort ne chute pas de 30 % en passant u = 1
- ImpactAudio : parc : compliance des silentblocs : pincement établi 0,014 rad, 63,2 % à 20 ms, 
- ImpactAudio : parc : états thermique conservatif : système isolé à 30 °C, Σ C T constant
- ImpactAudio : parc : états jante : G_j entre carcasse et jante, Σ C T conservé, jante vers l'a
- ImpactAudio : parc : monte diagonaux : carcasse plus souple (σ × 1/0,6), poussée de carrossage
- ImpactAudio : parc : IndyCar embrayage : recolle pédale relâchée après un patinage à pleine ch

### natif (22 sites, 22 libellés)

Raisons : marqueur Exports ×20 ; marqueur NativeHost ×2.

- MateriauxNative : natif : particules (rg_host_particle_spawns et rg_host_particle_looks contre Hos
- MateriauxNative : natif : champs au sol (kinds 2 et 3 de rg_host_copy_road_texture contre HostBuff
- MateriauxNative : natif : géométrie des pneus (rg_host_set_tire_points, enabled et rim_radius_mete
- MateriauxNative : natif : commandes du client (caméra, rejeu, vérifications et périphériques simul
- MateriauxNative : natif : longueur du porte-clés (keychain.length_meters contre SessionInfo.Keycha
- MateriauxNative : natif : description du véhicule : pneus déformés et porte-clés (keychain, tireDe
- MateriauxNative : natif : composition (NativeHost : Porsche 992 Cup sur Sebring, 240 images, doubl
- MateriauxNative : natif : API C (exports par pointeurs de fonctions : cycle, erreurs -1, -2, -3, j
- MateriauxNative : natif : informations de session (rg_host_session_info, égalités au bit près)
- MateriauxNative : natif : empreinte du solveur (Porsche 992 Cup, Sebring, 20 000 pas ; appel direc
- MateriauxNative : natif : requête de session (session_path, dernière partie, identifiants seuls, r
- MateriauxNative : natif : dossier et verrou (dossier Unreal, commandes copiées, owns_user_data)
- MateriauxNative : natif : souris et affichage (rg_host_notify_pointer, qualité, mode)
- MateriauxNative : natif : repère de route (rg_host_road_frame = RoadFrameAt sur Sebring, arguments
- MateriauxNative : natif : état de route (rg_host_road_overlay, textures, traces ; égalités au bit 
- MateriauxNative : natif : visuel du véhicule (rg_host_vehicle_visual = VehicleVisualInfo, chaînes 
- MateriauxNative : natif : ancrages de caméra (rg_host_set_anchors = HostCommands.SetAnchors, vue i
- MateriauxNative : natif : balais d'essuie-glace (rg_host_set_wiper_geometry avant le départ, blade
- MateriauxNative : natif : pare-brise (rg_host_set_windscreen, gouttes et film publiés sous la plui
- MateriauxNative : natif : description de scène (rg_content_describe_stage et _vehicle : JSON de Se
- MateriauxNative : natif : rôles, valeurs et vocabulaire de la description (JSON de rg_content_desc
- Trackside : bordpiste : table de liaison (rang, parent, famille, clip, liaisons)

### bout-en-bout (7 sites, 7 libellés)

Raisons : marqueur ProcessStartInfo ×4 ; marqueur NamedPipeServerStream ×1 ; marqueur NamedPipeClientStream ×1 ; marqueur Process.Start ×1.

- MateriauxNative : client de référence : liaison C (ctypes depuis les en-têtes seuls, tailles et of
- MateriauxNative : client de référence : couverture des vues (chaque feuille de la vue, de la sessi
- MateriauxNative : client de référence : API seule et besoins couverts (parties sec, pluie et rejeu
- MateriauxNative : natif : lien (link_name, hello unreal, pause_state 3, resume)
- OptionsAndLink : lien : protocole (aller-retour JSON, ligne inconnue ignorée, version 2 refusée)
- RubberSurface : autobloquant à rampes : manifeste
- SlopeSky : garde-fous : builds négatifs de G1 à G7 et témoins conformes

### banc (23 sites, 23 libellés)

Raisons : marqueur HeadlessEnvironment.Until ×12 ; marqueur RealtimePhysicsLoop ×11.

- ControlsCockpit : FFB : processeur injecté (runtime simulé, profil, repli)
- ControlsCockpit : runtime DirectInput : cadence configurée, statut et arrêt du travailleur
- ControlsCockpit : temps réel : zéro allocation du worker FFB
- ControlsCockpit : temps réel : zéro allocation de la boucle sur la minuterie réelle
- FrontiereClient : défaut de simulation : NaN injecté (boucle temps réel, retour de force nul en mo
- FrontiereClient : défaut de simulation : publié par l'hôte (un événement SimulationFault, Health.F
- MateriauxNative : natif : télémétrie FFB (rg_host_copy_ffb_telemetry contre HostBuffers.FfbTelemet
- MateriauxNative : natif : télémétrie FFB complète (rg_ffb_sample de 56 octets contre HostFfbPoint)
- OptionsAndLink : pause : couple (nul en Paused et Resuming, gain repart de 0, 0 octet par Tick)
- OptionsAndLink : lien : dialogue (hello, welcome, pid et poignées de fenêtre)
- OptionsAndLink : lien : options à distance (state, Set distant, id inconnu, réglage au volant)
- OptionsAndLink : lien : session liée (EngineSession à démarreur simulé)
- OptionsAndLink : contrôles : test d'effet (sortie simulée, arrêt, mode désactivé)
- RealtimeAdversaire : filtrage du reset et arrêt du thread temps réel
- RealtimeAdversaire : pause du chrono et reprise du couple au pas suivant
- RealtimeAdversaire : Rattrapage borné après un retard à 400 Hz
- RealtimeAdversaire : Cadence physique à 400 Hz : fenêtre stable entre deux lectures
- RealtimeAdversaire : Fréquence physique 2 000 Hz : lots de 2 pas, cadencement en temps virtuel, repla
- RealtimeAdversaire : fréquences configurées 400/800/1000/2000 Hz, temps, reset et pause
- RealtimeAdversaire : échelle de temps de la boucle : cadence proportionnelle, états identiques au pas
- RecordingDamage : vibrations des roues dans l’habitacle : filtre, file, rééchantillonnage, stéréo,
- RecordingDamage : vibrations des roues dans l’habitacle : configuration et réponse à la bosse de 3
- TerrainWildlife : preuve : mesure d'allocation exacte sous collectes forcées par un autre fil (GC 

## Cas tranchés

- Interprétation de « le plus haut » (cible unitaire) : le plus dépendant de l’ordre Physics < Session < AI, ForceFeedback < Controls, Audio, Frontend < Host ; un type de Host donne donc Host. Les types sont ceux du corps du site et des aides de la même classe, pas des classes appelées plus loin. À palier égal (Controls, Audio, Frontend), le dernier de l’ordre du contrat l’emporte et la `note` le dit.
- Un site de classe d’architecture qui ne lit aucun fichier et ne réfléchit sur aucun assemblage est `unitaire` (« lit des sources … sans exécuter de session »).
- Marqueur `Stopwatch` : `Stopwatch.Frequency` seul (conversion de ticks) n’en est pas un.
- Marqueur `RacingGame.Host.Native` : cherché hors des littéraux de chaîne.
- Marqueur « plus de 2 000 pas » : borne de boucle évaluée avec 400 Hz pour toute fréquence symbolique (`hz`, `Frequency`…), constantes et arguments littéraux des appels résolus ; une borne non évaluable est signalée dans `note` (« boucle de pas non évaluée »).
- Enregistrements délégués : `PhysiqueModeleScenarios`, `ParcCouverture`, `ParcIndyCar` (via `ImpactAudioChecks`) et `PowertrainBench` (via `RubberSurfaceChecks`) enregistrent par `run(...)` ; ils comptent comme sites de ce registre, avec la mention dans `note`.
- Les `c.Bench(...)` n’apparaissent pas dans `RG_LIST` et ne sont pas inventoriés.
- `classe` vaut `(corps en ligne)` quand le corps n’appelle aucune classe du projet Headless.
- Tranché : `contrat d'hôte : assemblage de données (aucune référence, types de don` → architecture test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet (tranché : réflexion sur l’assemblage du contrat ; « GameHost » n’y est qu’un nom de type)
- Tranché : `contrat d'hôte : interfaces implémentées (une seule implémentation sea` → architecture test:réfléchit sur les assemblages, sans session (tranché : réflexion sur les assemblages ; aucune session)
- Tranché : `contrat d'hôte : composition (racine chargée par nom, même identité de` → architecture test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet (tranché : charge la fabrique par nom et compare les identités de type)
- Tranché : `contrat d'hôte : 0 octet par Tick (session de la fabrique, client fact` → unitaire Host (tranché : exécute une session de la fabrique et mesure une allocation ; à porter hors parallélisme)
- Tranché : `contrat d'hôte : adaptateur natif (contrat seul, 60 exports, racine Na` → architecture test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet (tranché : réflexion sur l’assemblage Host.Native et lecture du .csproj ; aucun appel natif, le marqueur n’est qu’un nom de type)
- Tranché : `frontière : surface de l'hôte (réflexion : aucun type de Physics, Sess` → architecture test:réfléchit sur les assemblages, sans session (tranché : réflexion sur les types exportés ; aucune session)
- Tranché : `frontière : champs consommés : écrits par l'hôte (chaque champ feuille` → unitaire Host (tranché : sessions factices, aucune lecture de source ; la réflexion énumère les feuilles de FrameView)
- Tranché : `frontière : équivalence chargement véhicule(VehicleInfo contre Vehicle` → unitaire Host (tranché : charge un véhicule par l’hôte et compare à VehicleSpecs ; ne lit aucune source)
- Tranché : `frontière : équivalence chargement piste (longueur, points de contrôle` → unitaire Host (tranché : charge une piste par l’hôte et compare au cœur ; ne lit aucune source)
- Tranché : `frontière : équivalence tableau de bord (29 signaux et masque, identif` → unitaire Host (tranché : pilote le simulateur et compare les signaux ; la réflexion ne sert qu’à énumérer des champs)
- Tranché : `frontière : équivalence configuration et tableau de bord (essuie-glace` → unitaire Host (tranché : pilote le simulateur ; la réflexion ne sert qu’à énumérer des champs)
- Tranché : `frontière : équivalence réglages et menus (météo, gomme, simulation, i` → unitaire Host (tranché : deux hôtes sur des dossiers temporaires ; la lecture de fichiers compare des importations)
- Tranché : `architecture : dépendances des projets` → architecture test:lit des fichiers (sources, projets, en-têtes, JSON de contenu) autres que du C# compilé du projet (tranché : lit .csproj et sources de plusieurs projets ; « GameHost » n’y est qu’un nom de fichier ; RG0001 ne couvre que le graphe)

Sites unitaires à boucle non évaluée (à confirmer au portage) : 56.
