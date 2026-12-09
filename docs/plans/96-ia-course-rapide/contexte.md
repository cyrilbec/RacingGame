# Chantier « ia-course-rapide » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-08)

- **Symptôme** : en jeu, les adversaires restent immobiles (aucune capacité de conduite fournie hors des essais headless) ; ils roulent tous la même voiture, à l'axe de la piste, à 80 % fixe, ne voient pas les autres voitures et ne subissent que des dégâts visuels. Il n'y a ni format de course (tours, départ, classement, résultats) ni menu de course.
- **Demande** : IA au comportement le plus réaliste possible, force réglable de 80 à 100 % (curseur global du launcher, valeur par défaut des adversaires) ; course rapide avec menu dédié : adversaires choisis un par un (voiture, force).
- **Réussi si** : (mesurable) les chronos solo des IA respectent la loi de force à ±0,5 % et sont ordonnés ; une course à 12 voitures sur Sebring finit sans contact initié par une IA au départ, avec au moins un dépassement d'un plus lent, et au bit près deux fois de suite (séquentiel = parallèle) ; (en jeu) **Mercedes AMG GT3 / Sebring**, course rapide de 5 tours contre 11 IA de forces mêlées : départ aux feux, peloton qui s'étire selon les forces, dépassements propres, défense d'une seule manœuvre, classement et résultats cohérents, dans Godot et dans Unreal.
- **Priorité** : réalisme ; si le banc ne tient pas 31 IA, le nombre d'adversaires du menu est plafonné selon la mesure (choix de l'utilisateur).
- **Hors périmètre** : stands et arrêts, drapeaux (hors damier), pénalités (coupure, départ anticipé), course limitée en temps, départ lancé, adaptation de l'IA à ses propres dégâts au-delà de la régulation (abandon si bloquée), rejeu d'une course (les adversaires restent ignorés en rejeu), IA par apprentissage par renforcement.

## Choix validés par l'utilisateur (2026-12-08)

1. v1 : course en N tours, départ arrêté seulement.
2. Chrono de référence et données de l'IA **précalculés** par un outil, livrés dans `content/` ; rien n'est mesuré au lancement.
3. Curseur global « Force de l'IA » : simple valeur par défaut des adversaires (pas un plafond).
4. L'IA subit les dégâts comme le joueur (mode de dégâts de la session).
5. Essai de référence : Mercedes AMG GT3 / Sebring.
6. Affichage de course (HUD, résultats) dans **Godot et Unreal** dans ce chantier.
7. Approche du comportement : « comme les meilleures IA de simulation ».

## Faits établis (2026-12-08, sous-agents Explore)

