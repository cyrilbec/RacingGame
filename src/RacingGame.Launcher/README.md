# Launcher

`RacingGame.Launcher` (Avalonia, `WinExe`) est la seule interface d'avant-partie : un client de l'hôte comme un autre, sans règle propre (ne référence que `RacingGame.Host.Contract`, `RacingGame.Host.Contract.Launcher` et `RacingGame.Host.Loader`, charge la racine de composition `RacingGame.Composition` par son nom comme le client Godot (`LauncherHost`), paquets NuGet `Avalonia*` seulement, ni code natif ni lancement de processus ; vérifié : « frontière : launcher », « architecture : dépendances des projets »). Les bornes, défauts, visibilités, la capture des commandes, le réglage du retour de force et le lancement sont dans `Host` ([contrat de frontière](../../docs/ARCHITECTURE.md#frontière-client)).

- **Lancement** : `dotnet run --project src/RacingGame.Launcher`. Le bouton de la page **Partie** démarre le jeu (`SessionRequest` écrite par l'hôte, verrou de l'hôte).
- **Moteur** : la liste de la fenêtre propose Godot ou Unreal ; changer de moteur ferme le précédent et ouvre le dossier de l'autre. Pour Unreal, l'éditeur est cherché dans `RACINGGAME_UNREAL` (version non contrôlée), sinon dans la plus haute version `UE_5.x` ≥ 5.5 sous `Epic Games` (`EngineLaunch.FindUnrealEditor`). Sans éditeur, les champs du moteur restent vides.
- **Pages** : **Partie** (groupes `session`, `weather`, `car`, `view`, `render` et `simulation` du catalogue), **Commandes** (onglets **Affectations**, **Périphériques**, **Profils** et **Aperçu**, plus le panneau de capture `CapturePanel`), **Graphismes** (réglages de rendu par moteur : préréglage, réglages fins et effets ; les effets réservés à Godot n'apparaissent pas sous Unreal), **Retour de force** (réglages du profil, test d'effet), **HUD** (groupe `hud` : commandes, hub de suspension et pneus, voir [HUD](#hud)). **Réglages** (groupe `setup` : réglage mécanique de la voiture par circuit, voir [Réglages de la voiture](#réglages-de-la-voiture)). Les pages lisent le catalogue par `OptionReader` et se rafraîchissent à chaque révision.
- **Rejeu** : la ligne « Rejeu » de la page **Partie** choisit un fichier `.rgreplay` (**Choisir**, **Aucun**). `EngineSession.Launch` le vérifie par `HostReplays.TryPrepare` avant d'écrire la requête : un refus reste affiché dans la barre d'erreur, sans lancer le jeu.
- **Réglages** : le launcher enregistre ses propres choix (moteur, lancement) dans le sous-dossier `launcher` du dossier de données utilisateur, fichier **launcher-settings.json** (`LauncherSettings`), commun à tous les worktrees : au démarrage, des arguments ou un contenu qui visent un autre dépôt ou un chemin disparu reprennent les défauts du dépôt d'où le launcher tourne (`EngineLaunch.Reconcile`) ; les réglages du jeu sont ceux du catalogue d'options de l'hôte, un dossier par moteur ([profils et fichiers](#profils-et-fichiers)).
- **Lecture seule** : tant qu'un jeu tourne, il est seul écrivain de ses réglages. Partie liée, les réglages passent par lui ([pause en jeu](#pause-en-jeu)) ; hors lien, les pages se grisent. La page **Commandes** est inactive pendant qu'un jeu tourne, et la sortie FFB du launcher est suspendue (le volant n'est jamais ouvert par deux processus).

## Pause en jeu

Pour une partie lancée par ce launcher, Échap (ou l'action de réglage FFB du volant) fait passer le launcher devant le jeu, sur la page demandée : **Partie** pour Échap, **Retour de force** pour le volant. La fenêtre du launcher reste en plein écran, derrière le jeu après la reprise. Le jeu reste en pause, couple nul, et garde son volant. Le protocole (messages, états, lien rompu) est décrit dans la [page de l'hôte](../RacingGame.Host/README.md#lien-avec-le-launcher).

- **Réglable** : les pages **Partie** et **Retour de force** règlent les options du jeu à distance. Quand une valeur ne prend effet que plus tard, sa ligne le dit : « au prochain essai », « au prochain départ » ou « au prochain lancement ».
- **Hors partie** : **Commandes** (liaisons, profils, calibration), le test d'effet et la sortie FFB restent inactifs tant qu'un jeu tourne.
- **Boutons** : **Reprendre** (le jeu revient devant, puis décompte de 3 s), **Recommencer** (nouvel essai), **Nouvelle partie** (quitte le jeu, puis le relance avec la requête courante), **Quitter le jeu**.
- Sans lien (jeu lancé hors du launcher, ou lien rompu), le jeu garde sa pause autonome.

## Configurer les commandes de conduite

La page **Commandes** du launcher porte les liaisons, les profils et la calibration ; le jeu n’affiche que l’image. Chaque modification est appliquée et enregistrée aussitôt dans le profil actif. L’onglet **Profils** permet de choisir un profil, d’en créer un (**Nouveau**), de dupliquer ou de renommer le profil actif ; **Restaurer** y recharge les valeurs par défaut du profil actif (boîte, embrayage, liaisons, retour de force), nom conservé. **Restaurer cette commande**, dans le détail d’une action de l’onglet **Affectations**, ne remet que cette action. **Échap** (ou **Annuler**) annule la capture en cours.

## Configurer un montage à plusieurs périphériques

1. Branchez les périphériques. L’onglet **Périphériques** présente les entrées et les actionneurs disponibles. Dans **Affectations**, réglez le **Débattement du volant** (rotation totale de la base, butée à butée), de 180° à 2880°. Réglez la même plage dans le pilote constructeur (par exemple MOZA Pit House) : RacingGame enregistre cette valeur dans le profil, mais ne l’envoie pas à la base.
2. Dans **Affectations**, choisissez la **Boîte de vitesses** et l’**Embrayage**. Lancez l’**Assistant de configuration** pour avancer action par action ou sélectionnez directement une action. Pour un R12, un volant KS et un pédalier Simsonn, tournez la base pour la direction, utilisez les palettes du KS en séquentiel et actionnez séparément les pédales du Simsonn puis le frein à main. Les mêmes étapes fonctionnent avec les entrées de tout périphérique exposé au backend.
3. Relâchez les commandes pendant la mesure du repos, puis bougez l’axe ou appuyez sur la commande demandée. Si plusieurs entrées réagissent, comparez leurs jauges et choisissez celle à conserver.
4. Pour la direction, mesurez la butée gauche, le centre et la butée droite dans la plage active configurée sur la base. Le jeu convertit l’axe calibré en angle physique, puis adapte la commande à la limite de direction du véhicule sélectionné : chaque voiture atteint sa butée mécanique à la butée physique de la base. Il n’est pas nécessaire de recalibrer en changeant de voiture. Pour une pédale ou un frein à main, mesurez le repos et le maximum souhaité. Les zones mortes (début et fin) et l’inversion (**Inverser**) sont disponibles dans le détail de chaque axe. Une nouvelle calibration de direction n’applique aucune zone morte au centre (0 %, adapté aux bases direct drive) ; une calibration existante conserve sa valeur, modifiable dans le détail de l’axe.
5. Utilisez **Aperçu** pour tester les valeurs normalisées et les rapports demandés à l’arrêt. Si une commande réagit trop tôt, corrigez sa zone morte ou utilisez **Recalibrer** pour cette entrée.
   Une pédale (accélérateur, frein, embrayage) qui n’a pas varié depuis l’acquisition du périphérique reste au repos : certains pilotes renvoient une valeur périmée à mi-course. Elle n’est lue normalement qu’après un premier mouvement de son axe brut (`CommandGates.GatePedals`, [CommandGates.cs](../RacingGame.Controls/CommandGates.cs)).

Chaque action numérique accepte une affectation principale et une secondaire. Affectez séparément **Braquer à gauche** et **Braquer à droite** pour conserver un secours au clavier. Une commande numérique prend la priorité pendant l’appui. L’axe reprend au relâchement. Deux directions numériques opposées donnent une consigne centrée. Les raccourcis de caméra, de réinitialisation et des panneaux FFB sont également affectables. Une même entrée peut être réutilisée par deux actions dont les modes de transmission sont exclusifs.

## Transmission et embrayage

| Mode | Commandes |
| --- | --- |
| Automatique | Les lois de passage de la voiture sont conservées. Le profil clavier par défaut utilise la flèche bas maintenue pour la marche arrière. Une affectation de **Marche arrière** permet de basculer entre marche arrière et première à faible vitesse, accélérateur relâché. |
| Séquentielle | Affectez **Monter un rapport**, **Descendre un rapport**, **Point mort** et **Marche arrière**. Un appui tenu déclenche une seule demande. |
| Boîte en H | Affectez chaque cran. Pour un levier physique, choisissez **Cran maintenu**. En quittant le cran, la boîte demande le neutre. Pour une touche ou un bouton momentané, affectez aussi **Point mort**. Deux rapports maintenus distincts imposent le neutre. |

Choisissez l’embrayage manuel pour doser la prise avec une pédale. Un bouton ou une touche débrayent à l’appui et réembrayent progressivement au relâchement. L’embrayage assisté module aussi la prise au départ et protège le ralenti. En boîte en H avec une pédale analogique, vous pouvez accorder le régime à l’accélérateur avant d’engager le rapport inférieur. En spéciale, le HUD indique le rapport engagé et le motif d’un refus. Un profil peut garder des rapports de réserve pour ses autres véhicules.

Après un calage, mettez la boîte au point mort ou enfoncez l’embrayage à au moins 90 %, puis actionnez **Démarrer le moteur**. Le profil clavier par défaut affecte la touche **I** à cette action ; sur un autre profil, affectez-la dans l’onglet **Affectations**. Le moteur peut aussi repartir si la voiture roule assez vite pour l’entraîner avec un rapport engagé et l’embrayage en prise.

### Vue : champ de vision, siège, mouvements, rétroviseurs

Les actions **Augmenter/Réduire le champ de vision** règlent par pas de 1° le FOV vertical de la vue active : intérieure (10° à 100°, 49° par défaut, même échelle que Le Mans Ultimate) ou capot (10° à 100°, 72° par défaut, ou la valeur du manifeste du véhicule). Chaque vue garde son FOV, mémorisé par véhicule. Le profil clavier par défaut les place sur **Pavé num. +** et **−**. Les options **Champ de vision** et **Champ de vision du capot** de la page **Partie** (groupe `view`) règlent les mêmes valeurs ; **Champ de vision par défaut** les remet à leur défaut.

Sept actions règlent le siège du conducteur, sans affectation par défaut : **Siège : avancer / reculer** (1 cm, ±20 cm), **monter / descendre** (0,5 cm, ±10 cm), **Regard : lever / baisser** (0,5°, ±10°) et **réinitialiser**. Le décalage est mémorisé par véhicule ; l’option **Siège par défaut** le remet à zéro. Le siège ne concerne que la vue intérieure ; un message bref du HUD confirme chaque changement.

**Mouvements de la vue cockpit** : en vue intérieure, la tête du pilote bouge selon les accélérations de la voiture (avance et pique au freinage, recule à l’accélération, part vers l’extérieur et s’incline vers l’intérieur en virage, tressaute sur les chocs verticaux), retenue par les harnais ; les sangles de l’épaule du harnais suivent le buste (60 % du mouvement de la tête), même vues de l’extérieur. L’option **Mouvements de vue** (%) de la page **Partie** règle l’intensité par véhicule : 100 % par défaut, 0 % pour une vue fixe, jusqu’à 200 %. Elle est enregistrée avec le FOV et le siège.

**Rétroviseurs** : réglés par défaut sur la vue du pilote (le rayon de l’œil de repos est renvoyé droit vers l’arrière). La page **Partie** a deux champs par rétroviseur (gauche, droit, central en mode reflet seulement), **lacet** et **tangage** (±15° de vitre, 0,5° par pas, par véhicule ; + = vers la droite / vers le haut), et pour le gauche et le droit une case **réglé** qui choisit entre « Par défaut » (visée automatique, plus le décalage fixe du véhicule pour le central) et « Réglé », où les champs s’ajoutent à cette visée. Leurs valeurs sont conservées d’un mode à l’autre. **Rétroviseurs par défaut** remet les trois en « Par défaut » avec des valeurs nulles. Pas d’action clavier ni volant.

Trois actions à **maintenir**, sans affectation par défaut, orientent le regard : **Regarder à gauche** et **Regarder à droite** orientent la tête vers le centre du rétroviseur extérieur de ce côté (cap et inclinaison calculés depuis l’œil ; 80° en l’absence de rétroviseur ; vues intérieure et capot, transition lissée) ; **Regarder derrière** place la caméra à l’arrière de la carrosserie, tournée vers l’arrière, dans toutes les vues. « Derrière » l’emporte sur les côtés ; gauche et droite maintenus ensemble s’annulent. Au relâchement, la vue précédente revient.

**Ressenti de la vue** (page **Partie**, groupe `view`, réglages communs à tous les véhicules) : **Volant virtuel : angle du volant physique** (volant réel seulement), **Extrapolation courte de l'image** (8 ms au plus, désactivée par défaut), **Regard vers le virage** et **Stabilisation de l'horizon** (0 % par défaut, vues habitacle et capot). **Champ de vision calculé** : renseignez le nombre d'écrans, la diagonale, le rapport largeur / hauteur et la distance de l'œil ; le champ de vision vertical réel (2·atan(h / 2d)) s'affiche, l'angle des écrans latéraux d'un triple écran est indicatif, et **Calculer le champ de vision** l'applique à la vue habitacle (le curseur **Champ de vision** reste réglable à la main). **Suivi de tête OpenTrack** : désactivé par défaut, écoute UDP sur 127.0.0.1 (port 4242), trois inversions d'axe, action **Suivi de tête : recentrer** à affecter.

### HUD

La page **HUD** (groupe `hud` du catalogue) règle trois éléments de l'affichage tête haute, chacun en application immédiate et mémorisé dans le profil de commandes actif : **Commandes dans le HUD** (`hud.inputs`, volant et pédales, masqué par défaut), **Hub de suspension** (`hud.suspension`, masqué par défaut) et **Pneus dans le HUD** (`hud.tyres`, affiché par défaut : températures, usure, forme et fenêtre optimale, en bas à droite). Les identifiants `controls.inputHud` et `controls.suspensionHub` sont devenus `hud.inputs` et `hud.suspension` ; les valeurs enregistrées (champs `InputHudEnabled` et `SuspensionHubEnabled` du profil) sont inchangées. Un profil écrit avant l'option des pneus les affiche. L'hôte publie les trois drapeaux dans `FrameView.Inputs` (`InputHudVisible`, `SuspensionHubVisible`, `TyresHudVisible`) ; Godot et Unreal ne dessinent que ce qu'ils indiquent. La page n'est pas proposée pendant la pause du jeu.

### Réglages de la voiture

La page **Réglages** (groupe `setup` du catalogue, `SetupPage` et `OptionReader`) règle la mécanique de la voiture choisie sur la page **Partie**, par circuit : pressions à froid, ressorts, barres antiroulis, amortisseurs, carrossage, pincement, hauteur de caisse, aileron arrière, précharge du différentiel, répartition de freinage de base, rapport final, troisième ressort. Une voiture ne propose que les réglages qu'elle déclare dans son bloc `setup` (`content/vehicles/README.md`, « Réglages du garage ») ; les bornes, les pas et l'écart à l'origine de chaque curseur viennent du catalogue, l'aide donne l'effet au volant en une phrase.

- **Origine** est la voiture du manifeste : non modifiable. **Enregistrer sous ce nom** (champ « Nom du nouveau réglage », « Réglage N » s'il est vide) et **Dupliquer** en font une copie réglable et la choisissent ; chaque curseur enregistre aussitôt (`vehicle-setups.json`, dossier utilisateur, écriture atomique, versionné). **Remettre le réglage à l'origine** efface les écarts du réglage choisi, **Supprimer** le retire.
- **Application** : le réglage choisi est lu à la création de la partie, donc au lancement ou à « Nouvelle partie » ; « Recommencer » garde celui de la partie en cours. La ligne d'état en haut de la page le rappelle.
- **Jamais appliqué** : à l'IA et aux adversaires (origine), ni en course en ligne : le serveur ne reçoit ni empreinte ni description du réglage (le chemin de l'essence et du composé n'en porte pas non plus). Un rejeu applique le réglage enregistré dans son en-tête (`SetupReplayCodec`), jamais celui de la page. En ligne, la page est grisée avec un message, et le jeu journalise l'avertissement.

### Hub de suspension

Action **Hub de suspension · afficher/masquer** (**F10** dans le profil clavier par défaut ; assignable à un bouton du volant) et option **Hub de suspension** de la page **HUD** (`hud.suspension`). Masqué par défaut ; le choix est mémorisé dans le profil actif. Le dessin (vue arrière du train avant, vue de dessus, vue de profil, sans texte) reprend la pose que le solveur publie dans l’instantané : points d’ancrage, crémaillère, compression. Ressorts et contour des roues passent du vert à l’orange puis au rouge avec la compression (0,5 et 0,9 de la course). Masqué, il ne lit ni ne calcule rien.

### Caméra libre

Action **Caméra libre · basculer** (sans affectation dans le catalogue ; **F9** dans le profil clavier par défaut). Elle ne fait pas partie du cycle « Changer de caméra » : la touche de caméra la quitte et rétablit exactement la vue précédente (FOV compris). À l’entrée, la caméra part de la pose courante, sans saut. Le pilotage (volant, pédalier, FFB, clavier) reste actif. Les entrées de la caméra libre sont ignorées quand un panneau (commandes, FFB, menus) est ouvert ; la souris n’est capturée que pendant un glisser. **Regarder à gauche / droite / derrière** sont ignorés. Un indicateur « Caméra libre · Orbite » ou « Caméra libre · Vol (voiture|monde) » s’affiche dans le HUD.

**Vue libre détachée de la voiture · basculer** (**F6**) ouvre directement le vol en repère monde, et revient à la vue précédente au second appui.

Toutes les touches ci-dessous se changent dans l’onglet **Affectations**, groupe **Caméra libre** (touche ou bouton de périphérique) ; les valeurs indiquées sont celles par défaut, ajoutées aussi aux profils déjà enregistrés. Les actions internes à la caméra libre peuvent partager une entrée avec une commande de conduite. La souris (clics, molette) n’est pas réaffectable.

| Entrée | Orbite (défaut) | Vol libre |
| --- | --- | --- |
| Clic droit maintenu + souris | lacet illimité, tangage −89° à +89° (sous la voiture possible, sans collision) | idem (regard) |
| Molette | distance 0,5 à 30 m (exponentielle) | — ; clic droit maintenu : vitesse de base |
| Clic du milieu + souris | déplace le pivot dans le plan de la caméra | — |
| W/A/S/D physiques (ZQSD en AZERTY), E monte, Q descend (A en AZERTY) | — | clic droit maintenu seulement ; Maj ×4, Alt ×0,25 |
| Ctrl + molette | FOV 20° à 100° (remis à l’état précédent à la sortie) | idem |
| Tab | bascule Orbite ↔ Vol (pose conservée) | idem |
| Fin | repère : angle dans le repère de la voiture ou fixe dans le monde | caméra attachée à la voiture ou fixe dans le monde |
| Début (Home) | pose 3/4 avant par défaut | idem |

Le suivi de la voiture en repère voiture n’est pas lissé (aucun retard à 250 km/h) ; seuls lacet, tangage et distance sont amortis (lissage exponentiel indépendant du framerate). Le pivot est attaché à la voiture. En repère monde, la caméra de vol reste fixe ; sur réinitialisation de la voiture elle se recale sur la pose 3/4. Audio : l’écouteur suit la caméra libre, l’indicateur « intérieur » est faux et sa vitesse est remise à zéro à l’entrée, à la sortie et au recalage. Rétroviseurs et écran central : comportement « hors intérieur ». Le roulis de la voiture est conservé dans le repère voiture.

Réglages (`FreeCameraSettings`, [FreeCameraRig.cs](../RacingGame.Controls/FreeCameraRig.cs), non persistés) : sensibilité souris 0,0025 rad/px ; déplacement du pivot 0,0012 m/px/m ; distance 0,5–30 m (défaut 7 m, ×1,12 par cran) ; vitesse de vol 6 m/s (0,25–200, ×1,25 par cran), Maj ×4, Alt ×0,25 ; FOV 20–100° (pas 2,5°) ; lissage rotation 20 /s et zoom 14 /s ; pivot (0 ; 0,6 ; 0) m dans le repère voiture ; pose 3/4 : lacet 145°, élévation 15° ; repère voiture par défaut.

### Aéro active et reconnexion

Pour un véhicule équipé, affectez **Aéro active · maintenir** à une touche ou à un bouton. Le profil clavier par défaut utilise **V**. Le HUD affiche la course du dispositif. Les conditions d’ouverture dépendent du véhicule. [Aéro active](../../docs/aerodynamics.md#configurer-un-manifeste)

Un périphérique reconnu reprend ses affectations à la reconnexion. Si son identité est incertaine, choisissez **Identifier** dans **Périphériques**, puis actionnez le bon appareil pour transférer ses affectations. Recalibrez les axes transférés selon leur course. Après le débranchement d’un levier en H, ouvrez **Aperçu** et confirmez sa position une fois reconnecté.

## Réglages du cockpit et écran du tableau de bord

Douze actions numériques, sans affectation par défaut (à lier à des boutons ou molettes du volant dans l’onglet **Affectations**), pilotent les réglages de la voiture. Chaque pas est annoncé par le HUD et par un encadré bleu sur la droite de l’écran du tableau de bord. La page **Partie** (groupe `car`) règle les mêmes valeurs ; elle ne montre que les réglages que la voiture offre.

| Action | Effet |
|---|---|
| **ABS : niveau suivant / précédent** | Niveau 0 (coupé) à 12. Un niveau plus haut tolère moins de glissement au freinage et relâche plus vite : freinage plus sûr mais plus long. Niveau par défaut : 8, le repère du manuel iRacing. |
| **Antipatinage (TC) : niveau suivant / précédent** | Niveau 0 (coupé) à 12. Plus haut : coupure de couple plus tôt et plus rapide. Défaut : 6. L’écran affiche la même valeur pour TC-LA et TC-LO. |
| **Répartition de freinage : vers l’avant / l’arrière** | Pas de 0,5 point de part avant du couple de freinage, de −6 à +6 points autour de la répartition de la voiture (65,2 % avant). Le couple total ne change pas. L’écran affiche l’écart à 50 %, avec une barre pendant 3 s après un changement. |
| **Cartographie de pédale (THR) : niveau suivant / précédent** | Niveau 0 (pédale linéaire) à 10. Plus haut : courbe en S, avec moins de couple en début et en fin de course et plus au milieu (comme un papillon). Défaut : 0. |
| **Cartographie moteur : suivante / précédente** | Réservée aux voitures qui offrent plusieurs cartographies. La Porsche n’en a qu’une, fixe (MAP 1) : l’action l’annonce et ne change rien. La Mercedes-AMG GT3 en a trois (`RACE` par défaut, `SAVE`, `WET`). |
| **Écran du tableau de bord : page suivante / précédente** | Parcourt les pages RACE 1, RACE 2 et QUAL de la Porsche (en boucle) ; la Mercedes-AMG GT3 parcourt ses pages `drive`, `tyres` et `timing`. |

Les niveaux, la répartition et la pédale sont enregistrés par véhicule avec les FOV (intérieur et capot) et le siège ; revenir au niveau par défaut retire le choix. Réinitialiser (**R**) les conserve. Une voiture sans section `cockpit` dans `vehicle.json` annonce que le réglage est fixe et l’ignore. L’écran n’est dessiné qu’en vue intérieure.

La disposition de l’écran de la Porsche (pages, surcouches, valeurs non simulées) est décrite dans ses [spécifications](../../content/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md#écran-du-tableau-de-bord-et-réglages-du-cockpit).

Affectez **Limiteur de vitesse de stand · basculer** pour activer ou couper le limiteur de la voiture (60 km/h par défaut, modifiable par véhicule ou par spéciale). Aucune touche ni aucun bouton n’est affecté par défaut. Chaque appui bascule l’état et le HUD l’annonce ; la réinitialisation (**R**) le coupe. Une voiture sans section `pitLimiter` ignore l’action. Le voyant PIT du tableau de bord clignote lentement tant que le limiteur est actif, plus vite si la vitesse dépasse la consigne.

Affectez **Essuie-glace : changer de mode** : chaque appui passe au mode suivant sur `Off` → `Intermittent` → `Low` → `High` → `Off` (bouclage ; le HUD annonce le mode) et **Essuie-glace : un balayage** pour un seul cycle depuis le repos, même en `Off`. Aucune touche n’est affectée par défaut ; un profil enregistré sans ces actions se charge sans erreur. Le mode est conservé à la réinitialisation (**R**) : les balais reviennent seulement au repos. Une voiture sans `visual.wipers` ignore ces actions.

Le **feu de pluie** arrière se bascule par l'action « Feu de pluie · basculer » (clavier ou volant, sans affectation par défaut) ; le HUD annonce « Feu de pluie allumé » ou « éteint ». L'état fait partie de la commande de conduite (bit 15 de la commande de rejeu) ; l'IA et les fantômes le laissent éteint. Il n'a d'effet visible que si le véhicule déclare `visual.rainLight`.

La conversion des appuis en commande (limiteur, essuie-glace, boîte en H, reset) est testée sans moteur par le scénario « commandes hors client : commande de conduite » ; `ControlsService` (hôte) ne fait que lire les périphériques et exécuter les effets.

## Page Graphismes

Chaque option est décrite sous sa ligne et son survol donne le coût en performances, indicatif, et les conséquences du choix (textes dans `OptionHelp.cs`, à compléter avec toute nouvelle option). Un champ filtre les options par nom (majuscules et accents ignorés). **Qualité graphique** règle toutes les options en **Auto**, qui affiche la valeur obtenue (« Auto (Haut) : Actif » ; avec Godot, seulement pour quelques options de particules et de lumières) ; une option mise sur une autre valeur passe avant la qualité : son nom s'affiche en orange, la page en donne le nombre et **Tout remettre en Auto** les annule. Les interrupteurs d'effets ne sont pas concernés. Avec Unreal, une option que les autres choix rendent sans effet est grisée avec la raison (« Sans effet : DLSS coupé ») ; déjà forcée, elle reste modifiable.

### Rétroviseurs

Dans **Graphismes → Rétroviseurs**, les réglages s'appliquent au prochain démarrage, aux miroirs et aux écrans de recul du cockpit. Tous les préréglages graphiques, y compris Ultra, utilisent les mêmes valeurs **Auto**.

- **Rafraîchissement**. Par défaut, un rétroviseur actif est redessiné par image, à tour de rôle. Le mode **À chaque image** privilégie la fluidité de chaque miroir.
- **Résolution des images**. De 50 à 150 % de la taille d'origine, sur les deux axes. **Auto** garde 100 %.
- **Distance d'affichage**. De 300 à 4 000 m. **Auto** garde 4 000 m.
- **Effets**. L'occlusion ambiante, l'éclairage global, les reflets de la scène, le halo et le brouillard volumétrique ont leurs propres réglages. **Auto** coupe chacun. **Actif** le force dans les rétroviseurs et **Comme la vue principale** reprend son état dans la scène. Godot propose la lumière indirecte écran (SSIL) et le SDFGI. Unreal propose l'éclairage global Lumen et le choix entre les reflets écran et Lumen. Les rétroviseurs gardent l'éclairage direct, les feux et le brouillard de profondeur.
- **Taille de base des images (Unreal)**. **Auto** adapte la taille aux proportions de la glace. Les quatre tailles fixes restent disponibles, avec le rétroviseur central seul en **Bas**.

## Performances graphiques

Le réglage **Performances graphiques** se trouve dans la page **Graphismes**, groupe **Image**. Il vaut **Auto** (masqué) par défaut ; **Masquées** et **Affichées** le forcent. Il s'applique au démarrage suivant (`NextStart`), comme les autres réglages de rendu.

Affichée, la superposition apparaît en haut à droite de la fenêtre, identique dans Godot et Unreal, avec ces lignes : `Image` (temps moyen entre images), `FPS`, `Pire` (plus long temps entre images), `CPU rendu`, `GPU`, `Dessins`, `Primitives` et `VRAM`, ainsi que le nom et la version du moteur. Les valeurs sont recalculées toutes les 0,5 s, y compris en pause. Une mesure que le moteur n'expose pas s'affiche `n/d` ; la ligne reste présente. Le détail des calculs est dans `docs/plans/archives/93-perf-graphique/contrat-overlay.md`.

## Retour de force

Dans la page **Retour de force**, choisissez **Désactivé**, **Simulé** ou **DirectInput**. Sous Windows, sélectionnez la base comme sortie DirectInput et vérifiez l’actionneur indiqué. La direction peut provenir d’un autre appareil. Le gain d’un nouveau profil matériel est de 0 %. Le réglage en roulant (actions `FfbTune*`, hôte) et la page **Retour de force** partagent le gain du profil actif. La page règle aussi le sens, le couple de référence, les gains de la chaîne (poids de la direction, efforts latéraux, charge et route, freinage et motricité, mécanique de direction, détails), le lissage et la fréquence de coupure des détails : rôle, unité, bornes et défauts de chacun sont dans le [guide du retour de force](../../docs/force-feedback.md#réglages-de-la-page-retour-de-force). Neutralisez dans Pit House les filtres et effets propres à la base : [réglages de Pit House](../../docs/force-feedback.md#réglages-de-pit-house-pour-une-base-direct-drive).

Le test d’effet vérifie la base sans lancer de partie ; tenez le volant avant l’essai.

- **Lancer un essai bref** envoie une consigne limitée au plafond d’essai.
- **Arrêter**, la fermeture, la perte de focus et la perte d’acquisition coupent la force.
- Une interruption exige un nouvel essai volontaire.

La télémétrie FFB du HUD (`FfbTelemetryHud`, publiée dans `FrameView`) trace le couple brut, le couple traité et les trois composantes physiques (latérale, verticale, longitudinale), et affiche la cadence physique et FFB mesurée, le retard de réveil, les rattrapages et le délai entre la publication physique et l’envoi à la base.

## Course et fantôme (page Partie)

Le groupe `session` porte **Tours de course** (`session.raceLaps`, 0 pour la partie libre) : avec des tours, la partie démarre sur la grille, cinq feux puis le départ, et le classement s'affiche en direct et à l'arrivée. **Fantôme du meilleur tour** (`session.ghost`) n'agit qu'en contre-la-montre, sans adversaire ni tour. La page **HUD** règle **Classement de course** (`hud.standings`), masquable à tout moment.

## Rejeu

En rejeu (`-- --replay fichier.rgreplay` ou la page **Partie** du launcher), aucune commande de conduite n'est lue : les pédales, le volant et la boîte viennent du fichier, et le retour de force est coupé (un volant n'est pas nécessaire). Les actions de caméra, de FOV, de siège et de HUD du profil restent actives. Touches dédiées, non reconfigurables : **Espace** pause/reprise, **Page haut** / **Page bas** vitesse (0,25×, 0,5×, 1×, 2×, 4×), **Retour arrière** (ou la touche « Recommencer » du profil) redémarrage. [Détails](../../docs/replay.md#rejeu-dans-le-client)

## Profils et fichiers

Chaque moteur a son dossier sous le dossier de données utilisateur (`%APPDATA%/RacingGame`, ou `RACINGGAME_USERDATA` s'il est défini) : `godot`, `unreal`. Un fichier JSON y garde chaque réglage ; le launcher et le jeu les lisent par `RacingGame.Host`.

- **controls/controls-profiles.json** : bibliothèque de profils de commandes et profil actif, avec une version de format et une copie de récupération. Sans bibliothèque, l'hôte copie celle d'un autre moteur, sinon crée un profil clavier « Clavier » aux touches par défaut, puis l'enregistre.
- **vehicle-settings.json** : réglages par véhicule ([ci-dessous](#réglages-par-véhicule)).
- **weather-settings.json**, **rubber-levels.json**, **simulation-settings.json** : météo, état de piste par circuit, cadences de simulation ([état de piste](#état-de-piste), [météo](#météo)).

Pour remettre une action à zéro, utilisez **Restaurer cette commande** ; **Restaurer**, dans l'onglet **Profils**, remet tout le profil actif. [Modèle de profils et backend](../RacingGame.Controls/README.md)

## Livrée

L'option **Livrée** de la page **Partie** (`session.livery`, groupe `session`) liste les livrées du manifeste du véhicule choisi (`visual.liveries`, [guide des véhicules](../../content/vehicles/README.md#livrées-visualliveries)) ; elle n'apparaît que pour un véhicule qui en propose plusieurs. Le choix est enregistré par véhicule dans **vehicle-settings.json** (`liveryId`), écrit dans la requête de session et appliqué au prochain essai ; une livrée disparue du manifeste retombe sur la livrée par défaut.

## Réglages par véhicule

Le FOV intérieur et capot, le siège, les mouvements de vue, les rétroviseurs, les niveaux de cockpit (ABS, antipatinage, répartition de freinage, pédale, cartographie moteur) et le mode de dégâts sont enregistrés par voiture (nom du dossier du paquet, par exemple `2024_porsche_992_gt3_r`) dans **vehicle-settings.json**, avec la même protection que les profils : écriture atomique, copie `.bak`, refus d’écraser une version plus récente, avertissement si le fichier est corrompu. Changer de profil de commandes ne modifie pas ces valeurs ; elles agissent directement sur le véhicule courant. La sauvegarde a lieu 0,5 s après le dernier changement et avant tout changement de véhicule. Une voiture revenue aux valeurs par défaut (49°, siège nul) n’a plus d’entrée. Une erreur d’écriture s’affiche dans l’avis du profil sans interrompre la conduite.

Sans fichier, chaque voiture démarre avec les valeurs par défaut (FOV 49°, siège nul). Le profil de commandes ne porte ni FOV ni siège.

**Ajouter un réglage par véhicule :** (1) ajouter une propriété avec sa valeur par défaut à `VehicleUserSettings` ([VehicleSettings.cs](../RacingGame.Controls/VehicleSettings.cs)) ; (2) borner la valeur dans `Normalized()` ; (3) l’inclure dans `IsDefault` ; (4) ajouter l’assertion dans le scénario « commandes hors client : réglages du véhicule » ; (5) lire la valeur par `VehicleSettingsSession.Current` et la modifier par `VehicleSettingsSession.Commit` ([VehicleSettingsSession.cs](../RacingGame.Controls/VehicleSettingsSession.cs)) ; (6) pour l'afficher dans le launcher, l'ajouter à `UserSettingsView` et au catalogue d'options de l'hôte ([README de l'hôte](../RacingGame.Host/README.md)). Un champ absent du JSON prend sa valeur par défaut ; un champ inconnu est conservé à la réécriture. Un FOV par défaut fourni par le véhicule n'existe que pour la vue capot (valeur du manifeste, sinon 72°) ; la priorité est le réglage utilisateur, puis le défaut.

## État de piste

La page Partie propose, pour l’état de piste, **Neuve** (0), **Essais** (0,5) et **Course** (1). Le choix est enregistré par circuit dans **rubber-levels.json** et réutilisé aux prochaines sessions. Le contrôle est désactivé si le paquet de circuit ne référence pas de carte de gomme.

## Météo

La page Partie propose, sous l'état de piste : **Météo** (Sec, Pluie constante, Averse passagère, Pluie qui s'installe, Séchage, Aléatoire), l'**Intensité** de 1 à 100 (pluie constante seulement), la **Graine** (météo aléatoire seulement), l'**Accélération** du temps météo (×1, ×5, ×20), l'état de la **piste au départ** (Selon la météo, Sec, Humide, Mouillé, Détrempé) et les **Pneus** (composés du véhicule choisi ; `slick` par défaut). Les choix sont enregistrés dans **weather-settings.json** et réutilisés aux prochaines sessions.

Avec une météo, le HUD ajoute une ligne : intensité (0 à 100), tendance sur 2 min de temps météo (↗, →, ↘), état de la piste sous la voiture (Sec, Humide, Mouillé, Détrempé) et composé monté. En rejeu, la météo, l'état de piste et le composé viennent du fichier : les choix du menu sont ignorés, et un composé que le véhicule n'a pas est refusé avec un message.
