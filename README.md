# RacingGame

Prototype de course sur circuit en C# et Godot .NET. Le launcher (Avalonia) règle la partie ; le jeu Godot affiche l’image et transmet les entrées. Choisissez votre véhicule dans le launcher pour prendre le départ d’un tour chronométré sur asphalte.

## Lancer le jeu

- Installer **Godot .NET 4.7.2** et le **SDK .NET 10**. Les projets ciblent `net10.0` et le client utilise `Godot.NET.Sdk/4.7.2`.
- Lancer le **launcher** : `dotnet run --project src/RacingGame.Launcher` (pages Partie, Commandes, Retour de force ; le bouton de la page Partie démarre le jeu). [Launcher](src/RacingGame.Launcher/README.md)
- Le jeu seul : importer [`src/clients/RacingGame.Client.Godot/project.godot`](src/clients/RacingGame.Client.Godot/project.godot) dans l’éditeur Godot .NET et lancer avec **F5** ; il n’a plus de menu et rejoue la dernière partie (`SessionRequest`) ou celle de `--session`. Lancé seul, Échap met la partie en pause autonome. Lancé par le launcher (`--link`), Échap ouvre les réglages dans le launcher : [détail](src/RacingGame.Host/README.md#lien-avec-le-launcher).
- Le même circuit sous Unreal : choisir le moteur « Unreal » dans le launcher (éditeur 5.5 ou plus, variable `RACINGGAME_UNREAL` si besoin), puis lancer la partie. Le client Unreal reprend la requête de session et le lien ; son contenu s'importe avec `tools/unreal/import-content.ps1` ([client](src/clients/RacingGame.Client.Unreal/README.md)).
- Pour **rejouer** un replay (`.rgreplay`, produit par exemple par `--ai-lap … --record` du programme headless) : page Partie du launcher, ou `godot --path src/clients/RacingGame.Client.Godot -- --replay tour.rgreplay`. Le jeu retrouve le véhicule et le circuit de l’en-tête et refait le tour avec la vraie simulation : Espace pause, Page haut/bas vitesse (0,25× à 4×), Retour arrière ou R pour recommencer. Le retour de force reste inactif, aucun volant n’est nécessaire. [Détails et limites](docs/replay.md#rejeu-dans-le-client)
- Pour compiler depuis la racine du dépôt, utiliser `dotnet build RacingGame.sln`. La solution `src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.sln` se trouve à côté du projet Godot pour les outils .NET de l’éditeur et l’export.

Le client utilise le moteur de rendu **Forward+** pour la spéciale : SSAO (qualité haute), SSIL et SSR, glow léger (seuil HDR 1,2), ciel HDRI (Poly Haven, CC0, [détails](src/clients/RacingGame.Client.Godot/assets/sky/README.md)) avec repli sur le ciel procédural, MSAA 3D 4x (sans TAA, pour éviter le ghosting à grande vitesse), filtrage anisotrope 16x et ombres du soleil sur un atlas 8192 avec filtre doux élevé. Les réglages se trouvent dans `src/clients/RacingGame.Client.Godot/project.godot` et `WorldEnvironmentBuilder` (`WorldEnvironmentBuilder.cs`). Cible : GPU de classe RTX 5060 Ti en 3440×1440 ; non mesuré, à contrôler en jeu. Le préréglage **Windows Desktop** cible x86-64 et inclut les manifestes des véhicules, les données JSON et binaires des spéciales. Un export exécutable utilise les modèles d’export Godot .NET de la version du projet. [Configuration d’export](src/clients/RacingGame.Client.Godot/export_presets.cfg)

## Conduire la spéciale

Le clavier est le profil par défaut. Ouvrez la page **Commandes** du launcher pour affecter et calibrer un volant, des pédales, un frein à main ou une boîte en H. Les profils sont appliqués par l’hôte. [Guide des commandes](src/RacingGame.Launcher/README.md)

| Touche | Action |
|---|---|
| **↑** | Accélérer. La boîte gère les passages de rapports avant. |
| **↓** | Freiner. Maintenir la touche à très faible vitesse pour engager la marche arrière et reculer. |
| **← / →** | Braquer. L’angle maximal diminue avec la vitesse. |
| **Espace** | Actionner le frein à main sur les roues arrière. |
| **I** | Démarrer le moteur après un calage en boîte manuelle. Mettre la boîte au point mort ou enfoncer la pédale d’embrayage. |
| **V** | Maintenir pour demander l’aéro active sur les véhicules équipés. Touche du profil clavier neuf, modifiable dans Commandes. |
| **Cockpit (Porsche et Mercedes-AMG GT3)** | Aucune touche par défaut : ABS ±, antipatinage (TC) ±, répartition de freinage avant/arrière, cartographie de pédale (THR) ±, cartographie moteur suivante/précédente et page suivante/précédente de l’écran du tableau de bord s’affectent dans la page Commandes du launcher (voir [controls.md](src/RacingGame.Launcher/README.md#réglages-du-cockpit-et-écran-du-tableau-de-bord)). Le choix est mémorisé par véhicule. |
| **Limiteur de stand** | Aucune touche par défaut : l’action **Limiteur de vitesse de stand · basculer** s’affecte dans la page Commandes. Une notice du HUD annonce l’état ; **R** le coupe. |
| **Essuie-glaces** | Aucune touche par défaut : **Essuie-glace : mode suivant / précédent** (`Off` → `Intermittent` → `Low` → `High`, sans bouclage) et **Essuie-glace : un balayage** (un cycle depuis le repos) s’affectent dans la page Commandes ; le HUD annonce le mode. Le mode est conservé à la réinitialisation (**R**), l’IA et les fantômes restent en `Off`, un replay reproduit mouvement et son. Sans section `visual.wipers`, l’action est sans effet. |
| **Échap** | Mettre le jeu en pause (décompte de reprise de 3 s). **Maj+Échap** quitte le jeu. Décidé par l’hôte. |
| **C** | Faire défiler les vues poursuite, capot et intérieure (si le véhicule la prend en charge). |
| **Pavé num. +** / **−** | Augmenter ou réduire le FOV de la vue intérieure (FOV vertical, même échelle que LMU, 49° par défaut). |
| **R** | Replacer la voiture sous l’arche de départ et réinitialiser la tentative. Le meilleur temps de la session est conservé. |
| **F7** | Afficher ou masquer la télémétrie du retour de force (HUD). |
| **Réglage du FFB en roulant** | Aucune touche par défaut : les actions de réglage au volant (gain, etc.) s’affectent dans la page Commandes ; les autres réglages FFB sont dans la page Retour de force du launcher. |
| **F10** | Afficher ou masquer le hub de suspension (vues arrière, dessus et profil de la pose publiée par le solveur ; masqué par défaut, choix mémorisé au profil). [Commandes](src/RacingGame.Launcher/README.md#hub-de-suspension) |

La voiture calcule un couple de direction. Par défaut, le hub affiche ce couple et la consigne simulée avec le clavier ou un volant. L’envoi à une base DirectInput demande une activation explicite. Le réglage de force globale est sauvegardé dans le profil actif. [Mise en service et essais FFB](docs/force-feedback.md)

À **Imola**, la voiture part 30 m avant la ligne près du portique. Le chrono se déclenche en franchissant cette ligne. Les quatre portes réparties le long de la boucle se valident dans l’ordre, vers l’avant, et empêchent de valider un tour en coupant le tracé. [Manifeste d’Imola](content/stages/imola_2024/stage.json) · [Chronométrage](src/RacingGame.Session/StageTiming.cs)

Le chrono suit le temps simulé. Le HUD affiche la vitesse, le régime, le rapport engagé, le chrono, la progression et les points validés. Une carte pneus en bas à droite présente la température et l’usure de chaque roue par 3 bandes × 8 secteurs, ainsi que les moyennes et fenêtres optimales par essieu

- le dessin de chaque pneu reprend la forme du pneu 3D (écrasement, déport de l’empreinte, inclinaison du sol), grossie pour rester lisible. À l’arrivée, le HUD affiche le temps de la tentative et le meilleur temps gardé en mémoire pour la session. La caméra de poursuite est active au départ. Elle s’écarte latéralement en dérive et élargit son champ avec la vitesse. La vue capot suit les mouvements de la carrosserie et cadre la route vers l’avant. En vue intérieure, les rétroviseurs de portière du modèle (maillages `MIRROR_L/R`) sont de vrais miroirs rendus en temps réel et l’écran central (`MIRROR_C`) affiche une caméra placée à l’arrière de la carrosserie
- les commandes à maintenir **Regarder à gauche / à droite / derrière** (à affecter dans la page Commandes) tournent la tête ou passent à une caméra arrière. Une **caméra libre** (action « Caméra libre · basculer », F9 par défaut pour un nouveau profil clavier) permet d’inspecter la voiture à l’arrêt ou en roulant : orbite (clic droit + souris, molette, clic du milieu), vol libre (Tab, W/A/S/D physiques + clic droit), Fin (repère), Home (pose 3/4), Ctrl + molette (FOV)
- détail dans [controls.md](src/RacingGame.Launcher/README.md). [HUD](src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs) · [Modèle de pneus](docs/tire-model.md) · [Caméra](src/clients/RacingGame.Client.Godot/Gameplay/ChaseCamera.cs)

## Choisir ou créer un véhicule

Dans la page **Partie** du launcher, sélectionner un véhicule puis lancer la spéciale. Un curseur règle l’essence du véhicule (en litres, demi-plein par défaut) et un champ le poids du pilote (40 à 150 kg, 80 par défaut) ; ces choix fixent la masse au départ et sont remis par le reset. Le HUD affiche l’essence restante, en orange sous le seuil de réserve, et le moteur s’arrête à sec.

Le launcher découvre les packages dans `res://vehicles/<id>/vehicle.json` et les trie par `displayName`. Le lecteur commun valide les caractéristiques physiques et vérifie que `visual.scene` désigne un chemin relatif à l’intérieur du package. Le catalogue et le chargeur Godot acceptent les scènes .tscn et `.scn`. Ajouter un dossier avec un manifeste valide et sa scène suffit pour faire apparaître un véhicule au prochain démarrage. [Catalogue Godot](src/clients/RacingGame.Client.Godot/Vehicle/VehicleCatalog.cs) · [Chargeur Godot](src/clients/RacingGame.Client.Godot/Vehicle/VehiclePackageLoader.cs)

| Package | Comportement et rendu |
|---|---|
| [`2024_porsche_992_gt3_r`](content/vehicles/2024_porsche_992_gt3_r/vehicle.json) | GT3 à propulsion avec carte d’appui, effet de sol et sensibilité à l’assiette. |
| [`mercedes_amg_gt3`](content/vehicles/mercedes_amg_gt3/vehicle.json) | Mercedes-AMG GT3 Evo 2020 (modèle Sketchfab CC BY 4.0) : GT3 à propulsion, habitacle, essuie-glaces, tableau de bord gabarit `amg`, trois cartographies moteur. |

Dans `vehicle.json`, `physics.drivetrain` sélectionne la traction (`"fwd"`), la propulsion (`"rwd"`) ou la transmission intégrale (`"awd"`). Les anciens manifestes qui omettent ce champ gardent la transmission intégrale. [Réglages de transmission](content/vehicles/README.md#caractéristiques-physiques)

Pour partir d’un fichier **Blender `.blend`**, préparer quatre pivots de roue séparés, exporter en GLB, puis créer la scène Godot et le manifeste dans un nouveau dossier sous `content/vehicles/`. Consigner les mesures, les sources et les estimations dans `SPECIFICATIONS.md`. Une scène de prévisualisation qui instancie `Main.tscn` et renseigne `VehiclePackagePath` permet d’essayer directement le package avec **F6**. [Guide Blender et fiche de spécifications](content/vehicles/README.md)

Les packages jouables définissent le centre de masse et les inerties, les suspensions et masses non suspendues par essieu, la raideur radiale des pneus et les courbes de freinage par surface. Chaque carrosserie possède ses volumes de collision et une calibration aérodynamique. [Guide de réglage des véhicules](content/vehicles/README.md#caractéristiques-physiques) · [Système aérodynamique](docs/aerodynamics.md)

## Spéciales importées

Le launcher découvre les dossiers sous `content/stages/`. Le jeu livre une seule spéciale : **Imola 2024**, un circuit complet à tour chronométré. [Architecture et comportement en jeu](content/stages/README.md#architecture-et-comportement-en-jeu) · [Imola 2024](content/stages/README.md#imola-2024) · [Import Assetto Corsa](content/stages/README.md#importer-un-circuit-assetto-corsa)

## Fichiers utilisateur

Les profils de commandes sont dans `user://controls/controls-profiles.json`. Le FOV intérieur et le siège de chaque voiture sont dans `user://vehicle-settings.json`, indépendants du profil actif (détails dans [controls.md](src/RacingGame.Launcher/README.md)).

## Architecture

Le modèle physique, les règles de conduite et le chrono sont indépendants du client Godot. `RacingGame.Physics` calcule le véhicule, `RacingGame.Session` pilote la simulation à pas fixe (400, 800, 1 000 ou 2 000 Hz ; à 2 000 Hz, deux pas de 0,5 ms par échéance de 1 ms) et publie les états, `RacingGame.Client.Godot` les présente. Le retour de force est réglable de 360 à 1 000 Hz. Contrôles, retour de force et audio sont des modules séparés. Pour une première prise en main, lire la [vue d’ensemble](docs/ARCHITECTURE-GLOBALE.md). Voir [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) pour les modules, les dépendances, les threads, le flux d’une commande, le branchement d’un solveur et le rejeu. La physique est décrite dans [src/RacingGame.Physics/README.md](src/RacingGame.Physics/README.md).

## Vérifier les changements

Le script `tools/verify.ps1` enchaîne la validation C# (build, puis programme headless compilé en Release et réparti sur plusieurs processus en parallèle : environ 17 s) puis les tests Godot (`tools/godot/verify_*.gd` : commandes, retour de force, pneus, Imola). Il lit le chemin de Godot .NET 4.7.2 dans `-GodotPath` ou `RACINGGAME_GODOT`.

```powershell
./tools/verify.ps1 -GodotPath 'C:/chemin/vers/Godot_mono_win64_console.exe'   # validation complète
./tools/verify.ps1 -HeadlessOnly                                                # sans Godot
./tools/verify.ps1 -GodotPath ... -ImportAssets                                 # importe d’abord les ressources
```

Le [catalogue des contrôles Headless](src/RacingGame.Physics.Headless/README.md) relie chaque libellé `PASS` ou `FAIL` à sa méthode et aux assertions qu’elle couvre.

Depuis la racine du dépôt, lancer le programme de validation de la physique avec le seul SDK .NET 10.

```powershell
dotnet run --project src/RacingGame.Physics.Headless/RacingGame.Physics.Headless.csproj -- --vehicles content/vehicles
```

Les contrôles couvrent la dynamique du véhicule, les manifestes, la conduite, le chrono et le rejeu à plusieurs cadences de lecture. La validation de la spéciale couvre aussi les rayons, les pentes, les faces du maillage, le dégagement des décors, leurs collisions et le départ des quatre véhicules. Chaque contrôle affiche `PASS` ou `FAIL` et le processus renvoie un code non nul en cas d’échec. Le programme headless accepte aussi des modes de diagnostic : `--chassis metrics|cpu|queries`, `--ffb-trace <fichier>`, `--ffb-benchmark cpu|realtime`, `--aero verify`, `--ffb-replay trace.csv traitement.csv`, ainsi que `--calibrate <véhicule>` et `--stage <circuit> --lap <véhicule>` pour le [calibrage](docs/vehicle-calibration.md). `--ai-lap <véhicule> --stage <circuit> --record <fichier.rgreplay>` fait conduire un tour par le pilote virtuel et en écrit le [replay](docs/replay.md) (commandes seules, rejouées par re-simulation), `--replay-info <fichier>` en affiche l’en-tête. Écrire les sorties dans `artifacts/<nom-de-tâche>/`. [Catalogue des contrôles](src/RacingGame.Physics.Headless/README.md)

Pour une exécution autonome, fournir le dossier `vehicles` à côté de l’exécutable ou passer `--vehicles <dossier>` avec le manifeste de la Porsche. Les données physiques des spéciales sont copiées dans le dossier de sortie de .NET. `--stages <dossier> --stage <id>` permet de valider et rejouer un autre package. [Essais et export de la télémétrie](src/RacingGame.Physics/README.md#essais-et-télémétrie)

## Organisation du dépôt

| Emplacement | Rôle |
|---|---|
| `RacingGame.sln` | Solution de développement de tous les projets. |
| `src/clients/RacingGame.Client.Godot/` | Scène de démarrage, périphériques, caméra, HUD et rendu Godot. |
| `content/` | Données communes du jeu (véhicules, circuits, surfaces), hors de tout projet de client. |
| `content/vehicles/` | Véhicules jouables et guide de création. |
| `content/stages/` | Spéciales importées et guide Blender. |
| `src/RacingGame.Physics/` | Solveur, contrats, chargement JSON, requêtes du terrain et [documentation de la physique](src/RacingGame.Physics/README.md). |
| `src/RacingGame.Controls/` | Profils, calibration, résolution, capture et backend de commandes simulé. |
| `src/RacingGame.Session/` | Session à pas fixe, boucle temps réel, interpolation, aides à la conduite, parcours et chronométrage. |
| `src/RacingGame.AI/` | Pilote virtuel réutilisable avec n'importe quelle voiture et n'importe quel circuit ([documentation](src/RacingGame.AI/README.md)). |
| `src/RacingGame.Audio/` | Contrats, conditionnement des signaux et runtime audio indépendant de Godot et FMOD. |
| `src/RacingGame.Audio.Fmod/` | Adaptateur FMOD : événements Studio (moteur) et DSP Core des vibrations de roues. |
| `src/RacingGame.Physics.Headless/` | Programme de validation de la physique sans Godot. |
| `src/RacingGame.ForceFeedback/` | Traitement du couple de direction (filtre, gain, plafond). |
| `tools/` | Scripts de validation (`verify.ps1`, `verify-quick.ps1`), scripts Godot (`tools/godot/`, dont `verify_*.gd` et l’export `export-godot.ps1`), outils de données (`tools/content/` : Blender, GLB, aérodynamique), Unreal et natif. |
| `docs/` | [Architecture](docs/ARCHITECTURE.md), [physique](docs/PHYSICS.md), [contribution](docs/CONTRIBUTING.md), [retour de force](docs/force-feedback.md), [pneus](docs/tire-model.md), [aérodynamique](docs/aerodynamics.md), [calibrage d’un véhicule](docs/vehicle-calibration.md), [replay](docs/replay.md), [portage moteur](docs/portage-moteur.md). |
| `fmod/` | Bindings C# et DLL de FMOD Core. |
| `artifacts/` | Sorties de diagnostic (traces, rendus), ignorées par Git. |
| `AGENTS.md`, `CLAUDE.md` | Règles de validation et de travail pour les agents. |
