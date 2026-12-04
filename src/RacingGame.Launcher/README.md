# Launcher

`RacingGame.Launcher` (Avalonia, `WinExe`) est la seule interface d'avant-partie : un client de `RacingGame.Host` comme un autre, sans règle propre (ne référence que `Host`, paquets NuGet `Avalonia*` seulement, ni code natif ni lancement de processus ; vérifié : « frontière : launcher »). Les bornes, défauts, visibilités, la capture des commandes, le réglage du retour de force et le lancement sont dans `Host` ([contrat de frontière](../../docs/ARCHITECTURE.md#règles)).

- **Lancement** : `dotnet run --project src/RacingGame.Launcher`. Le bouton de la page **Partie** démarre le jeu (`SessionRequest` écrite par l'hôte, verrou de l'hôte).
- **Moteur** : la liste de la fenêtre propose Godot ou Unreal ; changer de moteur ferme le précédent et ouvre le dossier de l'autre. Pour Unreal, l'éditeur est cherché dans `RACINGGAME_UNREAL` (version non contrôlée), sinon dans la plus haute version `UE_5.x` ≥ 5.5 sous `Epic Games` (`EngineLaunch.FindUnrealEditor`). Sans éditeur, les champs du moteur restent vides.
- **Pages** : **Partie** (véhicule, spéciale, conditions, météo, rendu, simulation), **Commandes** (4 onglets, `CapturePanel`), **Retour de force** (réglages du profil, test d'effet). Les pages lisent le catalogue par `OptionReader` et se rafraîchissent à chaque révision.
- **Réglages** : `<UserDataRoot>/launcher/launcher-settings.json` (`LauncherSettings`) ; les réglages du jeu sont ceux du catalogue d'options de l'hôte, un dossier par moteur.
- **Lecture seule** : tant qu'un jeu tourne, il est seul écrivain de ses réglages. Partie liée, les réglages passent par lui ([pause en jeu](#pause-en-jeu)) ; hors lien, les pages se grisent. La page **Commandes** est inactive pendant qu'un jeu tourne, et la sortie FFB du launcher est suspendue (le volant n'est jamais ouvert par deux processus).

## Pause en jeu

Pour une partie lancée par ce launcher, Échap (ou l'action de réglage FFB du volant) fait passer le launcher devant le jeu, sur la page demandée : **Partie** pour Échap, **Retour de force** pour le volant. La fenêtre du launcher reste en plein écran, derrière le jeu après la reprise. Le jeu reste en pause, couple nul, et garde son volant.

- **Réglable** : les pages **Partie** et **Retour de force** règlent les options du jeu à distance. Quand une valeur ne prend effet que plus tard, sa ligne le dit : « au prochain essai », « au prochain départ » ou « au prochain lancement ».
- **Hors partie** : **Commandes** (liaisons, profils, calibration), le test d'effet et la sortie FFB restent inactifs tant qu'un jeu tourne.
- **Boutons** : **Reprendre** (le jeu revient devant, puis décompte de 3 s), **Recommencer** (nouvel essai), **Nouvelle partie** (quitte le jeu, puis le relance avec la requête courante), **Quitter le jeu**.
- Sans lien (jeu lancé hors du launcher, ou lien rompu), le jeu garde sa pause autonome.

## Configurer les commandes de conduite

Le launcher (`RacingGame.Launcher`, Avalonia) porte tous les réglages d’avant-partie : pages **Partie**, **Commandes** et **Retour de force**. Le jeu Godot n’affiche que l’image ; en spéciale, **Échap** met en pause (décision de l’hôte) et les réglages de l’hôte sont en lecture seule tant qu’un jeu tourne. Dans **Commandes**, chaque modification est appliquée et enregistrée aussitôt dans le profil actif ; choisissez un profil, créez-en un nouveau ou dupliquez le profil actif. **Échap** annule la capture en cours.

## Configurer un montage à plusieurs périphériques

1. Branchez les périphériques. L’onglet **Périphériques** présente les entrées et les actionneurs disponibles. Dans **Options → Commandes**, réglez la **rotation totale de la base (butée à butée)**, de 180° à 2880°. Réglez la même plage dans le pilote constructeur (par exemple MOZA Pit House) : RacingGame enregistre cette valeur dans le profil, mais ne l’envoie pas à la base.
2. Dans **Affectations**, choisissez la transmission et l’embrayage. Lancez **Configurer mes commandes** pour avancer action par action ou sélectionnez directement une action. Pour un R12, un volant KS et un pédalier Simsonn, tournez la base pour la direction, utilisez les palettes du KS en séquentiel et actionnez séparément les pédales du Simsonn puis le frein à main. Les mêmes étapes fonctionnent avec les entrées de tout périphérique exposé au backend.
3. Relâchez les commandes pendant la mesure du repos, puis bougez l’axe ou appuyez sur la commande demandée. Si plusieurs entrées réagissent, comparez leurs jauges et choisissez celle à conserver.
4. Pour la direction, mesurez la butée gauche, le centre et la butée droite dans la plage active configurée sur la base. Le jeu convertit l’axe calibré en angle physique, puis adapte la commande à la limite de direction du véhicule sélectionné : chaque voiture atteint sa butée mécanique à la butée physique de la base. Il n’est pas nécessaire de recalibrer en changeant de voiture. Pour une pédale ou un frein à main, mesurez le repos et le maximum souhaité. Les zones mortes et l’inversion de la direction sont disponibles dans la fiche de chaque axe. Une nouvelle calibration de direction n’applique aucune zone morte au centre (0 %, adapté aux bases direct drive) ; une calibration existante conserve sa valeur, modifiable dans la fiche de l’axe.
5. Utilisez **Aperçu** pour tester les valeurs normalisées et les rapports demandés à l’arrêt. Si une commande réagit trop tôt, corrigez sa zone morte ou utilisez **Recalibrer** pour cette entrée.
   Une pédale (accélérateur, frein, embrayage) qui n’a pas varié depuis l’acquisition du périphérique reste au repos : certains pilotes renvoient une valeur périmée à mi-course. Elle n’est lue normalement qu’après un premier mouvement de son axe brut (`CommandGates.GatePedals`, [CommandGates.cs](../RacingGame.Controls/CommandGates.cs)). Le scénario headless `contrôles` couvre cette règle.

Chaque action numérique accepte une affectation principale et une secondaire. Affectez séparément **Braquer à gauche** et **Braquer à droite** pour conserver un secours au clavier. Une commande numérique prend la priorité pendant l’appui. L’axe reprend au relâchement. Deux directions numériques opposées donnent une consigne centrée. Les raccourcis de caméra, de réinitialisation et des panneaux FFB sont également affectables. Une même entrée peut être réutilisée par deux actions dont les modes de transmission sont exclusifs.

## Transmission et embrayage

| Mode | Commandes |
| --- | --- |
| Automatique | Les lois de passage de la voiture sont conservées. Le profil clavier historique utilise la flèche bas maintenue pour la marche arrière. Une affectation de **Marche arrière** permet de basculer entre marche arrière et première à faible vitesse, accélérateur relâché. |
| Séquentielle | Affectez **Monter un rapport**, **Descendre un rapport**, **Point mort** et **Marche arrière**. Un appui tenu déclenche une seule demande. |
| Boîte en H | Affectez chaque cran. Pour un levier physique, choisissez **Cran maintenu**. En quittant le cran, la boîte demande le neutre. Pour une touche ou un bouton momentané, affectez aussi **Point mort**. Deux rapports maintenus distincts imposent le neutre. |

Choisissez l’embrayage manuel pour doser la prise avec une pédale. Un bouton ou une touche débrayent à l’appui et réembrayent progressivement au relâchement. L’embrayage assisté module aussi la prise au départ et protège le ralenti. En boîte en H avec une pédale analogique, vous pouvez accorder le régime à l’accélérateur avant d’engager le rapport inférieur. En spéciale, le HUD indique le rapport engagé et le motif d’un refus. Un profil peut garder des rapports de réserve pour ses autres véhicules.

Après un calage, mettez la boîte au point mort ou enfoncez l’embrayage à au moins 90 %, puis actionnez **Démarrer le moteur**. Les nouveaux profils clavier affectent la touche **I** à cette action. Sur un profil existant, affectez-la depuis **Options → Commandes**. Le moteur peut aussi repartir si la voiture roule assez vite pour l’entraîner avec un rapport engagé et l’embrayage en prise.

Les actions **Augmenter/Réduire le champ de vision** règlent par pas de 1° le FOV vertical de la vue active : intérieure (10° à 100°, 49° par défaut, même échelle que Le Mans Ultimate) ou capot (10° à 100°, 72° par défaut, ou la valeur du manifeste du véhicule). Chaque vue garde son FOV, mémorisé par véhicule. Le profil clavier neuf les place sur **Pavé num. +** et **−**. Le réglage est propre à chaque véhicule (voir **Réglages par véhicule**) et reste modifiable dans Options → Commandes. Sept actions règlent le siège du conducteur, sans affectation par défaut : **Siège : avancer / reculer** (1 cm, ±20 cm), **monter / descendre** (0,5 cm, ±10 cm), **Regard : lever / baisser** (0,5°, ±10°) et **réinitialiser**. Le décalage est mémorisé par véhicule. Les boutons **Réinitialiser le siège (véhicule courant)** et **Réinitialiser le FOV (véhicule courant)** de l’écran d’options remettent les valeurs par défaut. Le siège ne concerne que la vue intérieure ; un message bref du HUD confirme chaque changement.

**Mouvements de la vue cockpit** : en vue intérieure, la tête du pilote bouge selon les accélérations de la voiture (avance et pique au freinage, recule à l’accélération, part vers l’extérieur et s’incline vers l’intérieur en virage, tressaute sur les chocs verticaux), retenue par les harnais ; les sangles de l’épaule du harnais suivent le buste (60 % du mouvement de la tête), même vues de l’extérieur. Le champ **Mouvements de la vue cockpit et des harnais (%)** d’Options → Commandes règle l’intensité par véhicule : 100 % par défaut, 0 % pour une vue fixe, jusqu’à 200 %. Il est enregistré avec le FOV et le siège.

**Rétroviseurs** : réglés par défaut sur la vue du pilote (le rayon de l’œil de repos est renvoyé droit vers l’arrière). L’écran des commandes a une ligne par rétroviseur (gauche, droit, central en mode reflet seulement) : la case « Réglé » choisit entre « Par défaut » (visée automatique, plus le décalage fixe du véhicule pour le central) et « Réglé », où les champs lacet et hauteur (±15° de vitre, 0,5° par pas, par véhicule ; + = vers la droite / vers le haut) s’ajoutent à cette visée ; ils sont grisés en « Par défaut » et leurs valeurs sont conservées d’un mode à l’autre. « Réinitialiser les rétroviseurs » remet les trois en « Par défaut » avec des valeurs nulles. Pas d’action clavier ni volant.

Trois actions à **maintenir**, sans affectation par défaut, orientent le regard : **Regarder à gauche** et **Regarder à droite** orientent la tête vers le centre du rétroviseur extérieur de ce côté (cap et inclinaison calculés depuis l’œil ; 80° en l’absence de rétroviseur ; vues intérieure et capot, transition lissée) ; **Regarder derrière** place la caméra à l’arrière de la carrosserie, tournée vers l’arrière, dans toutes les vues. « Derrière » l’emporte sur les côtés ; gauche et droite maintenus ensemble s’annulent. Au relâchement, la vue précédente revient.

### Hub de suspension

Action **Hub de suspension · afficher/masquer** (**F10** proposée par défaut pour un nouveau profil clavier ; assignable à un bouton du volant) et case « Afficher le hub de suspension » de l’écran des commandes. Masqué par défaut ; le choix est mémorisé dans le profil actif. Le dessin (vue arrière du train avant, vue de dessus, vue de profil, sans texte) reprend la pose que le solveur publie dans l’instantané : points d’ancrage, crémaillère, compression. Ressorts et contour des roues passent du vert à l’orange puis au rouge avec la compression (0,5 et 0,9 de la course). Masqué, il ne lit ni ne calcule rien.

### Caméra libre

Action **Caméra libre · basculer** (sans affectation dans le catalogue ; **F9** proposée par défaut pour un nouveau profil clavier). Elle ne fait pas partie du cycle « Changer de caméra » : la touche de caméra la quitte et rétablit exactement la vue précédente (FOV compris). À l’entrée, la caméra part de la pose courante, sans saut. Le pilotage (volant, pédalier, FFB, clavier) reste actif. Les entrées de la caméra libre sont ignorées quand un panneau (commandes, FFB, menus) est ouvert ; la souris n’est capturée que pendant un glisser. **Regarder à gauche / droite / derrière** sont ignorés. Un indicateur « Caméra libre · Orbite » ou « Caméra libre · Vol (voiture|monde) » s’affiche dans le HUD.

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

Pour un véhicule équipé, affectez **Aéro active · maintenir** à une touche ou à un bouton. Le profil clavier neuf utilise **V**. Le HUD affiche la course du dispositif. Les conditions d’ouverture dépendent du véhicule. [Aéro active](../../docs/aerodynamics.md#configurer-un-manifeste)

Un périphérique reconnu reprend ses affectations à la reconnexion. Si son identité est incertaine, choisissez **Identifier** dans **Périphériques**, puis actionnez le bon appareil pour transférer ses affectations. Recalibrez les axes transférés selon leur course. Après le débranchement d’un levier en H, ouvrez **Aperçu** et confirmez sa position une fois reconnecté.

## Réglages du cockpit et écran du tableau de bord

Douze actions numériques, sans affectation par défaut (à lier à des boutons ou molettes du volant dans Options → Commandes), pilotent les réglages de la voiture. Chaque pas est annoncé par le HUD et par un encadré bleu sur la droite de l’écran du tableau de bord.

| Action | Effet |
|---|---|
| **ABS : niveau suivant / précédent** | Niveau 0 (coupé) à 12. Un niveau plus haut tolère moins de glissement au freinage et relâche plus vite : freinage plus sûr mais plus long. Niveau par défaut : 8, le repère du manuel iRacing. |
| **Antipatinage (TC) : niveau suivant / précédent** | Niveau 0 (coupé) à 12. Plus haut : coupure de couple plus tôt et plus rapide. Défaut : 6. L’écran affiche la même valeur pour TC-LA et TC-LO. |
| **Répartition de freinage : vers l’avant / l’arrière** | Pas de 0,5 point de part avant du couple de freinage, de −6 à +6 points autour de la répartition de la voiture (65,2 % avant). Le couple total ne change pas. L’écran affiche l’écart à 50 %, avec une barre pendant 3 s après un changement. |
| **Cartographie de pédale (THR) : niveau suivant / précédent** | Niveau 0 (pédale linéaire) à 10. Plus haut : courbe en S, avec moins de couple en début et en fin de course et plus au milieu (comme un papillon). Défaut : 0. |
| **Cartographie moteur : suivante / précédente** | Réservée aux voitures qui offrent plusieurs cartographies. La Porsche n’en a qu’une, fixe (MAP 1) : l’action l’annonce et ne change rien. La Mercedes-AMG GT3 en a trois (`RACE` par défaut, `SAVE`, `WET`). |
| **Écran du tableau de bord : page suivante / précédente** | Parcourt les pages RACE 1, RACE 2 et QUAL de la Porsche (en boucle) ; la Mercedes-AMG GT3 parcourt ses pages `drive`, `tyres` et `timing`. |

Les niveaux, la répartition et la pédale sont enregistrés par véhicule avec les FOV (intérieur et capot) et le siège ; revenir au niveau par défaut retire le choix. Réinitialiser (**R**) les conserve. Une voiture sans section `cockpit` dans `vehicle.json` annonce que le réglage est fixe et l’ignore. L’écran n’est dessiné qu’en vue intérieure.

**Écran de la Porsche** (d’après le manuel iRacing de la 911 GT3 R 992) : colonne gauche (MAP, AC, THR, FC1, huile et eau, TC-LA, TC-LO, ABS ; RACE 2 remplace huile et eau par le carburant ; QUAL par le dernier temps), centre (vitesse, rapport, boîte des pneus avec pressions en kPa et températures aux coins), colonne droite (LAP, LAPTIME, TIME DIFF, PRED. TIME, BRAKE BIAS ; QUAL remplace le chrono par l’écart et une barre).

- Surcouches : limiteur de stand (écran vert avec rapport, vitesse et consigne, rouge au-dessus de la consigne, régime en haut), valeur modifiée (encadré bleu), carburant bas (encadré rouge).
- Les pressions d’huile, d’eau et de carburant, la climatisation (AC) et FC1 ne sont pas simulés : tirets ou zéro fixe, comme les valeurs « inopérantes » du manuel.
- La spéciale n’a qu’un tour : LAP vaut 1 et LAPTIME est la course précédente de la session.

Affectez **Limiteur de vitesse de stand · basculer** pour activer ou couper le limiteur de la voiture (60 km/h par défaut, modifiable par véhicule ou par spéciale). Aucune touche ni aucun bouton n’est affecté par défaut. Chaque appui bascule l’état et le HUD l’annonce ; la réinitialisation (**R**) le coupe. Une voiture sans section `pitLimiter` ignore l’action. Le voyant PIT du tableau de bord clignote lentement tant que le limiteur est actif, plus vite si la vitesse dépasse la consigne.

Affectez **Essuie-glace : changer de mode** : chaque appui passe au mode suivant sur `Off` → `Intermittent` → `Low` → `High` → `Off` (bouclage ; le HUD annonce le mode) et **Essuie-glace : un balayage** pour un seul cycle depuis le repos, même en `Off`. Aucune touche n’est affectée par défaut ; un profil enregistré sans ces actions se charge sans erreur. Le mode est conservé à la réinitialisation (**R**) : les balais reviennent seulement au repos. Une voiture sans `visual.wipers` ignore ces actions.

La conversion des appuis en commande (limiteur, essuie-glace, boîte en H, reset) est testée sans Godot par le scénario « commandes hors client : commande de conduite » ; `ControlsHost` ne fait que lire les périphériques et exécuter les effets.

## Retour de force

Dans l’onglet **Retour de force**, choisissez **Désactivé**, **Simulé** ou **DirectInput**. Sous Windows, sélectionnez la base comme sortie DirectInput et vérifiez l’actionneur indiqué. La direction peut provenir d’un autre appareil. Le gain d’un nouveau profil matériel est de 0 %. Le réglage en roulant (actions `FfbTune*`, hôte) et la page Commandes partagent le gain du profil actif.

Pour tester la base, placez le jeu dans une fenêtre autonome au premier plan.

- **Lancer un essai bref** envoie une consigne limitée au plafond d’essai.
- **Arrêter**, la fermeture, la perte de focus et la perte d’acquisition coupent la force.
- Une interruption exige un nouvel essai volontaire.
- Les réglages avancés regroupent le sens, le couple maximal de la base (12 N·m pour une Moza R12 V2), le lissage facultatif de la sortie (0 à 100 Hz, 0 = aucun), la fréquence de coupure des détails, le poids de la direction et les autres paramètres de la chaîne.
- La page **Retour de force** (et, en roulant, les actions de réglage au volant) règle en direct, par profil, des gains linéaires qui n'amplifient que des grandeurs calculées par la physique (aucun effet inventé) : **Poids de la direction** (échelle de tout le couple, 0 à 1, 0,19 par défaut), **Efforts latéraux** (forces latérales et moment d'auto-alignement, 0 à 2), **Charge et route** (charge verticale, relief, vibreurs, plat de pneu, 0 à 3), **Freinage et motricité** (efforts longitudinaux, blocage, ABS, 0 à 3), **Mécanique de direction** (inertie, frottement et amortissement propres au véhicule, 0 à 2), **Détails** (partie du couple physique au-dessus de la fréquence de coupure des détails, 0 à 3 ; sans effet sur un couple stable) et **Lissage** (passe-bas facultatif de la sortie, 0 à 100 Hz, 0 = aucun).
- Tous valent 1 (lissage 0) par défaut : la consigne est alors le couple physique pesé.
- La télémétrie FFB du HUD (`FfbTelemetryHud`, publiée dans `FrameView`) trace le couple brut, le couple traité et les trois composantes physiques (latérale, verticale, longitudinale), et affiche la cadence physique et FFB mesurée, le retard de réveil, les rattrapages et le délai entre la publication physique et l’envoi à la base.
- Un profil enregistré avant la refonte Direct Drive (filtre, couple de référence de 80 N·m) revient aux réglages par défaut en gardant son sens et sa force globale
- un profil de révision 1 (gains supprimés : saturation de l'avant, décrochage de l'arrière, ABS, inertie virtuelle, frottement, bande basse) les oublie et garde son sens, son poids et sa force globale. La révision des réglages est 2. Neutralisez dans Pit House les filtres et effets propres à la base, voir le [guide du retour de force](../../docs/force-feedback.md#réglages-de-pit-house-pour-une-base-direct-drive). [Guide du retour de force](../../docs/force-feedback.md)

## Rejeu

En rejeu (`-- --replay fichier.rgreplay` ou la page **Partie** du launcher), aucune commande de conduite n'est lue : les pédales, le volant et la boîte viennent du fichier, et le retour de force est coupé (un volant n'est pas nécessaire). Les actions de caméra, de FOV, de siège et de HUD du profil restent actives. Touches dédiées, non reconfigurables : **Espace** pause/reprise, **Page haut** / **Page bas** vitesse (0,25×, 0,5×, 1×, 2×, 4×), **Retour arrière** (ou la touche « Recommencer » du profil) redémarrage. [Détails](../../docs/replay.md#rejeu-dans-le-client)

## Profils et fichiers

Au premier démarrage (aucune bibliothèque dans **user://controls**), un profil clavier « Clavier » aux touches par défaut est créé (`DefaultKeyboardKeys`), puis enregistré. Il n’y a plus d’import depuis `controls.cfg` ni `force_feedback.cfg`. Les profils sont enregistrés sous **user://controls/controls-profiles.json**, avec une version de format et une copie de récupération. Pour réinitialiser une ligne, utilisez sa commande **Restaurer**. Le bouton **Restaurer** à côté du profil charge les valeurs par défaut de tout le brouillon. 

## Réglages par véhicule

Le FOV intérieur et le siège sont enregistrés par voiture (nom du dossier du paquet, par exemple `2024_porsche_992_gt3_r`) dans **user://vehicle-settings.json**, avec la même protection que les profils : écriture atomique, copie `.bak`, refus d’écraser une version plus récente, avertissement si le fichier est corrompu. Changer de profil de commandes ne modifie pas ces valeurs ; le FOV et le siège agissent directement sur le véhicule courant, sans passer par « Appliquer ». La sauvegarde a lieu 0,5 s après le dernier changement, à la fermeture de la fenêtre, à la sortie de l’arbre et avant tout changement de véhicule. Une voiture revenue aux valeurs par défaut (49°, siège nul) n’a plus d’entrée. Une erreur d’écriture s’affiche dans l’avis du profil sans interrompre la conduite.

Sans vehicle-settings.json, chaque voiture démarre avec les valeurs par défaut (FOV 49°, siège nul). Le profil de commandes ne porte plus ni FOV ni siège.

**Ajouter un réglage par véhicule :** (1) ajouter une propriété avec sa valeur par défaut à `VehicleUserSettings` ([VehicleSettings.cs](../RacingGame.Controls/VehicleSettings.cs)) ; (2) borner la valeur dans `Normalized()` ; (3) l’inclure dans `IsDefault` ; (4) ajouter l’assertion dans `VehicleSettingsScenarios` ; (5) lire la valeur par `ControlsHost.Cockpit.Current` et la modifier par `VehicleSettingsSession.Commit` ([VehicleSettingsSession.cs](../RacingGame.Controls/VehicleSettingsSession.cs)). Un champ absent du JSON prend sa valeur par défaut ; un champ inconnu est conservé à la réécriture. Un FOV par défaut fourni par le véhicule viendra plus tard (priorité : réglage utilisateur, puis défaut global).

Le **feu de pluie** arrière se bascule par l'action « Feu de pluie · basculer » (clavier ou volant, sans affectation par défaut) ; le HUD annonce « Feu de pluie allumé » ou « éteint ». L'état fait partie de la commande de conduite (bit 15 de la commande de rejeu) ; l'IA et les fantômes le laissent éteint. Il n'a d'effet visible que si le véhicule déclare `visual.rainLight`.

Avec une météo, le HUD ajoute une ligne : intensité (0 à 100), tendance sur 2 min de temps météo (↗, →, ↘), état de la piste sous la voiture (Sec, Humide, Mouillé, Détrempé) et composé monté.

[Modèle de profils et backend](../RacingGame.Controls/README.md)

## État de piste

La page Partie propose, pour l’état de piste, **Neuve** (0), **Essais** (0,5) et **Course** (1). Le choix est enregistré par circuit dans user://rubber-levels.cfg et réutilisé aux prochaines sessions. Le contrôle est désactivé si le paquet de circuit ne référence pas de carte de gomme.

## Météo

La page Partie propose, sous l'état de piste : **Météo** (Sec, Pluie constante, Averse passagère, Pluie qui s'installe, Séchage, Aléatoire), l'**Intensité** de 1 à 100 (pluie constante seulement), la **Graine** (météo aléatoire seulement), l'**Accélération** du temps météo (×1, ×5, ×20), l'état de la **piste au départ** (Selon la météo, Sec, Humide, Mouillé, Détrempé) et les **Pneus** (composés du véhicule choisi ; `slick` par défaut). Les choix sont enregistrés dans user://weather.cfg et réutilisés aux prochaines sessions. En rejeu, la météo, l'état de piste et le composé viennent du fichier : les choix du menu sont ignorés, et un composé que le véhicule n'a pas est refusé avec un message.