- `HostOptions.OpponentCapability` n'est affecté que par les essais headless (`FrontiereClientScenarios`, `AiDriverScenarios.CapabilityOf` qui mesure `CalibrationScenarios.MeasureEnvelope` à la volée) : en production, `GameHost.AiOpponentFactory` rend des `ParkedDriver`.
- `OptimalLapSearch.Run` rend `OptimalLapResult` (`LineOffsets`, `SpeedScale`, `Pace`, `WarmupLaps`, `LapSeconds`…), non sérialisé ; seule entrée externe : `--ai-lap --ai-mode optimal` du headless.
- Pilotes : `PhysicsSession.AdvanceCore` → joueur, puis `AdvanceOpponents` (par index ou par grappes sur travailleurs si ≥ 4 adversaires, ordre équivalent), puis `CarContactSolver.Resolve` (sphères, joueur et adversaires). `DriverObservation` ne porte que l'état propre de la voiture : aucun pilote ne voit les autres.
- Adversaires : `DamageMode.VisualOnly` forcé (`SessionComposer.cs` ~74) ; `ChassisImpactDetector` ne lit que le joueur.
- Chrono : `StageTiming` pour le joueur seul ; `GridSpawns.Behind` (rangées de 2 tous les 8 m, ±2 m) place les adversaires derrière le joueur.
- Aéro : le sillage est physique (`AeroWake` dans `AerodynamicsModel`) : l'aspiration existe sans effet synthétique ; l'IA n'a qu'à s'en servir.
- Launcher : pages fixes (`MainWindow.axaml.cs` `PageList` ~33 : Partie, Commandes, Retour de force, Graphismes), pages sur mesure possibles (`ControlsPage`, `FeedbackPage`). Lancement : `MainWindow.Launch` → `ILauncherSession.Launch` → `EngineSession` (`BuildRequest`, `session-request.json` v1) → `HostOptionsMapping`. `VehicleOption` n'a pas d'identifiant (nom du dossier du manifeste) ; `StageOption(Id, DisplayName, HasRubberMap)` sans boucle/ouvert.
- Client : `FrameView` v18 (`OpponentView` = pose et roues, `StageView` pour le joueur), `SessionInfo` miroir natif écrit à la main (`SessionInfoBlock.cs`, `rg_host.h`), `rg_frame_view.h` généré. HUD Godot : `Gameplay/MinimalHud.cs` ; Unreal : `RacingHud.cpp`. Aucun écran de résultats.
- Contenu : 3 voitures (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`), 5 circuits en boucle (`daytona`, `imola_2024`, `long_beach`, `road_atlanta`, `sebring`) : 15 couples à précalculer.

## Option retenue

Modèle des IA de simulation sans apprentissage (rFactor 2, Assetto Corsa Competizione ; méthode décrite pour les robots TORCS/Speed Dreams, B. Wymann, *TORCS Robot Tutorial*, sections « Overtaking » et « Collision avoidance ») :
1. **Ligne et vitesses apprises hors ligne** par `OptimalLapSearch` (déjà au point), précalculées par couple voiture/circuit, avec la capacité mesurée et une **table de force** calibrée en boucle fermée.
2. **Pilote humain** : traits dérivés de la force et d'une graine (temps de réaction, dispersion du freinage et de la ligne, erreurs rares), aléa déterministe.
3. **Couche tactique à 20 Hz** sur un instantané du trafic au pas précédent : couloirs latéraux candidats (profils de vitesse calculés au chargement), coût temps + risque + changement, règle de la largeur de voiture, défense d'une seule manœuvre, suivi à écart minimal, départ aux feux.

Écartées :
- *Évitement seul* : ne dépasse pas, contraire au réalisme demandé.
- *Trajectoires recalculées en continu (MPC à chaque pas)* : coût CPU à 1000 Hz × 31 voitures et déterminisme parallèle difficile à prouver ; le gain sur des couloirs précalculés est faible.
- *Apprentissage par renforcement (type GT Sophy)* : entraînement massif hors de portée, non déterministe à vérifier, non réglable par une force.

## Décisions

- 2026-12-08 — **Loi de force** : temps au tour visé `T(s) = Tref · (1 + 0,35 · (1 − s))`, `s` ∈ [0,80 ; 1,00] (80 % → +7 %, 90 % → +3,5 %). La première proposition (`Tref / s`, soit +25 % à 80 %) rendait 80 % beaucoup trop lent face aux IA de simulation du commerce (quelques % d'écart sur leur plage). Constante unique `StrengthLaw.Gain` (0,35), à retoucher après l'essai en jeu.
- 2026-12-08 — Données IA : `content/stages/<stage>/ai/<vehicule>.json`, empreinte SHA-256 de `vehicle.json`, `stage.json` et de `AiTrackData.AlgorithmRevision` ; périmées = refusées (contrôle bloquant) ; écart de `SolverRevision` seul = `AVERT` (le solveur change souvent, les chronos peu).
- 2026-12-08 — Avant le vert, le frein de chaque voiture (joueur compris) est forcé à 1 : pas de départ anticipé possible, donc pas de pénalité.
- 2026-12-08 — Abandon : voiture qui n'avance pas de 10 m en 30 s de course, classée derrière les arrivées.
- 2026-12-08 — La pratique avec adversaires (page « Partie ») reste, avec la force globale ; seuls les véhicules qui ont des données pour le circuit y sont proposés.

- 2026-12-08 — Le chrono de référence et la ligne viennent du plan 97 (tour optimal par contrôle optimal et apprentissage, `.optimal.json`) : le prompt 03 calibre seulement la force et attend la fusion du plan 97. Budget commun de précalcul : 2 h.
- 2026-12-09 — Plan 98 (pneus thermiques, couvertures) fusionné dans `main` : les adversaires reçoivent déjà les `TireStartConditions` de la session (`SessionComposer`) ; le calibrage de la force part des couvertures, comme le tour de référence. Première exécution des prompts 01 et 02 (branche `feature/ia-course-rapide`) abandonnée : décision de l'utilisateur, plan repris de zéro sur `main`.

## Pré-mortem

- Le peloton se percute au premier virage → scénario « course IA : départ sans contact provoqué » (prompt 08) ; écart accru sur les 300 premiers mètres.
- L'IA réelle est plus lente que le calibrage solo → attendu en trafic ; la loi n'est vérifiée qu'en solo.
- Précalcul trop long → prompt 03 mesure le couple de référence avant de lancer les 15 ; budget réduit (`OptimalLapOptions`) s'il dépasse 20 min par couple.
- Données périmées après un réglage de voiture → contrôle « IA : données à jour » avec la commande de régénération dans son message.
- Coût CPU de 31 IA avec dégâts et trafic → banc (prompt 16), plafond `QuickRaceLimits.MaxOpponents` selon la mesure.
- Déterminisme parallèle cassé par l'instantané du trafic → instantané figé au début du pas, scénario séquentiel = parallèle.
- Une IA accidentée bloque la course → règle d'abandon.
