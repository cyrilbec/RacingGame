# Prompt : parité du client Unreal

À coller dans une nouvelle session (Opus, effort medium).

```text
/write-plan finalisation complète du client Unreal (parité avec le client Godot)

## But
Établir de façon exhaustive ce qui manque à src/clients/RacingGame.Client.Unreal pour offrir toutes les
fonctionnalités de src/clients/RacingGame.Client.Godot, auditer la couche qui sert les deux clients
(RacingGame.Host, RacingGame.Host.Native, contenu commun, outils d'import), puis planifier la finalisation.
Cette session n'écrit aucun code de jeu.

## Référence
- Base : main LOCAL (le remote s'appelle `origin` ; noter le commit audité et comparer à `origin/main` après fetch si nécessaire).
  Noter le commit audité. Ne pas toucher aux modifications non commitées de l'arbre principal : les signaler.
- Godot évolue : les plans 60 (branche feature/sebring-finition) et 61 sont « Client Godot seul ».
  Les inventorier à part (« à rattraper après fusion »), avec leur état d'avancement.
- Les deux clients doivent rester utilisables en même temps.

## Sous-agents (autorisés et demandés)
Explore, haiku par défaut, sonnet pour shaders, matériaux et calculs de présentation ; un domaine par agent,
en parallèle, sans build ni moteur lancé. Chaque agent rend des lignes de matrice avec preuves
(fichier:ligne des deux côtés), sans extraits de code. La limite « 10 lignes » du skill ne vaut pas pour
ces lignes. Domaines proposés : voiture et habitacle ; piste, sols, végétation, bord de piste ; ciel, météo,
eau, post-traitement ; particules, traces, déformations ; caméras, HUD, rejeu, entrées, audio ; session,
options, launcher, lancement ; frontière et API C ; outils d'import, tests et vérifications.

## Exhaustivité : croiser sept sources, pas la seule mémoire des README
1. Fichiers Godot : tout .cs, .gdshader et .gd suivi par git est rattaché à au moins une ligne de la matrice.
   Le contrôler par script (liste git ls-files moins fichiers cités = vide).
2. Surface C# de l'hôte (HostCommands, HostSettings, HostControls, HostEvents, HostBuffers, SessionInfo,
   GameHost public, HostContent, catalogues) contre les exports et structures de rg_host.h.
3. Champs de rg_frame_view, rg_session_info, rg_vehicle_visual_info et route : écrits par l'hôte natif,
   lus par Godot (équivalent C#), lus par Unreal. Une présence de nom ne prouve pas un usage.
4. HostAction, HostEventKind et chaque entrée d'OptionCatalog (et chaque page du launcher) : l'option
   a-t-elle un effet quand le moteur est Unreal ?
5. Contenu : chaque clé de vehicle.json, stage.json et fichiers annexes de content/, pour toutes les voitures
   et tous les circuits : consommée par Godot, par Unreal, importée par tools/unreal ?
6. Comportements vérifiés : arguments de ligne de commande, tools/godot/*.ps1 et *.gd, scénarios
   « frontière », contre les tests RacingGame.* d'Unreal et tools/unreal.
7. Écarts déjà écrits : README des deux clients, docs/portage-moteur.md (sections 2, 3, 5), mentions
   « non porté », « Hors périmètre » et « Suite » des plans archivés 38, 44, 46, 49 à 55, 57 à 59.

## Pistes relevées au commit 11bc0ae (à confirmer, liste non limitative)
- Recherche par nom : environ 70 des 227 champs de rg_frame_view.h ne sont cités nulle part dans le C++
  Unreal : bloc FFB (télémétrie), moyeux de suspension, formes de pneu déformé, dégâts moteur et mécaniques,
  caméra libre, brake_light_on, backfire_active, une partie de weather.look.
- Surfaces utilisées par Godot sans export natif repéré : SetTireGeometry (sans elle, pas de déformation),
  Commands.Replay, SetTimeScale, SetFreeCamera, PresentFree, GroundHeight, SetViewer (écouteur audio),
  SetTelemetryVisible, tampon FfbTelemetry, Settings (rétroviseurs, mouvements de vue), DashboardLights.
- weather.look : champs nuls dans l'hôte natif sauf trois (portage-moteur.md).
- Sans équivalent évident côté Unreal : post-traitements (ombres de nuages, brume de chaleur, flou de
  mouvement, finition film, étalonnage), écrans amg et generic, LED du tableau de bord, peluche, caméra libre,
  contrôle du rejeu en jeu, SuspensionHubView, télémétrie FFB, ornières et dégâts à l'herbe, débris épars,
  objets de bord de piste, sondes de réflexion, relief lointain, occlusion cuite de la voiture.
- Les cartes Daytona, Imola, Long, Road et Sebring existent sur le disque ; les essais documentés portent
  surtout sur Imola et la 992 Cup : vérifier chaque circuit et chaque voiture.

## Audit de la couche commune (partie à part entière)
Constat de départ à vérifier, chiffrer et compléter :
- Points forts : un seul hôte ; dépendances à sens unique vérifiées ; rg_frame_view.h généré et contrôlé.
- rg_host.h et ses structures sont écrits à la main et ne couvrent qu'une partie de la surface C#.
- « frontière : champs consommés » et les contrôles « client » ne scannent que le client Godot : rien ne
  signale une fonctionnalité ajoutée à Godot et absente d'Unreal.
- Des calculs de présentation vivent dans le client Godot, ou ont été recopiés en C++ alors qu'ils existent
  dans Host (DriverBodyDynamics, WindowNetDynamics, état de surface de la carrosserie, nuages, budget de
  particules, gerbes forcées, écrans de bord, HUD), contre la règle « le client applique et ne calcule pas ».
- Le contrat de contenu est orienté Godot : model.tscn relu par RacingTscn, normalisation du modèle refaite,
  classement des matériaux reproduit en Python « comme Godot », végétation lue sous le projet Godot.
Pour chaque écart : fichiers, risque concret de divergence, remède (remonter dans Host, générer l'API C,
manifeste commun neutre, contrôle automatique de parité, ou duplication assumée), coût, et ordre par rapport
au portage. Dire si la couche doit être consolidée avant de porter, domaine par domaine.

## Livrable 1 : matrice docs/parite-clients.md (versionnée, destinée à rester à jour)
Une ligne par fonctionnalité observable : id ; domaine ; fonctionnalité ; preuve Godot ; preuve Unreal ;
état (porté, partiel, divergent, absent, sans objet justifié, à vérifier en jeu) ; ce qui manque précisément ;
dépendance (API C, Host, import, matériau) ; taille S/M/L ; modèle conseillé ; vérification possible
(scénario headless, test d'automatisation, essai à l'œil).
« Porté » exige du code appelé à l'exécution, pas seulement un fichier. Ajouter les fonctions propres à Unreal
(rendu de rejeu, génération d'images) et la synthèse chiffrée par domaine. Lister à la fin ce qui n'a pas pu
être établi.

## Livrable 2 : décisions, avant tout prompt de plan
Présenter la matrice résumée et l'audit, puis poser en questions groupées, avec recommandation :
parité à l'identique ou équivalent natif Unreal (rendu, post-traitement) ; paquet Unreal distribuable ;
cible de cadence et préréglage ; circuits et voitures exigés ; sort des travaux Godot des plans 60 et 61 ;
niveau de consolidation de la couche commune ; critère « client Unreal terminé ». Attendre les réponses.

## Livrable 3 : plan(s)
Selon les règles de docs/plans/README.md. Si le chantier dépasse un plan raisonnable : feuille de route de
plans ordonnés (dans contexte.md), le premier écrit en entier. Ordre par défaut : couche commune et contrôle
de parité ; écarts qui touchent la conduite ; import de tous les contenus ; rendu ; confort ; finalisation.
Chaque ligne non « porté » de la matrice est affectée à un plan ou explicitement écartée par l'utilisateur.

## Contraintes
- AGENTS.md et « Règles » de docs/ARCHITECTURE.md ; fréquences physique et FFB impératives.
- Jamais de suite headless complète ni de verify-quick, même en finalisation : contrôles ciblés.
- Aucune prise d'écran à ouvrir : le rendu est validé à l'œil par l'utilisateur, plan par plan.
- Si API C ou FrameView changent : version incrémentée, en-têtes régénérés, banc selon AGENTS.md.
- Un essai en jeu Unreal n'est demandé qu'après un ./tools/unreal/prepare.ps1 sans rien d'absent.
```
