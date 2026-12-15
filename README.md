# RacingGame

Prototype de course sur circuit en C#. Le cœur de simulation ne dépend d’aucun moteur de rendu ; le launcher (Avalonia) règle la partie ; le jeu (Godot .NET, ou Unreal) affiche l’image et transmet les entrées. Choisissez votre véhicule et votre circuit dans le launcher pour prendre le départ d’un tour chronométré sur asphalte.

## Lancer le jeu

- Installer **Godot .NET 4.7.2** et le **SDK .NET 10**. Les projets ciblent `net10.0` et le client utilise `Godot.NET.Sdk/4.7.2`.
- Lancer le **launcher** : `dotnet run --project src/RacingGame.Launcher` (pages Partie, Commandes, Retour de force ; le bouton de la page Partie démarre le jeu). [Launcher](src/RacingGame.Launcher/README.md)
- Le jeu seul : importer [`src/clients/RacingGame.Client.Godot/project.godot`](src/clients/RacingGame.Client.Godot/project.godot) dans l’éditeur Godot .NET et lancer avec **F5** ; il n’a pas de menu et rejoue la dernière partie (`SessionRequest`) ou celle de `--session`. Lancé seul, Échap met la partie en pause autonome. Lancé par le launcher (`--link`), Échap ouvre les réglages dans le launcher : [détail](src/RacingGame.Host/README.md#lien-avec-le-launcher).
- Le même circuit sous Unreal : choisir le moteur « Unreal » dans le launcher (éditeur 5.5 ou plus, variable `RACINGGAME_UNREAL` si besoin), puis lancer la partie. Le client Unreal reprend la requête de session et le lien ; son contenu s'importe avec `tools/unreal/import-content.ps1` ([client](src/clients/RacingGame.Client.Unreal/README.md)).
- Pour **rejouer** un replay (`.rgreplay`, produit par exemple par `--ai-lap … --record` du programme `RacingGame.DevTools`) : page Partie du launcher, ou `godot --path src/clients/RacingGame.Client.Godot -- --replay tour.rgreplay`. Le jeu retrouve le véhicule et le circuit de l’en-tête et refait le tour avec la vraie simulation : Espace pause, Page haut/bas vitesse (0,25× à 4×), Retour arrière ou R pour recommencer. Le retour de force reste inactif, aucun volant n’est nécessaire. [Détails et limites](docs/replay.md#rejeu-dans-le-client)
- Pour compiler depuis la racine du dépôt, utiliser `dotnet build RacingGame.sln`. La solution `src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.sln` se trouve à côté du projet Godot pour les outils .NET de l’éditeur et l’export.

Le client Godot utilise le moteur de rendu **Forward+**. La qualité graphique a quatre préréglages, **Bas**, **Moyen**, **Haut** (défaut) et **Ultra**, choisis dans le launcher ou par `--quality` ; `RenderQualitySettings` porte ce que chacun active. En Haut : FSR2 à l’échelle 1 (sans MSAA), SSAO, SSIL, SSR, glow léger (seuil HDR 1,2), ciel HDRI (Poly Haven, CC0, [détails](src/clients/RacingGame.Client.Godot/assets/sky/README.md)) avec repli sur le ciel procédural, nuages et brouillard volumétriques, flou de mouvement, ombres du soleil sur un atlas 8192 et ombres lointaines. Les réglages se trouvent dans `src/clients/RacingGame.Client.Godot/project.godot`, `RenderQualitySettings` et `WorldEnvironmentBuilder`. Cible : GPU de classe RTX 5060 Ti en 3440×1440 ; le coût de chaque poste de rendu se mesure avec `tools/godot/perf-ablation.ps1`.

Pour un exécutable, `tools/godot/export-godot.ps1` exporte le préréglage **Windows Desktop** (x86-64, modèles d’export Godot .NET de la version du projet) et copie les données de `content/` à côté de l’exécutable : elles restent hors du paquet. [Outils](tools/README.md#ressources-contenu-et-export) · [Configuration d’export](src/clients/RacingGame.Client.Godot/export_presets.cfg)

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
| **Échap** | Mettre le jeu en pause (décompte de reprise de 3 s). **Maj+Échap** quitte le jeu. Décidé par l’hôte. |
| **C** | Faire défiler les vues poursuite, capot et intérieure (si le véhicule la prend en charge). |
| **Pavé num. +** / **−** | Augmenter ou réduire le FOV de la vue intérieure (FOV vertical, même échelle que LMU, 49° par défaut). |
| **R** | Replacer la voiture sous l’arche de départ et réinitialiser la tentative. Le meilleur temps de la session est conservé. |
| **F7** | Afficher ou masquer la télémétrie du retour de force (HUD). |
| **F8** | Annoncer le réglage du retour de force au volant ; lancé par le launcher, le jeu se met en pause et ouvre la page Retour de force. |
| **F6** | Vue libre détachée de la voiture (vol libre), second appui pour revenir. Touches réaffectables dans le launcher |
| **F9** | Basculer la caméra libre (orbite ou vol libre autour de la voiture). [Caméra libre](src/RacingGame.Launcher/README.md#caméra-libre) |
| **F10** | Afficher ou masquer le hub de suspension. [Hub de suspension](src/RacingGame.Launcher/README.md#hub-de-suspension) |

Les autres actions n’ont pas de touche par défaut et s’affectent dans la page Commandes :

- réglages du cockpit (ABS, antipatinage, répartition de freinage, cartographies de pédale et de moteur, pages de l’écran du tableau de bord), mémorisés par véhicule : [réglages du cockpit](src/RacingGame.Launcher/README.md#réglages-du-cockpit-et-écran-du-tableau-de-bord) ;
- limiteur de vitesse de stand ;
- essuie-glaces : mode suivant ou précédent, un balayage ([modèle](src/RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement)) ;
- regarder à gauche, à droite ou derrière ;
- réglage du retour de force en roulant ; les autres réglages sont dans la page Retour de force.

La voiture calcule un couple de direction, affiché par la télémétrie du HUD avec le clavier comme avec un volant. L’envoi à une base DirectInput demande une activation explicite. [Mise en service et essais FFB](docs/force-feedback.md)

La voiture part avant la ligne (30 m à Sebring) ; le chrono se déclenche en la franchissant et suit le temps simulé. Les portes réparties le long de la boucle se valident dans l’ordre, vers l’avant, et empêchent de valider un tour en coupant le tracé. [Chrono et tentatives](content/stages/README.md#chrono-et-tentatives) · [Chronométrage](src/RacingGame.Session/StageTiming.cs)

Le HUD affiche la vitesse, le régime, le rapport engagé, le chrono, la progression et les points validés ; à l’arrivée, le temps de la tentative et le meilleur temps de la session. Une carte pneus en bas à droite présente la température et l’usure de chaque roue par 3 bandes × 8 secteurs, avec les moyennes et fenêtres optimales par essieu ; le dessin de chaque pneu reprend la forme du pneu 3D. [HUD](src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs) · [Modèle de pneus](docs/tire-model.md)

La caméra de poursuite, active au départ, s’écarte latéralement en dérive et élargit son champ avec la vitesse. La vue capot suit les mouvements de la carrosserie. En vue intérieure, les rétroviseurs de portière sont de vrais miroirs rendus en temps réel et le rétroviseur central affiche un reflet ou une caméra arrière selon le véhicule. [Caméra](src/clients/RacingGame.Client.Godot/Gameplay/ChaseCamera.cs) · [Vues et rétroviseurs](content/vehicles/README.md)

## Choisir ou créer un véhicule

Dans la page **Partie** du launcher, sélectionner un véhicule puis lancer la spéciale. Un curseur règle l’essence du véhicule (en litres, demi-plein par défaut) et un champ le poids du pilote (40 à 150 kg, 80 par défaut) ; ces choix fixent la masse au départ et sont remis par le reset. Le HUD affiche l’essence restante, en orange sous le seuil de réserve, et le moteur s’arrête à sec.

Le launcher découvre les packages dans `content/vehicles/<id>/vehicle.json` et les trie par `displayName` ; le projet Godot les voit sous `res://vehicles/` par une jonction (`tools/content/link-content.ps1`). Le lecteur commun valide les caractéristiques physiques et vérifie que `visual.scene` désigne un chemin relatif à l’intérieur du package. Le catalogue et le chargeur Godot acceptent les scènes .tscn et `.scn`. Ajouter un dossier avec un manifeste valide et sa scène suffit pour faire apparaître un véhicule au prochain démarrage. [Catalogue](src/RacingGame.Frontend/Content/VehicleCatalog.cs) · [Chargeur Godot](src/clients/RacingGame.Client.Godot/Vehicle/VehiclePackageLoader.cs)

| Package | Comportement et rendu |
|---|---|
| [`2024_porsche_992_gt3_r`](content/vehicles/2024_porsche_992_gt3_r/vehicle.json) | Porsche 911 GT3 R (992) : GT3 à propulsion avec carte d’appui, effet de sol et sensibilité à l’assiette. [Fiche](content/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md) |
| [`mercedes_amg_gt3`](content/vehicles/mercedes_amg_gt3/vehicle.json) | Mercedes-AMG GT3 Evo 2020 (modèle Sketchfab CC BY 4.0) : GT3 à propulsion, habitacle, essuie-glaces, tableau de bord gabarit `amg`, trois cartographies moteur. [Fiche](content/vehicles/mercedes_amg_gt3/SPECIFICATIONS.md) |
| [`porsche_992_gt3_cup`](content/vehicles/porsche_992_gt3_cup/vehicle.json) | Porsche 911 GT3 Cup (992) : voiture de coupe monotype à propulsion. [Fiche](content/vehicles/porsche_992_gt3_cup/SPECIFICATIONS.md) |

Dans `vehicle.json`, `physics.drivetrain` sélectionne la traction (`"fwd"`), la propulsion (`"rwd"`) ou la transmission intégrale (`"awd"`, valeur d’un manifeste qui omet ce champ). [Réglages de transmission](content/vehicles/README.md#caractéristiques-physiques)

Pour partir d’un fichier **Blender `.blend`**, préparer quatre pivots de roue séparés, exporter en GLB, puis créer la scène Godot et le manifeste dans un nouveau dossier sous `content/vehicles/`. Consigner les mesures, les sources et les estimations dans `SPECIFICATIONS.md`. Une scène de prévisualisation qui instancie `Main.tscn` et renseigne `VehiclePackagePath` permet d’essayer directement le package avec **F6**. [Guide Blender et fiche de spécifications](content/vehicles/README.md)

Les packages jouables définissent le centre de masse et les inerties, les suspensions et masses non suspendues par essieu, la raideur radiale des pneus et les courbes de freinage par surface. Chaque carrosserie possède ses volumes de collision et une calibration aérodynamique. [Guide de réglage des véhicules](content/vehicles/README.md#caractéristiques-physiques) · [Système aérodynamique](docs/aerodynamics.md)

## Spéciales importées

Le launcher découvre les dossiers sous `content/stages/`. Le jeu livre quatre circuits complets à tour chronométré : **Sebring International Raceway** (`sebring`), **Daytona International Speedway** (`daytona`), **Long Beach** (`long_beach`) et **Road Atlanta** (`road_atlanta`). [Architecture et comportement en jeu](content/stages/README.md#architecture-et-comportement-en-jeu) · [Sebring](content/stages/README.md#sebring-international-raceway) · [Daytona](content/stages/README.md#daytona-international-speedway) · [Long Beach](content/stages/README.md#long-beach) · [Road Atlanta](content/stages/README.md#road-atlanta) · [Import Assetto Corsa](content/stages/README.md#importer-un-circuit-assetto-corsa)[Import Assetto Corsa](content/stages/README.md#importer-un-circuit-assetto-corsa)

## Fichiers utilisateur

Chaque moteur a son dossier utilisateur : `%APPDATA%\RacingGame\godot` et `%APPDATA%\RacingGame\unreal` (racine déplaçable par `RACINGGAME_USERDATA`, `HostPaths`). Il contient les profils de commandes (`ProfileStore`, sous-dossier `controls/`) et, indépendants du profil actif, le FOV intérieur et le siège de chaque voiture (`VehicleSettingsStore`). À la création du dossier d’un moteur, les commandes d’un autre moteur y sont copiées. [Profils et fichiers](src/RacingGame.Launcher/README.md#profils-et-fichiers)

## Architecture

Le modèle physique, les règles de conduite et le chrono sont indépendants du moteur de rendu. `RacingGame.Physics` calcule le véhicule, `RacingGame.Session` pilote la simulation à pas fixe (1 000 Hz par défaut) et publie les états, `RacingGame.Host` compose la partie et expose l’image aux clients, qui la présentent. Contrôles, retour de force et audio sont des modules séparés, composés par l’hôte. Pour une première prise en main, lire la [vue d’ensemble](docs/ARCHITECTURE-GLOBALE.md). Voir [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) pour les modules, les règles, les threads, le flux d’une commande et les points d’extension, et [les fréquences](docs/force-feedback.md#fréquence-de-simulation-et-de-traitement) de simulation et de retour de force. La physique est décrite dans [src/RacingGame.Physics/README.md](src/RacingGame.Physics/README.md).

## Vérifier les changements

`tools/verify.ps1` enchaîne le contrôle de la documentation, la compilation, les scénarios headless (Release, répartis sur plusieurs processus) puis les tests Godot (`tools/godot/verify_*.gd`). `tools/verify-quick.ps1` l’enveloppe et n’affiche que les échecs, le nombre de contrôles réussis et les durées. Godot .NET 4.7.2 est pris dans `-GodotPath`, sinon `RACINGGAME_GODOT`, sinon `Godot_exe/`. [Options des scripts](tools/README.md#validation-du-dépôt)

```powershell
./tools/verify-quick.ps1                  # validation complète, sortie réduite aux échecs
./tools/verify-quick.ps1 -HeadlessOnly    # sans Godot
./tools/verify-quick.ps1 -ImportAssets    # importe d’abord les ressources
./tools/verify-quick.ps1 -Client all      # ajoute les contrôles Unreal
```

Le programme headless se lance aussi seul, avec le SDK .NET 10 ; `RG_ONLY` restreint la passe aux libellés qui contiennent un des fragments.

```powershell
$env:RG_ONLY = "pneu|architecture"
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles
```

Chaque contrôle affiche `PASS` ou `FAIL` et le processus renvoie un code non nul en cas d’échec. Le [catalogue des contrôles](src/RacingGame.Physics.Headless/README.md) relie chaque libellé à sa méthode et décrit les modes de diagnostic (châssis, traces et bancs du retour de force, aérodynamique), le [calibrage](docs/vehicle-calibration.md) (`--calibrate`, `--calibration-report`, `--stage <circuit> --lap <véhicule>`, tous dans `RacingGame.DevTools`) et l’enregistrement d’un tour du pilote virtuel (`--ai-lap … --record`, dans `RacingGame.DevTools`, voir [replay](docs/replay.md)). `--stages <dossier> --stage <id>` valide un autre package de circuit. Écrire les sorties dans `artifacts/<nom-de-tâche>/`. [Essais et export de la télémétrie](src/RacingGame.Physics/README.md#essais-et-télémétrie)

## Organisation du dépôt

| Emplacement | Rôle |
|---|---|
| `RacingGame.sln` | Solution de développement de tous les projets. |
| `content/` | Données communes du jeu, hors de tout projet de client : [véhicules](content/vehicles/README.md), [circuits](content/stages/README.md), [surfaces](content/surfaces/README.md), [végétation](content/vegetation/README.md). |
| `src/RacingGame.*` | Cœur sans moteur de rendu : `Physics`, `Session`, `AI`, `ForceFeedback`, `Controls`, `Controls.DirectInput`, `Audio`, `Audio.Fmod`, `Frontend`, façade `Host`. Rôle et dépendances de chacun : [modules](docs/ARCHITECTURE.md#modules). |
| `src/RacingGame.Host.Native/` | DLL NativeAOT et API C de l’hôte pour un client non .NET. |
| `src/RacingGame.Launcher/` | [Launcher](src/RacingGame.Launcher/README.md) Avalonia : partie, commandes, retour de force. |
| `src/clients/RacingGame.Client.Godot/` | Client Godot : scène, chargement des ressources, caméra, HUD et rendu. |
| `src/clients/RacingGame.Client.Unreal/` | [Client Unreal](src/clients/RacingGame.Client.Unreal/README.md), par l’API C. |
| `src/RacingGame.Physics.Headless/` | Programme de validation sans moteur de rendu ([catalogue des contrôles](src/RacingGame.Physics.Headless/README.md)). |
| `tools/` | [Outils](tools/README.md) : validation (`verify.ps1`, `verify-quick.ps1`), scripts Godot (`tools/godot/`), données (`tools/content/` : Blender, GLB, Assetto Corsa, aérodynamique), natif et Unreal. |
| `docs/` | [Vue d’ensemble](docs/ARCHITECTURE-GLOBALE.md), [architecture](docs/ARCHITECTURE.md), [physique](docs/PHYSICS.md), [pneus](docs/tire-model.md), [aérodynamique](docs/aerodynamics.md), [dégâts](docs/degats.md), [retour de force](docs/force-feedback.md), [calibrage d’un véhicule](docs/vehicle-calibration.md), [références de calibrage](docs/calibration-references.md), [replay](docs/replay.md), [intégration d’un circuit GLB](docs/integration-circuit-toolkit.md), [import Assetto Corsa](docs/import-circuit-assetto-corsa.md), [portage moteur](docs/portage-moteur.md), [contribution](docs/CONTRIBUTING.md), [plans](docs/plans/README.md). |
| `fmod/`, `Godot_exe/` | Bindings C# de FMOD (versionnés) ; DLL FMOD et console Godot .NET hors de Git, copiées par `tools/content/sync-assets.ps1`. |
| `artifacts/` | Sorties de diagnostic (traces, rendus), ignorées par Git. |
| `AGENTS.md`, `CLAUDE.md` | Règles de travail et de validation pour les agents ; détails par type de tâche dans [docs/regles-agents.md](docs/regles-agents.md). |
