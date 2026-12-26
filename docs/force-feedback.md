# Retour de force du volant

Les trois véhicules livrés (`content/vehicles`) fournissent un couple de direction, calculé par le moteur physique. Les réglages (mode, sortie, gains, test d'effet) sont dans la page **Retour de force** du launcher ([README du launcher](../src/RacingGame.Launcher/README.md)). Le mode par défaut est **Désactivé**, avec un gain de 0 % ; le mode **Simulé** produit la consigne sans matériel et fonctionne aussi au clavier. Le passage à une sortie matérielle se configure explicitement.

En roulant, les actions de réglage au volant (`FfbTune*`, décidées par l'hôte, `FfbTuner`) ajustent le gain et les curseurs, avec une rampe à la remise en route et le décompte de reprise de 3 s après une pause. Lancé par le launcher, le jeu met sa pause dans le launcher : Échap, ou l'action `FfbSettings` (**F8** par défaut au clavier), ouvre la page **Retour de force** du launcher en pause, et « Reprendre » rend la main avec le même décompte ; le volant reste tenu par le jeu ([pause liée](../src/RacingGame.Host/README.md#pause-liée)). **F7** affiche la télémétrie du HUD.

## Principe : physique pure

Le couple envoyé à la base est l'effort de direction calculé par le moteur physique, sans effet inventé. Les curseurs de la page Retour de force ne sont que des **gains linéaires** sur des grandeurs physiques ; à 1 partout, la consigne vaut `NominalGain × T + SteeringSystemNm` : `T` est le couple physique de colonne, et la mécanique de direction du véhicule (`SteeringSystemNm`, voir plus bas) s'ajoute en N·m physiques **hors du poids**. Pesée par le poids 0,19, l'amortissement de 0,7 N·m·s/rad de la Porsche serait divisé par plus de cinq et le volant lâché divergerait à 250 km/h : la mécanique est donc un effort réel du véhicule, non pesé.

**Autorisé** :

1. Le couple de colonne issu des efforts du pneu au contact et de la géométrie de direction (forces, Mz, chasse, déport, Ackermann, rapport).
2. La mécanique de direction du véhicule, en unités physiques et propre à chaque voiture : inertie ramenée au volant, frottement de crémaillère, amortissement de l'assistance, butée de crémaillère. Valeurs sourcées ou marquées « estimation » dans `SPECIFICATIONS.md`.
   L’**assistance de direction** (`physics.steering.assist`) est un mécanisme identifié du véhicule, hydraulique ou électrique : elle fournit une part de l’effort de crémaillère jusqu’à un effort maximal, linéaire sous la saturation, et ne lit que cet effort (jamais un indicateur d’état). Le couple publié `T` et ses trois composantes sont mesurés après elle ; leur somme reste exactement `T`. Absente, `T` est le couple de colonne brut.
3. Une décomposition du couple physique en composantes dont la somme est exactement ce couple (par source d'effort ou par bande de fréquence, filtres complémentaires).
4. Des gains linéaires de l'utilisateur sur ces composantes.
5. La décimation (moyenne des sous-pas) et un lissage passe-bas facultatif réglé par l'utilisateur (0 par défaut).
6. Les sécurités : plafond de sortie, coupure d'un échantillon périmé, rampe de la force globale, neutralisation à la perte de focus, au reset ou à l'arrêt.

**Interdit** :

- un couple dérivé d'un indicateur d'état (utilisation d'adhérence, seuil de glissement, activité de l'ABS ou de l'antipatinage, dérive arrière lissée) au lieu d'un effort ;
- un oscillateur (sinus, impulsion) ;
- une anticipation (avance de phase, extrapolation) ;
- un amortissement, une inertie ou un frottement qui dépend d'un indicateur d'état ou de la vitesse sans mécanisme physique identifié ;
- un gain fixé dans le manifeste sur une partie du signal physique : seul l'utilisateur règle les proportions ;
- toute porte (seuil de vitesse, zone morte) qui modifie la somme des composantes.

**Garde** (assertive) : `FfbPurityScenarios` rejoue une trace Porsche (virage lent, sous-virage, décrochage arrière, freinage ABS, blocage) et exige, force globale 100 %, sans rampe, gains à 1 et lissage 0, que la consigne égale `NominalGain × T + SteeringSystemNm` à moins de 1e-3 N·m (mesuré : 0,000), que `LateralNm + VerticalNm + LongitudinalNm = T` à 1e-4 N·m (résidu maximal 3,8e-6), et qu'un volant immobile sans couple physique reçoive une consigne nulle. `PuritySliders` vérifie la linéarité de chaque curseur sur une même trace déterministe (poids, latéral, charge et route, freinage et motricité, mécanique de direction ; écart inférieur à 1e-3 N·m) et l'affinité du curseur Détails. Sortie : `artifacts/ffb-physique-pure/purete-rapport.txt`. Les vibreurs ne figurent pas dans la trace.

## Du contact à la base

```mermaid
flowchart LR
    P["Physique · couple d’alignement + composantes (N·m)"] --> S["Session · 1 publication par lot (2 sous-pas à 2 000 Hz)"]
    S --> F["RacingGame.ForceFeedback · deux bandes, gains, amortissement, plafond de sécurité"]
    F --> W["DirectInput · force constante signée"]
    W --> B["Base"]
    F --> H["Historique borné · télémétrie du HUD"]
    S -.-> R["Publication séparée · rendu"]
```

Le solveur C# utilise le repère ISO 8855 avec X vers l’avant, Y vers la gauche et Z vers le haut. Un angle ou couple au volant positif tend à braquer à gauche. Le calcul de chaque pivot avant projette `(contact − pivot) × force + moment_du_pneu` sur l’axe orienté vers le haut. La somme transmise à la colonne pondère chaque moment par la dérivée de l’angle de roue selon l’angle volant. Cette transmission rigide tient compte du rapport, de l’Ackermann et du débattement. La colonne est neutre : ce couple d’alignement pur est publié sans frottement de colonne et sans imitation d’assistance ; seule l’assistance physique facultative du manifeste (`physics.steering.assist`, 992 GT3 R et AMG GT3) en retire une part, avec une partition exacte (voir « Chasse mécanique, assistance et poids »). Les moments de pivot et le couple au volant sont en N·m. [Géométrie, pneumatiques et conventions](../src/RacingGame.Physics/README.md#direction-et-retour-de-force)

`PhysicsSession` publie un `SteeringTorqueSample` à chaque pas de simulation (2,5 ms à 400 Hz, 1,25 ms à 800 Hz, 1 ms à 1 000 Hz) ou, à 2 000 Hz, une fois par lot de deux pas de 0,5 ms (moyenne des sous-pas) sur un tampon à lecteur unique exclusivement réservé au FFB. Il contient la tentative, le pas, un horodatage monotone `Stopwatch.GetTimestamp()`, les moments et la validité. Le tick zéro est invalide. Le numéro de tentative demandé change dès la commande de reset. La boucle et le contrôle effectué autour de l’envoi écartent les publications antérieures. Un solveur ou un véhicule sans couple publie une image valide sans couple ; une sortie active attend alors un échantillon valide. [Publication de session](../src/RacingGame.Session/PhysicsSession.cs) · [Boucle temps réel](../src/RacingGame.Session/RealtimePhysicsLoop.cs)

Butée logicielle : le volant virtuel suit la base 1:1 dans la plage `WheelRotationRangeDegrees` jusqu’à la butée du véhicule (`steeringRatio × maximumRoadWheelAngleRadians`). Le dépassement au-delà est publié dans `SteeringLockExcessRad`. Le processeur ajoute un couple de rappel qui monte linéairement jusqu’au plafond de sortie sur la rampe de butée (`rackStopRampRadians` du bloc `physics.steering.system` du véhicule, sinon `SoftLockRampRadians` ; 0,06 rad, environ 3,4°, par défaut), avec un amortissement contre le rebond (`rackStopDampingNmsPerRad`, sinon `SoftLockDampingNmsPerRad` ; 2 N·m·s/rad par défaut). La vitesse est celle du volant physique (angle publié + dépassement) ; l'amortissement croît avec la pénétration (entier au bout de la rampe, donc sans marche à l'impact) et le couple de butée ne tire jamais vers la butée, même au retour rapide. En simulation (volant lâché à 5 rad/s, 0,035 kg·m², mécanique de la 992 GT3 R), la vitesse de rebond vaut 0,76 / 0,85 / 0,94 fois la vitesse d'entrée pour 3 / 4 / 5 ms de retard. Ce couple ne dépend ni du gain global ni du filtre ; seul le plafond le borne. Après toute interruption (première acquisition, arrêt, pause, perte de focus ou d’acquisition, flux périmé, nouvel essai, force globale à 0 %), il repart de zéro et revient en `GainRampSeconds`, sans marche pour un volant resté au-delà de la butée. Avec 1440° réglés sur la base et dans le jeu, une voiture braquant à ±343° au volant bute donc à ±343° au lieu de laisser tourner la base jusqu’à ±720°. La raideur, l’amortissement et le rebond restent à valider sur chaque base. [Réglages](../src/RacingGame.ForceFeedback/ForceFeedbackSettings.cs)

Le module `RacingGame.ForceFeedback` dépend du contrat C# de la session. Il accepte la source en direct ou la même structure créée à partir d’un CSV. Un processeur de remplacement peut reprendre cette entrée et le contrat `IForceFeedbackOutput`. Le traitement est remplaçable par `IForceFeedbackProcessor` (catalogue `ForceFeedbackProcessorCatalog`, choix par l'option « Traitement » de la page Retour de force ; « Physique » est le seul livré) et le matériel est injecté par `IForceFeedbackHardware` : le runtime vit dans `RacingGame.Controls`, l'implémentation DirectInput dans `RacingGame.Controls.DirectInput`. Un adaptateur de remplacement implémente `Status`, `TrySend` et `StopForce`. Le service de commandes de l'hôte (`ControlsService`) possède le runtime. Le worker Windows possède les périphériques DirectInput, lit les axes et boutons de tous les appareils et pilote la force constante sur la sortie sélectionnée. La simulation et l’interface graphique tournent à leurs propres cadences. [Processeur](../src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs) · [Contrat de sortie](../src/RacingGame.ForceFeedback/IForceFeedbackOutput.cs) · [Service de commandes](../src/RacingGame.Host/ControlsService.cs)

Le service suit les publications lorsque sa fréquence effective égale celle des lots et attend jusqu’à deux périodes de lot. À une fréquence inférieure, il moyenne les lots reçus et cadence les envois sur des échéances monotones dont la phase est conservée après un retard. La télémétrie du HUD mesure les envois réussis. Le tampon favorise l’échantillon le plus récent. Si le lecteur saute un pas, le compteur de pas sautés augmente et le filtre utilise l’intervalle entre les échantillons réellement reçus. Une publication vieille de plus de 35 ms par défaut coupe l’effet. À la perte de focus, à une déconnexion, au reset ou à l’arrêt, le runtime neutralise et arrête l’effet. La consigne est actualisée à chaque traitement.

Le bail DirectInput de l’effet dure 50 ms et son renouvellement natif reste à 50 Hz. Ce rythme protège contre les effets persistants si le travailleur s’arrête. Le comportement du bail doit être mesuré sur le pilote et la base. [Projet DirectInput Windows](../src/RacingGame.Controls.DirectInput/README.md) · [Travailleur Windows](../src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs) · [Effet DirectInput](../src/RacingGame.Controls.DirectInput/DirectInputDevices.ForceFeedback.cs) · [Documentation Microsoft](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/ee417952(v=vs.85))

### Fréquence de simulation et de traitement

Les réglages sont enregistrés dans simulation-settings.json (dossier utilisateur du moteur) et chargés au démarrage. L’option « Fréquence de simulation » de la page **Partie** et l’option « Cadence du retour de force » de la page **Retour de force** les modifient ; un nouveau lancement du jeu applique les changements. La physique propose 400, 800, 1 000 Hz (défaut) et 2 000 Hz, le FFB 360 Hz (défaut), 500 et 1 000 Hz. La cadence effective du FFB est limitée à celle des lots physiques.

Le pas reste fixe et la cadence s’appuie sur `Stopwatch` monotone. Si une échéance est dépassée, la boucle rattrape jusqu’à `maxCatchUpBatches` lots en rafale (4 par défaut) et abandonne le retard au-delà (voir « Cadencement : lots de 1 ms, 2 pas de 0,5 ms »). La télémétrie du HUD expose la cadence physique demandée et mesurée, le temps moyen de calcul, le retard de réveil et le nombre d’échéances retardées de plus de 0,1 ms ; côté FFB, elle expose les envois réussis et les échantillons sautés. À 1 000 Hz, une fréquence sélectionnable est une possibilité d’expérimentation, pas une garantie. L’ordonnanceur Windows n’est pas temps réel ; la résolution des minuteurs, la charge du thread, le pilote DirectInput, le firmware et la base peuvent limiter la cadence ou lisser les commandes. Les valeurs obtenues doivent être relevées sur chaque configuration matérielle.

## Base Direct Drive : physique à 2 000 Hz, FFB jusqu’à 1 kHz

Cette chaîne vise une seule cible : une base **Direct Drive**, la **Moza R12 V2** (12 N·m annoncés), en circuit avec la Porsche 992 GT3 R. Aucun réglage n’existe pour les bases à courroie ou à engrenages.

### Cadencement : lots de 1 ms, 2 pas de 0,5 ms

À 2 000 Hz, `RealtimePhysicsLoop` exécute deux pas de 0,5 ms par échéance de 1 ms et publie leur couple moyen. À 400, 800 et 1 000 Hz, chaque échéance exécute un pas.

| Élément | Choix | Réglage |
| --- | --- | --- |
| Minuteur | `CreateWaitableTimerEx` haute résolution, puis attente active sur les **0,7 ms** finales (`MonotonicDeadlineWaiter`) | — |
| Priorité | Thread physique au niveau `Highest` | `highPriority` (défaut `true`) |
| Affinité | Option : épingler le thread physique à un cœur logique | `affinityCore` (défaut : aucune) |
| Rattrapage | Après une échéance manquée, la boucle conserve jusqu’à `maxCatchUpBatches` lots de retard à rattraper et compte les lots excédentaires comme abandonnés. | `maxCatchUpBatches` (défaut 4, 0 à 50) |
| Décimation | Moyenne des 2 sous-pas (couple, composantes, angle du volant) avant publication ; aucun autre filtre | — |

Ces réglages se trouvent dans simulation-settings.json (dossier utilisateur du moteur, à côté de `frequencyHz` et `forceFeedbackHz`) ; ils ne figurent pas dans le launcher. L’attente active consomme environ 0,7 ms par échéance : sur un processeur chargé, épingler le thread physique sur un cœur dédié.

**Envoi.** Le travailleur DirectInput attend les publications lorsque le FFB suit les lots ; à une cadence inférieure, il utilise son minuteur et moyenne les lots reçus. Le thread DirectInput reste propriétaire du périphérique.

**Télémétrie F7.** Le thread physique publie ses mesures après chaque fenêtre d’une seconde de simulation active, même quand le panneau est fermé. Le panneau affiche la dernière fenêtre terminée. Elle contient la cadence physique mesurée et demandée, la cadence des lots, les temps de calcul et les retards de réveil moyens et maximaux, les lots hors budget (calcul supérieur à la période d’un lot), les rattrapages, les lots abandonnés et le délai entre la publication et l’envoi. Le panneau affiche aussi les envois FFB par seconde et les pas FFB sautés. Le scénario « Cadence physique à 400 Hz : fenêtre stable entre deux lectures » vérifie que la lecture préserve la fenêtre terminée.

**Latence logicielle du volant (télémétrie F7 et journal).** Trois délais, en ms, moyenne / 99e centile / maximum sur la dernière seconde : volant → physique (lecture du périphérique jusqu'à la fin du pas qui la consomme), volant → couple envoyé (jusqu'à l'envoi FFB du couple de ce pas, publication et traitement compris) et volant → image construite (jusqu'à la fin de `GameHost.Tick`). L'instant de départ est celui de la lecture par le worker DirectInput (axe rapide) ; sans axe rapide (clavier, mode simulé), celui de la capture de l'image. **L'affichage de l'écran et l'actionneur du volant (moteur, jeu mécanique) ne sont pas compris** : ces deux parties restent à mesurer avec un instrument externe. Le journal de la partie reçoit une ligne de synthèse à l'arrêt. La mesure ne coûte que des lectures d'horloge et quelques écritures dans un anneau de 256 pas (aucune allocation).

**Lien USB et SDK Moza.** Une base USB reçoit au mieux une consigne par milliseconde environ : l’envoi est limité à 1 kHz. Le site de Moza présente un SDK (effets constant, ressort, amortisseur, inertie, frottement et sinus, limites de couple, paramètres moteur) qui s’appuie sur Pit House. La documentation publique consultée ne démontre ni un envoi plus direct, ni un débit supérieur à la force constante DirectInput : il n’est donc **pas intégré** et DirectInput reste le chemin par défaut. À vérifier avec la documentation complète du SDK. 

**Bail de l’effet DirectInput** : l’effet constant a une durée finie de 50 ms. `SetParameters` met la magnitude à jour à chaque consigne (1 kHz) sans redémarrer l’effet, et l’effet est redémarré (`Start`) toutes les 20 ms pour renouveler le bail ; une mise à jour du bail à 1 kHz serait inutile. Le redémarrage toutes les 20 ms reste à écouter au volant (un à-coup serait perceptible dans les vibrations très fines).

### Processeur : composantes physiques, vrais N·m

Le processeur `ForceFeedbackProcessor` n'a ni passe-bas global (hors lissage facultatif) ni effet de son cru. Le couple de colonne physique `T` est publié en trois composantes dont la somme est exactement `T` (1e-4 N·m) :

- `LateralNm = T − VerticalNm − LongitudinalNm` : efforts latéraux et Mz (poids, transfert de charge, allègement à la limite, rappel au décrochage) ;
- `VerticalNm = Σ NormalForcePivotMomentNm × WheelPerColumn` : charge, relief, vibreurs, plat de pneu ;
- `LongitudinalNm = Σ LongitudinalForcePivotMomentNm × WheelPerColumn` : freinage, motricité, blocage, ABS, antipatinage.

`couple demandé = (LateralGain × LateralNm + VerticalGain × VerticalNm + LongitudinalGain × LongitudinalNm) × NominalGain + SteeringSystemGain × SteeringSystemNm`, multiplié par le signe et par la force globale, plus la butée de crémaillère.

#### Filtres et gains

- `FilterHertz` (0 = aucun, 100 Hz au plus) est un lissage facultatif de la somme des composantes. Le curseur **Détails** ajoute `(DetailGain − 1) × (T − passe-bas(T))`, le passe-bas étant réglé par `DetailCutoffHertz` : à 1 il n'ajoute rien, et un couple stable n'a pas de bande haute. Les deux filtres (lissage et passe-bas des détails) utilisent le temps simulé entre échantillons (écart de ticks × pas), comme la mécanique de direction : une rafale de rattrapage de la boucle temps réel, qui publie des échantillons très rapprochés sur l'horloge murale, donne la même sortie qu'une cadence régulière. Seule la fraîcheur (`MaxSampleAgeSeconds`) lit l'horloge murale. Les curseurs sont nommés par la grandeur physique qu'ils amplifient (Efforts latéraux, Charge et route, Freinage et motricité, Mécanique de direction, Détails).
- F7 trace `T` et ses trois composantes. À 1 partout, la consigne vaut `NominalGain × T` (plus la mécanique de direction du véhicule). Le couple de référence est le couple maximal de la base (12 N·m par défaut), la consigne normalisée vaut le couple divisé par ce couple de référence, et le plafond (`OutputLimit` × référence) n'est qu'une **sécurité** : pas de compression, la consigne est linéaire jusqu'au plafond.

Les indicateurs de télémétrie F7 (`SpeedMps`, grip, ABS) restent publiés ailleurs mais ne sont jamais lus par le processeur. Une clé `physics.steering.cues` encore présente dans un manifeste est refusée par le chargeur, avec un renvoi à « Principe : physique pure » ci-dessus.

#### Mécanique de direction

Mécanique de direction : à partir de la vitesse angulaire du volant physique (angle publié avec chaque échantillon plus le dépassement de butée, dérivé entre les instants des lectures du volant puis filtré à `AngularVelocityFilterHertz`. Avec un axe rapide, chaque échantillon porte l’instant de sa lecture, `SteeringReadTimestamp`, moyenné avec l’angle : une entrée tenue sur plusieurs pas ou une moyenne de fenêtre n’avancent pas au rythme des ticks. Sans cet instant, la vitesse est dérivée au pas des échantillons), seul le bloc du véhicule (`physics.steering.system`) produit un couple ; la **butée** (`SoftLockDampingNmsPerRad` en repli) ignore la force globale, seuls sa rampe de reprise et le plafond la bornent. La vitesse du volant est bornée à 40 rad/s et son accélération à 300 rad/s² : au-delà, ce sont des sauts d'entrée (reset, changement de périphérique).

**Mécanique de direction du véhicule**. Le bloc `physics.steering.system` du manifeste (`SteeringSystemSpecs`) décrit la mécanique propre à la voiture, vue du volant : `inertiaKgM2` (roues autour du pivot ÷ rapport², crémaillère, colonne, **moins** la jante de la base, 0), `frictionNm` (Coulomb, 0), `dampingNmsPerRad` (visqueux, 0), `rackStopRampRadians` (0,06) et `rackStopDampingNmsPerRad` (2) pour la butée. La session le transmet au processeur au chargement du véhicule (`PhysicsSession.ConfigureSteeringSystem`, `RealtimePhysicsLoop.SteeringSystem`) ; le solveur ne l'utilise pas. Le processeur calcule `SteeringSystemNm = frottement élasto-plastique − (amortissement·ω + inertie·α)` à partir de l'angle physique de l'échantillon (angle publié + dépassement de butée) et l'ajoute après le poids, avec le gain `SteeringSystemGain`. 0 partout (hors butée) : couple de colonne seul. Sans bloc (`null`), la butée vient de `SoftLock*`. Aucune de ces valeurs ne dépend d'un indicateur d'état ni de la vitesse du véhicule.

Le frottement de Coulomb est élasto-plastique et piloté par l'angle (`FrictionPreSlidingRadians` 0,02 rad), et l'accélération de l'inertie est dérivée d'une vitesse filtrée à 10 Hz (`AccelerationFilterHertz`) : un frottement calculé sur une vitesse issue d'un angle quantifié ferait chasser le volant à l'arrêt (stick-slip). Contrôle `tests/RacingGame.ForceFeedback.Tests/RetourDeForce/FfbStickSlipScenarios.cs` (GT3 R, AMG, Cup).

Porsche 992 GT3 R : inertie 0,02 kg·m², frottement 0,5 N·m, amortissement 0,7 N·m·s/rad (estimations, voir `SPECIFICATIONS.md`). Mesure (le processeur n'ajoute ni avance, ni amortissement, ni inertie, ni frottement hors du bloc du véhicule) : le volant lâché (modèle du scénario, inertie 0,035 kg·m²) se stabilise à 50 / 150 / 243 km/h (0,009 / 0,002 / 0,002 rad après 5 s) ; avec ce bloc à 0, il diverge à 150 et 243 km/h (366 et 316 rad), comme la référence physique seule. Le retard de réponse du pneu rend le ressort d'alignement légèrement négatif en amortissement ; l'amortissement de la crémaillère l'absorbe, sans anticipation. L'inertie du bloc s'ajoute à l'inertie de la jante, que la base fournit elle-même.

| Paramètre (`ForceFeedbackSettings`) | Rôle | Unité | Défaut |
| --- | --- | --- | --- |
| `ReferenceTorqueNm` | Couple maximal de la base | N·m | 12 |
| `OutputLimit` | Plafond de sécurité, part du couple de référence | 0–1 | 1 |
| `NominalGain` | Poids de la direction, gain linéaire (curseur 0 à 1) | — | 0,19 |
| `FilterHertz` | Lissage facultatif de la somme des composantes (curseur Lissage) | Hz, 0–100 | 0 (aucun filtre) |
| `DetailGain`, `DetailCutoffHertz` | Gain linéaire (0–3) de la bande haute de `T` au-dessus de la coupure ; filtres complémentaires : bande basse (passe-bas du premier ordre) + bande haute (reste) = `T` exactement | —, Hz | 1, 20 |
| `LateralGain`, `VerticalGain`, `LongitudinalGain` | Gain linéaire de `LateralNm` (0–2), `VerticalNm` (0–3), `LongitudinalNm` (0–3) | — | 1, 1, 1 |
| `AngularVelocityFilterHertz` | Filtre de la vitesse angulaire de la mécanique de direction | Hz | 40 |
| `SoftLockRampRadians`, `SoftLockDampingNmsPerRad` | Rampe et amortissement de la butée (repli quand le véhicule ne fournit pas `physics.steering.system`) | rad, N·m·s/rad | 0,06, 2 |
| `SteeringSystemGain` | Gain linéaire de la mécanique de direction du véhicule (`SteeringSystemNm`), 0 à 2 | — | 1 |
| `MaxSampleAgeSeconds`, `GainRampSeconds` | Péremption d’un échantillon, rampe de la force globale (et de la butée à la reprise) | s | 0,035, 0,14 |
| `Sign` | Sens de la sortie | ±1 | +1 |

Le poids effectif suit cet ordre : valeur du joueur pour la voiture (réglages par véhicule), sinon défaut du manifeste (`physics.cockpit.steeringWeight`, 0 à 1 ; IndyCar 0,46 : 12 N·m de base pour 26 N·m de colonne ; GT3 R 0,49, AMG GT3 0,40, Cup 0,27 : estimations, voir « Chasse mécanique, assistance et poids »), sinon `NominalGain` du profil actif, qui n'est jamais réécrit par la valeur par voiture.

Les **gains par composante** et le poids se règlent dans la page **Retour de force** du launcher et sont enregistrés dans le profil actif, avec `directDriveRevision` (`ForceFeedbackSettings.CurrentRevision`, 2). `ProfileStore` migre à la lecture un profil de révision inférieure : sans révision (filtre, référence de 80 N·m), il ne garde que `Sign` et la force globale ; en révision 1, il garde `Sign`, `NominalGain` et la force globale ; les gains supprimés (saturation de l'avant, décrochage de l'arrière, ABS, inertie virtuelle, frottement, bande basse) sont oubliés.

### Composantes physiques

| Composante | Source physique | Ce que le pilote ressent |
| --- | --- | --- |
| Latérale (`LateralNm`) | Forces latérales, Mz du pneu (chasse pneumatique), chasse mécanique, torsion statique | Le poids normal, le transfert de charge, l'allègement à la limite (chute de la chasse pneumatique) et le rappel au décrochage |
| Verticale (`VerticalNm`) | Moment de pivot de la force normale (déport) | Le relief, les vibreurs, le plat de pneu (environ 0,002 N·m au volant par mm de plat à 19 Hz) |
| Longitudinale (`LongitudinalNm`) | Moment de pivot des forces longitudinales | Le freinage, la motricité, le blocage, les cycles de l'ABS (rapides et profonds à niveau bas, fins à niveau haut, nuls ABS coupé ou voiture arrêtée) |

**FFB en physique pure.** Sur la Porsche (scénarios `FfbPhysicalScenarios`), le couple d'alignement culmine bien avant le pic d'effort latéral, et le couple de colonne physique garde l'essentiel de son maximum à ce pic ; le rappel physique au décrochage arrière est mesuré 300 ms après +1° de dérive arrière. Les valeurs sont dans « Référence physique seule » et « Allègement avant par la physique ».

**Couple par la crémaillère.** Avec une cinématique de suspension (`kinematics`) et `physics.steering`, chaque moment de pivot est l'effort de crémaillère obtenu par les travaux virtuels (transposée de la jacobienne de la pose appliquée aux efforts et au moment du contact), ramené au volant par le rapport de direction. La partition en composantes latérale, verticale et longitudinale est celle décrite plus haut ; braquage induit, chasse, déport et Ackermann découlent des points d'ancrage, sans effet synthétique. [Cinématique de suspension](../src/RacingGame.Physics/README.md#cinématique-de-suspension)

**Essais restants sur la Moza R12 V2** : sens et niveau du couple au volant Porsche et Mercedes avec la crémaillère ; ressenti du braquage induit et de l'anti-plongée au freinage ; butée de crémaillère ; cadence de 360 Hz tenue en sortie DirectInput réelle (les scénarios ne mesurent que la sortie simulée).

Le contrat des composantes est décrit dans la [documentation de la physique](../src/RacingGame.Physics/README.md#direction-et-retour-de-force). La voiture arrêtée, volant tenu, les composantes verticale et longitudinale restent immobiles.

### Réglages de Pit House pour une base Direct Drive

Pour que le jeu contrôle tout le signal, neutraliser dans Pit House (les libellés exacts sont **à confirmer sur la version installée**) : les filtres propres à la base (filtre de vitesse, lissage du signal), les effets ajoutés par la base (amortissement naturel, inertie naturelle, frottement naturel, centrage adaptatif, amortissement mécanique), la courbe non linéaire de force (la laisser linéaire), tout compresseur de couple ou limiteur de pic et toute assistance de direction. Régler l’angle de rotation de la base sur la même plage que `WheelRotationRangeDegrees`, laisser la force maximale de la base à 100 % (le plafond de sécurité est dans le jeu) et l’intensité de l’effet de jeu à 100 %. Le poids se règle ensuite avec `NominalGain` dans le jeu, pas dans Pit House.

### Mesures de la chaîne de retour de force

AMD Ryzen 7 5700X, .NET 10, Windows 11, Release, `DOTNET_TieredCompilation=0`, Porsche 992 GT3 R. Traces dans `artifacts/ffb-dd-refonte/`.

| Mesure | Résultat |
| --- | --- |
| Solveur à 400 Hz (30 000 pas) | moyenne 25,96 µs/pas, p99 52,1, p99,9 122,8, max 256 µs ; 0 pas au-delà du budget de 2,5 ms |
| Solveur à 4 000 Hz (300 000 pas) | moyenne 25,35 µs/pas ; **lot de 4 pas** : moyenne 101,4 µs, p99 176,6, p99,9 269,4, max 2 599 µs ; 2 lots sur 75 000 au-delà de 1 ms (préemption de l’ordonnanceur ; une autre série à 0) |
| Solveur à 2 000 Hz, défaut du jeu (150 000 pas, `--ffb-benchmark cpu`, série plus récente, machine plus chargée) | moyenne 41,1 µs/pas ; **lot de 2 pas** : moyenne 82,2 µs, p99 117,3, p99,9 135,5, max 250,9 ; 0 lot sur 75 000 au-delà du budget de 1 ms. Boucle temps réel 1 s en régime établi : 2 002 pas/s, 1 001 lots/s, 0 lot abandonné |
| Boucle temps réel à 4 000 Hz (3 essais de 0,85 s) | 3 994–3 996 pas/s (99,9 %), 999 lots/s, calcul moyen 0,12 ms par lot, retards de réveil supérieurs à 0,1 ms : 4 à 71 sur environ 850 échéances, retard maximal 0,22–0,54 ms, 0 rattrapage, 0 lot abandonné |
| Même boucle à 400, 800 et 1 000 Hz | 399–400, 799, 998–999 pas/s ; retard maximal 0,01 à 0,13 ms (premier essai à froid à 400 Hz : 350 pas/s, retard maximal 88 ms, 40 lots abandonnés) |
| Délai publication → envoi (consommateur FFB simulé sur un thread) | moyenne 0,013–0,016 ms, maximal 0,09–0,17 ms à 4 000 Hz |
| Poids par défaut, tour d’Imola (voiture pilotée, volant limité à 4 rad/s) | pic demandé à la base 11,9 N·m pour 40,9 N·m de couple physique, 0 échantillon au-delà du plafond de 12 N·m |
| Virage rapide de 80 m | pic demandé 7,5 N·m pour 38,1 N·m de couple physique |

Les mesures du sous-virage, du survirage, du blocage, de la stabilité et de la cohérence entre cadences sont dans [les tests](../tests/README.md). Les essais au volant sur la Moza R12 V2 restent à faire : réglage de `NominalGain`, ressenti des vibrations de glissement, rappel à 1 à 2° de dérive, redémarrage du bail toutes les 20 ms, charge processeur de l’attente active, et mesure du délai réel entre publication et envoi DirectInput dans la télémétrie F7.

## Référence physique seule

Mesure headless : [`PhysicsOnlyReferenceReport`](../src/RacingGame.Harness/FfbReferenceScenarios.cs), Porsche 992 GT3 R, 400 Hz, poids 0,19, force globale 100 % sans rampe. Le rapport (sans assertion) compare la chaîne livrée, avec la mécanique de direction du véhicule (`physics.steering.system`), au couple de colonne physique seul, mécanique à zéro. Bande haute : signal au-dessus de 8 Hz.

| Manoeuvre | Grandeur | Physique seule | Unité |
| --- | --- | --- | --- |
| Allègement avant (rayon 24 m, jusqu'à la limite) | couple à 98 % du pic latéral / maximum | 91,0 | % |
| Rappel au décrochage arrière (+1°, 300 ms après) | alignement physique | 20,7 | N·m volant |
| Blocage (160 km/h) | bande haute RMS | 0,007 | N·m moteur |
| ABS niveau 8 (160 km/h) | bande haute RMS | 0,112 | N·m moteur |
| Vibreur (arête 7 cm, 9 m/s) | pic de variation du couple | 3,37 | N·m moteur |
| Plat de pneu avant (0,63 mm, 150 km/h) | bande haute RMS | 0,034 | N·m moteur |
| Volant lâché 50 km/h | amplitude après 5 s | 0,002 | rad |
| Volant lâché 150 km/h | amplitude après 5 s | 368 (diverge) | rad |
| Volant lâché 243 km/h | amplitude après 5 s | 316 (diverge) | rad |

Lecture : le couple physique garde l'essentiel de son maximum à la limite avant et le rappel au décrochage arrière ; le signal de blocage, d'ABS et de plat de pneu est faible avant gain (0,007 à 0,11 N·m RMS). Avec la mécanique de direction du véhicule, le volant lâché reste stable aux trois vitesses (0,002 rad après 5 s) ; sans elle, il diverge à 150 et 243 km/h.

**Cibles de la physique seule** : volant lâché stable à 50 / 150 / 243 km/h (< 0,03 rad, < 0,3 rad/s après 5 s) par la mécanique de direction seule ; allègement à 98 % du pic latéral dans la bande de la courbe Mz(α) sourcée (75 à 99 % : la chasse mécanique, dominante, ne descend pas sous 92 % avec la brosse discrétisée) et rappel physique au décrochage conservé ; blocage, ABS et plat de pneu portés par les efforts longitudinaux et la route physiques, amplifiables seulement par les curseurs, sans retomber sous le niveau du vibreur.

### Allègement avant par la physique

Aucun signal ajouté : le pneu avant de la Porsche suit une courbe Mz(α) de slick, et le scénario [`AlignmentTorqueAB`](../src/RacingGame.Harness/FfbPhysicalScenarios.cs) en tire ses seuils.

- L'angle de saturation n'a plus de clé dédiée (`peakSlipAngleLoadExponent` est retirée, plan 123 : refusée par le chargeur, aucun manifeste ne la porte) : il émerge de la brosse discrétisée, comme la chasse (la forme de chasse calée est retirée) ; la roue extérieure, plus chargée, sature plus tard que l'intérieure.
- Les rampes jusqu'à la limite (scénarios de rayon constant, d'anticipation du sous-virage, A/B Mz(α), garde de pureté) s'arrêtent sur la **saturation de l'axe** (utilisation des deux roues avant pondérée par leur charge verticale), non sur la première roue : la roue intérieure atteint 98,5 % avant l'extérieure, et la rampe s'arrêterait à 4,2° au lieu de 7,0°.
- Le rappel au décrochage arrière est purement physique (20,7 N·m, 300 ms après +1° de dérive arrière) : aucun code ne le produit.

**Courbe de référence Mz(α) d'un slick de course.** Mz sort de la brosse discrétisée (`DiscreteBrushModel`, plan 123) : la chasse émerge des éléments de l'empreinte, sans forme calée. Sources publiques : H. B. Pacejka, *Tire and Vehicle Dynamics*, 3e éd., Butterworth-Heinemann, 2012 (chap. 1, modèle à brosses et chasse pneumatique ; chap. 4, Mz de la Formule Magique) ; W. F. et D. L. Milliken, *Race Car Vehicle Dynamics*, SAE, 1995 (chap. 2, couple d'alignement en fonction de la dérive) ; T. D. Gillespie, *Fundamentals of Vehicle Dynamics*, SAE, 1992 (chap. 6, couple d'alignement et chasse pneumatique) ; essais de pneus de Formula SAE (Tire Test Consortium, Calspan TIRF, Hoosier R25B ; Kasprzak et Gentz, SAE 2006-01-3606). Les valeurs ci-dessous sont lues sur la **forme** de ces courbes, pas sur des fichiers de mesure téléchargés : estimation, confiance moyenne.

| Grandeur (normalisée) | Bande de référence | Mesure Porsche (avant, sec) |
| --- | --- | --- |
| Angle du pic de Mz / angle du pic d'effort latéral (MzRatio) | 0,38 à 0,55 | 0,39 (rapport « texture FFB », brosse discrétisée) |
| Mz à l'angle du pic d'effort / pic de Mz | −0,10 à 0,40 | 0,32 (mesure du modèle calé, non remesurée) |
| Couple de colonne physique à 98 % du pic d'effort / maximum | 75 à 99 % (calculé) | 98 % (R98 du rapport, brosse discrétisée) |

Le seuil du couple de colonne vient de la courbe : au pic d'effort, le terme de l'effort latéral au bras de levier mécanique (chasse géométrique 58 mm) et de la charge verticale, plus la part de Mz de la bande de référence, rapportés au maximum du couple de colonne de la rampe. Le bras de levier mécanique porte près de 90 % du couple au pic d'effort : tant que la chasse géométrique reste de 0,165 rad, la physique seule ne peut alléger la colonne que d'environ 10 à 15 % au pic d'effort latéral, même avec une chasse pneumatique entièrement épuisée.

**Seuils des scénarios** : cohérence 400 / 4 000 Hz de la saturation avant à 25 % (la manoeuvre soulève la roue intérieure à 450 N contre 3 900 N, sa charge diffère de 20 % entre les deux pas ; l'alignement physique reste à 5 %) ; plafond de l'essai d'Imola à 1,25 fois 12 N·m, sur au plus 0,05 % des échantillons (au virage le plus lent, le couple physique atteint 56,2 N·m pour un pic demandé de 14,6 N·m).

### Chasse mécanique, assistance et poids

Constat : à la limite avant le volant s'allégeait à peine (R98 94 à 96 %, L9 0,932 de la GT3 R contre [0,40-0,90], couple à 1 g 37,8 N·m GT3 R et 39,6 AMG contre [5-25]) parce que la chasse mécanique au sol portait près de 90 % du couple. Trois changements de données, sans code de solveur nouveau :

- **Chasse mécanique au sol** : l'axe de pivot passait par le centre de roue. Toute la tringlerie avant (`upperInner`, `upperOuter`, `lowerInner`, `lowerOuter`, `tieRodInner`, `tieRodOuter`, `springInner`, `springOuter`, `antiRollOuter`) est translatée en X de la même valeur, `wheelCenter` et `wheelAxis` fixes : angle de chasse, inclinaison, déport, carrossage, braquage induit, longueurs de biellette et Ackermann (position de la biellette relative au pivot) restent ceux de la tringlerie ; seule change la position du centre de roue par rapport au pivot (décalage de moyeu). Chasse au sol, avant → après : GT3 R 57,9 → 28,9 mm (−29 mm, angle 9,46°), AMG 48,7 → 28,7 mm (−20 mm, 8,02°), Cup 45,1 → 29,1 mm (−16 mm, 7,49°). Valeurs visées : 28 à 30 mm, estimations (aucune cote publiée). L'IndyCar (27 mm) n'est pas touchée.
- **Assistance** (`physics.steering.assist`, `highSlope` 0) : GT3 R `kneeNm` 40, `lowSlope` 0,35 (26 % de l'effort, 14 N·m maximum), AMG `kneeNm` 35, `lowSlope` 0,4 (29 %, 14 N·m maximum). Estimations calées pour amener le couple à 1 g dans 15 à 20 N·m, sans source. Elle est linéaire sous la saturation : le rapport couple à la limite / couple maximal n'est pas écrasé, et au-delà de la saturation (colonne de 54 N·m GT3 R, 49 N·m AMG) le couple publié croît de nouveau avec l'effort. La Cup : la fiche dit « assistée électrique » (donnée du mod, sans courbe) ; aucune assistance n'est ajoutée, son couple à 1 g (19,9 N·m avant) restant dans la bande après la chasse. L'IndyCar n'en a pas.
- **Frottement de crémaillère** 0,5 → 0,07 N·m (GT3 R et AMG), comme la Cup au plan 134 : l'argument vaut (la zone morte de 0,5 N·m masque les petits signaux et allonge le retour du volant lâché, 0,073 et 0,091 rad à 50 km/h pour une cible de 0,03) et moins de chasse réduit encore le rappel. Inertie et amortissement inchangés (0,02 kg·m², 0,7 N·m·s/rad) : moins de rappel baisse la raideur de la boucle du volant lâché, donc son amortissement relatif monte. Estimation, **à mesurer** : volant lâché à 50, 150 et 243 km/h.

Estimation du couple à 1 g (calcul à la main, aucune mesure) : la part de la chasse mécanique dans le couple de colonne est supposée de 70 à 90 % (près de 90 % au pic d'effort), donc le couple est multiplié par 0,55 à 0,65 (GT3 R, chasse ÷ 2), 0,63 à 0,71 (AMG) et 0,68 à 0,75 (Cup). GT3 R : 37,8 → 21 à 25 N·m, puis ÷ 1,35 par l'assistance → 15 à 18 N·m. AMG : 39,6 → 25 à 28 N·m, ÷ 1,4 → 18 à 20 N·m. Cup : 19,9 → 13,5 à 15 N·m. À mesurer au banc de limite (`--limit`) : F1, L9, R98, volant lâché.

**Rappel de l'arrière, GT3 R (révision après la deuxième vague)** : les scénarios du retour de force lisaient le gain 0,19 du profil et non `cockpit.steeringWeight` du manifeste (l'essai de rappel de l'arrière annonçait 1,22 N·m au mélange au lieu de 2,7 N·m reçus par le joueur) ; ils lisent maintenant le poids de la voiture, comme le jeu et le rapport de ressenti. Mesure au mélange 300 ms après +1° de dérive arrière (cercle de 20 m, 9 m/s, plein gaz) : 3,7 N·m avant la campagne (19,5 N·m physiques × 0,19), 2,7 N·m avec la chasse de 29 mm et le poids 0,42 (6,4 N·m × 0,42), 4,1 N·m avec la chasse de 40 mm et le poids 0,49 (8,4 N·m × 0,49) ; dans les 50 ms qui suivent +1° : 0,66, puis 1,03 N·m (seuil 1 N·m). Cause : la chasse mécanique est le seul terme du couple de colonne qui suit l'effort latéral avant au moment où l'arrière part (à +1° l'avant glisse de 1,1° et le `Mz` du pneu, qui culmine à 1,2°, ne croît plus) ; la réduire de moitié et diviser par 1,35 par l'assistance a donc retiré le rappel plus que le couple à 1 g. Mesures des scénarios du retour de force (GT3 R ; `--feel-report` et banc `--limit` à refaire) : chasse 29 → 36 → 40 mm : rappel physique à 50 ms 1,57 → 1,97 → 2,14 N·m ; couple de colonne à 0,4 g 11,1 → 12,3 → 12,9 N·m ; couple mélangé à 98 % du pic d'effort (L9) 88 → 91 → 93 % du maximum (cible 90 % : dépassée de 3 points). Valeurs retenues : chasse 40 mm (décalage du moyeu de +11 mm de toute la tringlerie avant, mêmes règles que ci-dessus) et poids 0,49 : estimations, sans source ; couple à la base à 0,4 g 4,65 → 6,3 N·m, pic demandé du virage rapide 9,9 N·m (plafond 12 N·m) ; le joueur règle le poids par voiture. Restent en échec, à examiner : début de dérive du train arrière (couple à +2° 1,20 fois celui du régime établi pour 1,4 attendu, quelle que soit la chasse), virage lent sur mouillé (pic 1,02 fois le couple établi pour 1,12 attendu) et pic de `Mz(α)` à 29 % de l'angle du pic d'effort (30 % attendu ; seuls le frottement de glissement et la raideur de brosse le déplacent, et la baisse du premier hors de 85 à 95 % cités plus haut ne se défend pas). Depuis la correction du plancher, qui frottait la route et chargeait l'avant, et la masse à vide réelle : 3,5 N·m physiques et 1,7 N·m au mélange sur le même essai, comme l'AMG (3,7 et 1,5) ; seuils à 3 et 1,4 N·m. Ressenti au volant à juger en jeu.

**Poids par voiture** (`cockpit.steeringWeight`), recalculés pour que le couple à la base à 1 g reste celui d'avant (0,19 × 37,8 = 7,2 N·m GT3 R ; 0,19 × 39,6 = 7,5 N·m AMG ; 0,19 × 19,9 = 3,8 N·m Cup) : GT3 R 0,49, AMG 0,40, Cup 0,27. Le plafond de 12 N·m n'est pas rapproché : le rapport couple de pointe / couple à 1 g ne croît pas (la saturation et la chasse réduite l'abaissent), le pic demandé du virage rapide de 80 m reste d'environ 7,5 N·m. Aucun poids n'est enregistré par le joueur (`vehicle-settings.json` : `null` partout) ; un poids enregistré primerait sur ces défauts. Le profil actif (`nominalGain` 0,19) n'est plus lu pour ces trois voitures.

Les mesures chiffrées des sections « Référence physique seule » et « Allègement avant par la physique » (chasse géométrique 58 mm, 0,19) datent d'avant ce changement et ne sont pas remesurées.

### Allègement par aquaplanage

Aucun signal ajouté : sous un film d'eau, la portance `λ` de chaque roue multiplie l'adhérence par `1 − 0,85 λ` et retire à l'empreinte de la brosse discrétisée une part `2λ` de sa longueur (charge parabolique tronquée à `ξ_W = 1 − 2λ`, [tire-model.md](tire-model.md)). Aucun facteur ne s'applique à la chasse : le couple d'auto-alignement et le couple de colonne suivent d'eux-mêmes la charge restante quand les roues avant décollent. Sans film d'eau, λ vaut 0, l'empreinte est entière et l'adhérence intacte.

### Cohérence mouillé

Le scénario `IA mouillée` (`WetAiScenarios`, retiré au plan 127 : couvert par la course `a-pluie-essuie-glace-gt3r`) compare, sur un virage tenu (R 30 m, 12 m/s, Porsche slick), le couple de colonne établi sur `TarmacWet` à celui sous 2 mm d'eau uniforme sur asphalte sec : écart mesuré sous 0,1 % (16,87 N·m contre 16,86 N·m), seuil ± 5 %.

### Efforts longitudinaux et route par la physique

Vérification, sans nouveau signal et sans gain du manifeste : blocage, ABS, patinage et antipatinage passent par le moment des efforts longitudinaux autour du pivot (`LongitudinalForcePivotMomentNm` × rapport, `LongitudinalNm`), le plat de pneu par le moment de la charge verticale (`VerticalNm`).

- Scénario [`LongitudinalPhysicalFelt`](../src/RacingGame.Harness/FfbLongitudinalScenarios.cs), 400 et 4 000 Hz, colonne avant le poids 0,19, au-dessus de 8 Hz. Blocage (sans ABS, 32 m/s) : RMS 0,44 / 0,49 N·m, pic à 19 / 21 Hz. ABS niveau 8 (160 km/h) : RMS 0,61 / 0,49 N·m, pic à 19 / 20 Hz, pour 17,7 / 20,3 cycles par seconde et par roue du modulateur : le pic suit la fréquence des cycles. Soit environ 0,1 N·m au volant à 0,19, comme la mesure de la physique seule.
- Plat de pneu : la route (hors gain de 56, absent du manifeste) vaut 0,0028 N·m au volant pour 1,35 mm à 19 Hz, soit 0,002 N·m/mm, contre 0,0006 sans plat.
- Patinage et antipatinage : sur la Porsche (propulsion) ils ne mettent aucun effort longitudinal sur les pivots avant (0,0003 N·m RMS) ; ils se sentent par le décrochage arrière (composante latérale).
- Cause de la faiblesse : le bras de levier de l'effort longitudinal et de la charge autour du pivot est le déport au sol (12 mm sur la Porsche, estimation). Aucune correction de physique n'est faite (changer le déport décalerait la fiche cible et la direction) ; le niveau se règle par les curseurs « Freinage et motricité » (0 à 3) et « Charge et route » (0 à 3). À fond, le plat de pneu reste à environ 0,02 N·m/mm en consigne : le ressenti du plat dépend de la base et des essais matériels.
- Le seuil de `SteeringCue` sur la consigne à la fréquence de roue (1,5 fois le couple pur) a un plancher de 2 mN·m : à 0,0005 N·m le rapport ne mesure plus que la mécanique de direction.

### Carcasse et carrossage de la Porsche

Le carrossage avant (−2,3°, pente −0,17°/cm) et la relaxation longitudinale à 0,05 m ne changent presque pas le couple physique de la référence ci-dessus ; valeurs et raisons dans les [spécifications de la Porsche](../content/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md#carcasse-et-carrossage-valeurs-estimées). Le délai de 90 % de Mz à l'entrée en virage (échelon de volant, 30 m/s) vaut 12,5 ms, avec un dépassement de 0,39 %.

- Un carrossage avant plus fort (−0,06 rad, −0,6 rad/m) ou une poussée de 0,4 et plus fait échouer la cohérence 400 / 4 000 Hz du blocage et l'A/B Mz(α).
- La carcasse latérale ressort-amortisseur est la seule à retarder la montée de Mz (25 ms à ζ = 1, 172 ms à ζ = 1,5). Elle reste désactivée : elle fait échouer la continuité du braquage de l'IA et le plafond FFB à Imola, et un retard de Mz n'est pas un défaut de retour de force mais de pilote IA à réétalonner.
- Les gardes de la fiche cible (g latéral, freinage, Imola) valent 1,50 / 1,64 / 1,74 g, 118 m et 120,6 s en quasi-statique.

Essais Moza R12 V2 à faire par l'utilisateur : entrée en virage, transitions gauche-droite, freinage en appui.

### Volant décentré après un choc

En `Full`, un choc de roue décale le pincement, le carrossage et la crémaillère (`docs/degats.md`, « Train roulant et pneus ») : les roues avant ne sont pas droites à volant droit. Le couple au volant vient toujours des moments de pivot ; il devient asymétrique sans code propre au retour de force (Porsche, frottement de 40 km/h : couple moyen volant fixe 2,0 N·m contre 0,15 N·m). Essai Moza R12 V2 à faire par l'utilisateur : sensation après un choc.

### Rapport « texture FFB » et direction (option A)

- Rapport : test « texture FFB » (`./tools/test.ps1 -Palier reference -Only Ffb`), quatre voitures à 1 000 Hz (allègement, ripage, volant lâché).
- Plan 134, Cup et IndyCar à 1 000 Hz. R98 mesure la fraction de couple encore présente lorsque la force latérale avant atteint 98 % de son pic. L’allègement vaut 100 % moins R98. Le changement de frottement agit sur le lâcher, sans changement de R98 ni de la trajectoire à angle imposé.

| Voiture | Frottement avant → après (N·m) | R98 | Lâcher à 50 km/h (rad) | Lâcher à 150 km/h (rad) |
|---|---|---|---|---|
| 992 GT3 Cup | 0,50 → 0,07 | 96,088 % | 0,17567 → 0,026407 | 0,017184 → 0,0026144 |
| IndyCar Road | 0,22 → 0,12 | 92,715 % | 0,18421 → 0,095062 | 0,010927 → 0,001324 |

`TextureReport` effectue un passage par mesure sur asphalte sec, avec les pneus initialement à 20 °C et la configuration par défaut de chaque voiture. Le lâcher mesure le maximum absolu de l’angle entre 5 et 8 s avec un poids de 0,19. L’IndyCar utilise 0,46 en jeu par défaut. La mesure à 243 km/h est indisponible sur les deux voitures car `ReleasedWheel` limite la consigne à 66 m/s (237,6 km/h). La Cup atteint cette consigne. L’IndyCar atteint 58,83 m/s après 150 s dans cet essai. Ces résultats ne donnent pas leur vitesse de pointe.

Le tableau isole le changement de frottement à géométrie constante. Après déplacement de la rotule de l’IndyCar, les [mesures de direction](../content/vehicles/indycar_2026_road/SPECIFICATIONS.md#comparaison-de-la-chasse-et-de-la-balance-aérodynamique) distinguent le rapport de texture, la rampe à chaud et le banc de limite.

Historique antérieur au plan 134

- R98 (couple restant à 98 % du pic) : Porsche GT3 R 87,7 %, Porsche GT3 Cup 82,9 %, AMG GT3 83,0 %, IndyCar 90,9 % ; MzRatio 0,458 / 0,503 / 0,502 / 0,526 ; hauteur H IndyCar 64.
- Volant lâché à 50 km/h : amplitude 0,073 à 0,185 rad, hors cible ; écart accepté, dû à la zone morte du frottement de crémaillère (0,5 N·m).
- Direction : frottement de direction IndyCar 0,3 N·m (estimation, non sourcé).
- Masse de bande (partie C′) abandonnée par décision de l'utilisateur : aucun changement de solveur.

### Couple de colonne en virage et au débraquage

Le test [FfbColumnTests](../tests/RacingGame.Reference.Tests/Lents/FfbColumnTests.cs) lance un passage par voiture à 1 000 Hz sur asphalte sec et plat, pneus préchauffés à leur optimum, air à 20 °C. Après 4 s sur un cercle gauche de 24 m, la consigne passe de 11,5 m/s vers la limite à 0,6 m/s². Le pilote ouvre ensuite la direction linéairement en 1 s à pédales fixes. Les vitesses diffèrent entre voitures et les conditions thermiques diffèrent du rapport de texture. Le tableau utilise la géométrie initiale de l’IndyCar (rotule X 1,5021 m) et les réglages par défaut de gomme et de charge (slicks et 27,662 kg de carburant sur l’IndyCar).

Couples signés à la colonne en N·m, avant traitement. Chaque roue utilise sa démultiplication instantanée. Mz désigne le moment propre en roulement et Fy la contribution de la force latérale au pivot. Le rapport détaillé donne aussi les contributions verticale, longitudinale, de torsion et gyroscopique (ces deux dernières regroupées). La somme sur les deux roues reproduit la colonne à moins de 0,000007 N·m sur les 15 307 pas Cup et 15 367 pas IndyCar.

| Voiture et phase | m/s | Mz total | Fy intérieur | Fy extérieur | Colonne |
|---|---:|---:|---:|---:|---:|
| Cup au pic de colonne | 17,82 | −3,20 | −2,88 | −14,42 | −21,42 |
| Cup à 98 % de force avant | 18,81 | −1,03 | −2,39 | −16,23 | −20,64 |
| Cup après 0,5 s de débraquage | 19,94 | −2,71 | −2,21 | −14,90 | −20,35 |
| IndyCar au pic de colonne | 17,53 | −2,06 | −2,51 | −4,34 | −9,66 |
| IndyCar à 98 % de force avant | 19,12 | −0,40 | −2,48 | −5,21 | −8,97 |
| IndyCar après 0,5 s de débraquage | 19,94 | −2,74 | −1,82 | −4,07 | −9,01 |

Sur la rampe, la force latérale de la roue extérieure agit par la géométrie de direction et compense une grande partie de la baisse de Mz. Le couple restant atteint 96,372 % sur la Cup et 92,859 % sur l’IndyCar. Entre le début et la moitié du débraquage, la valeur absolue du couple remonte de 18,98 à 20,35 N·m sur la Cup et de 8,56 à 9,01 N·m sur l’IndyCar. Ces mesures n’impliquent aucune cible externe.

Avec la géométrie livrée (rotule X 1,4991 m), le même essai à chaud donne un R98 de 94,546 % sur l’IndyCar et de 96,372 % sur la Cup. L’allègement atteint donc respectivement 5,454 % et 3,628 %. Le gain d’effort de l’IndyCar en courbe rapide s’accompagne d’un allègement moins net à la limite. Le contrôle final des 13 tests FFB de référence passe sur les deux configurations. La comparaison à la jante reste à faire.

### Restitution physique aux poids de direction des voitures

[FfbDeliveryTests.PhysicalOutput](../tests/RacingGame.Reference.Tests/Lents/FfbDeliveryTests.cs) mesure un passage par cas sur sec à chaud, avec les alternés et 20 L sur l’IndyCar. Poids Cup 0,19 et IndyCar 0,46. Sortie simulée 12 N·m, gain 100 %, rampe désactivée, pas de 1 ms. Les colonnes donnent les maxima absolus indépendants en N·m. Le frottement est la différence de commande avant plafond par rapport au même signal rejoué sans frottement sec, à inertie et amortissement identiques.

| Voiture et manœuvre | Colonne | Commande | Sortie | Frottement | Pas écrêtés |
|---|---:|---:|---:|---:|---:|
| Cup, lâcher 50 km/h | 13,434 | 1,672 | 1,672 | 0,070 | 0/8000 |
| Cup, lâcher 150 km/h | 11,456 | 1,566 | 1,566 | 0,070 | 0/8000 |
| Cup, inversion | 16,557 | 8,847 | 8,847 | 0,070 | 0/1000 |
| Cup, freinage | 16,773 | 3,203 | 3,203 | 0,014 | 0/500 |
| Cup, vibreur | 164,303 | 31,218 | 12 | 0 | 2/1000 |
| IndyCar, lâcher 50 km/h | 8,838 | 3,375 | 3,375 | 0,120 | 0/8000 |
| IndyCar, lâcher 150 km/h | 9,466 | 3,677 | 3,677 | 0,120 | 0/8000 |
| IndyCar, inversion | 10,301 | 6,279 | 6,279 | 0,120 | 0/1000 |
| IndyCar, freinage | 8,332 | 3,891 | 3,891 | 0,059 | 0/500 |
| IndyCar, vibreur | 216,064 | 99,389 | 12 | 0 | 3/1000 |

Lâcher avec jante de 0,035 kg·m² et observateur initialisé à l’angle de départ. Maximum entre 5 et 8 s à 50 puis 150 km/h, Cup 0,02773 et 0,00160 rad, IndyCar 0,03651 et 0,00117 rad. L’IndyCar reste au-dessus du repère de 0,03 rad à 50 km/h. Les conditions diffèrent du banc de texture à poids commun.

Inversion de ±0,6 rad à 2 Hz depuis 22 m/s. Frein à 40 % sur 0,5 s après quatre secondes sur le cercle de 60 m à consigne de 22 m/s. Seule l’arête de 7 cm à 9 m/s écrête. Aucun gain ajouté pour le relief. L’âge logique maximal est nul par construction, le calcul et l’envoi simulé partagent le même horodatage. Aucun pas manqué.

À vérifier sur la même jante à effort égalisé en courbe sous la limite, en consignant base, couple déclaré, gain, filtrage, rotation et cadence. Comparer les corrections rapides, le relâchement du frein et la reprise de l’effort après le vibreur. Mesurer séparément retard matériel et saturation réelle. Les valeurs de banc ne constituent pas une consigne de puissance matérielle.

## Configurer et essayer sous Windows

Dans le launcher, la page **Partie** propose la fréquence de simulation (400, 800, 1 000 Hz par défaut, 2 000 Hz) et la page **Retour de force** la cadence FFB (360 Hz par défaut, 500, 1 000 Hz), limitée par la cadence des publications physiques. Ces choix sont enregistrés dans simulation-settings.json et prennent effet au prochain lancement du jeu.

1. Ouvrir la page **Retour de force** du launcher. Hors partie, tous les réglages sont modifiables. Une partie liée laisse régler les curseurs à distance, mais la sortie, le test d'effet et la page **Commandes** restent inactifs : le jeu tient le volant. Le mode **Simulé** permet de vérifier le couple dans la télémétrie F7 du jeu. **DirectInput** permet de choisir une base et son actionneur (**Sortie et actionneur**) indépendamment de l’axe de direction. Un nouveau profil matériel propose un gain de 0 %. [README du launcher](../src/RacingGame.Launcher/README.md)
2. Pour tester une sortie DirectInput, tenir le volant, mettre le launcher au premier plan, choisir la base et lancer **Lancer un essai bref**. L’essai dure 0,8 s au maximum, avec une montée et une descente de 150 ms. Sa force est limitée à 5 % ou au plafond configuré si celui-ci est inférieur. Le bouton **Arrêter**, le changement de page, la fermeture de la fenêtre, la perte de focus, la perte d’acquisition et la déconnexion arrêtent l’essai ; une interruption exige un nouvel essai volontaire.
3. Avec l'option **Test à faible force** activée (défaut), le même plafond de 5 % s’applique à la conduite DirectInput en spéciale. Après l’essai, régler le gain par petits incréments. Si la base pousse dans le sens du braquage, revenir à 0 % et vérifier le réglage **Sens**.
4. Chaque réglage est appliqué et enregistré aussitôt dans le profil actif. En spéciale, le jeu acquiert exclusivement la sortie sélectionnée lorsque le gain est positif. La page **Retour de force** (état du volant) et la télémétrie F7 affichent les états de détection et d’acquisition.

#### Réglages de la page Retour de force

Ces options (groupe `ffb` du catalogue de l'hôte) sont enregistrées dans le profil actif, sauf la cadence, enregistrée dans simulation-settings.json. Les cinq curseurs de mélange (efforts latéraux, charge et route, freinage et motricité, mécanique de direction, détails) n'apparaissent que pour un traitement qui les lit ; le traitement « Physique » les lit.

| Option | Fonction | Plage | Défaut |
| --- | --- | --- | --- |
| Mode (`ffb.mode`) | Désactivé, Simulé ou DirectInput ; effet au prochain départ | — | Désactivé |
| Gain général (`ffb.gain`) | Force globale du profil, partagée avec le réglage en roulant. À 0 %, le service arrête la sortie de conduite | 0 à 100 % | 0 |
| Traitement (`ffb.processor`) | Étage de traitement (catalogue `ForceFeedbackProcessorCatalog`) | « Physique » | Physique |
| Limite de sortie (`ffb.outputLimit`) | Plafond de sécurité de la consigne, part du couple de référence : 50 % limite la consigne à 6 N·m pour 12 N·m | 0 à 100 % | 100 |
| Test à faible force (`ffb.lowForceTest`) | Limite la conduite DirectInput à 5 % | oui / non | oui |
| Sens (`ffb.sign`) | Normal conserve le signe physique, Inversé le change | — | Normal |
| Couple de référence (`ffb.referenceTorque`) | Couple maximal de la base, correspondant à 100 % de consigne (12 N·m pour une Moza R12 V2) | 0,01 à 10 000 N·m | 12 |
| Poids de la direction (`ffb.nominalGain`) | Gain linéaire du couple mélangé ; réglage du joueur **par voiture** (fichier des réglages par véhicule, clé `steeringWeight`) | 0 à 1 | 0,19 (profil) ; IndyCar 0,46, GT3 R 0,49, AMG 0,40, Cup 0,27 (manifeste) |
| Efforts latéraux (`ffb.lateral`) | Gain de `LateralNm` | 0 à 2 | 1 |
| Charge et route (`ffb.vertical`) | Gain de `VerticalNm` | 0 à 3 | 1 |
| Freinage et motricité (`ffb.longitudinal`) | Gain de `LongitudinalNm` | 0 à 3 | 1 |
| Mécanique de direction (`ffb.steeringSystem`) | Gain de la mécanique de direction du véhicule | 0 à 2 | 1 |
| Détails, bande haute (`ffb.detail`) | Gain de la partie du couple au-dessus de la coupure ; sans effet sur un couple stable | 0 à 3 | 1 |
| Lissage (`ffb.filter`) | Passe-bas facultatif de la consigne | 0 à 100 Hz, 0 = aucun | 0 |
| Coupure des détails (`ffb.detailCutoff`) | Fréquence qui sépare bande basse et bande haute | 1 à 500 Hz | 20 |
| Âge maximal d'un échantillon (`ffb.maxSampleAge`) | Durée pendant laquelle le dernier échantillon peut alimenter l'actionneur | 5 à 100 ms | 35 |
| Rampe de gain (`ffb.gainRamp`) | Temps pour parcourir la plage du gain ; le passage à 0 % coupe l'effet dès le prochain passage du service | 0 à 5 000 ms | 140 |
| Cadence du retour de force (`ffb.rate`) | Fréquence d'envoi à la base ; effet au prochain lancement | 360, 500 ou 1 000 Hz | 360 |

Tous les gains valent 1 (lissage 0) par défaut : la consigne est alors le couple physique pesé. Les actions de réglage au volant (`FfbTune*`) parcourent le gain général, le poids, les cinq curseurs de mélange et le lissage.

DirectInput reçoit une force constante entre −10 000 et +10 000. Un pourcentage dépend de l’échelle DirectInput, de la calibration, du logiciel de la base et du pilote. La mise à jour réussie signifie que l’adaptateur a accepté et transmis une consigne. La télémétrie peut afficher le couple mesuré si un adaptateur fournit une mesure mécanique fraîche. La sortie DirectInput et la simulation signalent cette mesure comme indisponible.

## Lire le hub et régler le gain sur une spéciale

La courbe en N·m montre le couple physique brut en bleu et le couple traité (composantes, poids, mécanique, signe, gain et plafond) en vert ; l’orange indique les zones saturées. Les trois composantes physiques sont tracées en jaune (efforts latéraux), vert clair (charge et route) et rose (freinage et motricité). Le second graphique présente la dernière consigne envoyée avec succès en pourcentage, ou la consigne simulée. Le panneau affiche le statut, la cadence physique et FFB, les pics absolus brut et traité sur 2,5 s, la proportion de points saturés, les pas FFB sautés et, si l’adaptateur en fournit une, le couple mesuré à la base. Une commande périmée disparaît du relevé courant et la courbe affiche une coupure.

Le gain est commun à la page **Retour de force** et au réglage en roulant. Comparer les pics et la saturation sur le même passage, avec des vitesses et trajectoires proches. Monter le gain pour rendre visibles les réactions faibles. Le diminuer si la saturation masque régulièrement les pics et les reprises d’adhérence. À plafond inchangé, l’augmentation du gain réduit la marge avant saturation. La valeur est sauvegardée dans le profil actif.

## Compiler, enregistrer et rejouer

Depuis la racine du dépôt, avec le SDK .NET 10. Les chemins CSV de sortie doivent être libres.

```powershell
dotnet build RacingGame.sln
dotnet run --project src/RacingGame.DevTools -c Release -- --ffb-benchmark cpu
dotnet run --project src/RacingGame.DevTools -c Release -- --ffb-trace direction.csv
dotnet run --project src/RacingGame.DevTools -c Release -- --ffb-replay direction.csv gain-25.csv --gain 25 --filter-hz 35 --gain-ramp-ms 0
dotnet run --project src/RacingGame.DevTools -c Release -- --ffb-replay direction.csv gain-100.csv --gain 100 --filter-hz 35 --gain-ramp-ms 0
dotnet run --project src/RacingGame.DevTools -c Release -- --ffb-replay direction.csv gain-0.csv --gain 0 --filter-hz 35 --gain-ramp-ms 0
```

La trace brute contient l’état de validité, les forces, les charges, les glissements, `Mz` et les moments de pivot. Le rejeu calcule le filtre, le couple avant et après plafond, la consigne simulée et la saturation à partir du temps de la trace. Les lignes des trois rejeux se comparent par tentative et pas. Pour mesurer le retard d’un transitoire, comparer le temps de montée et le temps du pic du couple brut et filtré, avec le même gain et un plafond suffisamment haut pour conserver la forme. Le compteur de pertes part de zéro à chaque essai. Dans un CSV complet, les intervalles restent ceux du solveur. Dans le jeu, les pas sautés, le délai du service et celui du pilote s’ajoutent au filtre. [Guide des tests](../tests/README.md)

Les scénarios « contrôles : » et « options : réglage au volant » du headless vérifient le test d’effet et le réglage au volant de l’hôte ; la page Retour de force du launcher se contrôle à l’écran.

## Diagnostic

| Symptôme | Vérification |
| --- | --- |
| Couple brut absent | Attendre un pas valide après le reset et vérifier le flux dans la télémétrie F7. Avec un véhicule ajouté, vérifier le bloc `physics.steering` du manifeste. Un solveur sans couple expose « Couple physique indisponible » avec une sortie disponible. |
| Bon couple brut et sortie muette | Vérifier le mode, le gain, le focus, le périphérique et son axe actionneur. Pendant la configuration, l’essai volontaire est le seul à envoyer une force. |
| Sens inversé | Comparer le signe du couple brut et celui de la courbe traitée, puis vérifier le sens de la base à très faible force. Corriger **Sens** si la convention du pilote est inversée. |
| Oscillations | Relever si elles apparaissent dans le couple brut, après le filtre ou uniquement à la base. Consigner le gain, la coupure, le mode de la base et la cadence. Réduire la force pendant le diagnostic. |
| Pointes aplaties | Utiliser le taux de saturation et comparer le traitement avec le signal brut. Réduire la force globale avant de revoir le plafond de sortie. |
| Coupures | Relever le statut de la télémétrie F7 et les pas sautés. Si le flux reste frais, contrôler les pertes d’acquisition et la cadence dans le journal. |

## Régler en roulant

L'[atelier voiture](../tools/car_workshop/README.md) (`tools/atelier-voiture.cmd`) change les réglages de direction, de pneus et de freins pendant la conduite, bascule entre deux réglages au même virage et chiffre l'écart sur huit essais normalisés.

## Calibration et référence

Les profils de retour de force reposent sur des estimations de géométrie, d’assistance, de torsion et de chasse pneumatique. Chaque profil réutilise le rapport de direction et les paramètres d’adhérence de son manifeste. La référence est la Porsche 992 GT3 R.

Sur sol meuble, la rugosité du catalogue devient un profil de hauteur de route, fonction de la position, de la longueur d'onde et de l'enfoncement, ajouté à l'écrasement du pneu : les bosses passent par la raideur du pneu puis par la suspension, sans force injectée. Le couple au pivot inclut aussi les forces de compactage et de poussée latérale ; la direction s'allège sur l'herbe où la chasse pneumatique du profil est faible. Ces efforts suivent la même chaîne physique que les autres forces de roue. La texture supplémentaire de sol est nulle sur l'asphalte.

Les contrôles headless mesurent la cohérence interne et les régressions du modèle. Pour remplacer les estimations, relever l’alignement et le déplacement de la géométrie selon le braquage et le débattement, les charges statiques, les forces et `Mz` du pneu selon la charge et les glissements, puis le couple d’une colonne instrumentée selon l’angle, la vitesse et l’assistance. Les données de compliance de la direction restent à mesurer.

### Porsche 992 GT3 R

#### Chasse et rétention

La chasse du pneu avant de la Porsche n'a plus de forme calée : elle émerge de la brosse discrétisée (plan 123). La longueur de relaxation latérale est celle du sec, sur sec comme sur mouillé. Il n'y a pas de facteur de rétention du couple de route : le chargeur refuse la clé `roadTorqueRetention` du bloc `physics.steering` (le couple de colonne est le couple physique seul). La chasse décroît au voisinage de la limite, comme la brosse le produit ; l'allègement du volant tient à cette chute et à la chasse géométrique.

#### Modèle à brosses

La chasse et l'effort latéral sortent de la même empreinte ([modèle](tire-model.md#modèle-defforts-à-brosses)). Le couple monte davantage avant la limite, puis chute nettement plus fort quand l'avant sature : l'allègement est marqué et précoce. Sur un virage rapide de 80 m, le pic demandé à la base reste sous le plafond (7,5 N·m pour 38,1 N·m de couple physique, voir « Mesures de la refonte »). La proximité de ressenti avec rFactor 2 reste à évaluer au volant, sur la même base et avec un effort établi égalisé.

#### Bosses et rejeu

La série de bosses arrondies est construite sur une piste triangulée déterministe. Chaque résultat est la différence avec le passage plat à mêmes commandes et même phase. Le couple indiqué est brut, avant traitement FFB.

| Relief et conditions | Charge différentielle | Couple brut |
| --- | ---: | ---: |
| 5 mm × 40 cm, 9 m/s, AVG | 795 N | 0,522 N·m |
| 10 mm × 25 cm, 9 m/s, AVG | 1 751 N | 1,541 N·m |
| 20 mm × 10 cm, 9 m/s, AVG | 17 880 N | 34,177 N·m |
| 10 mm × 25 cm, 20 m/s, phase 0 | 2 573 N | 1,705 N·m |
| 10 mm × 25 cm, 9 m/s, en virage | 1 714 N | 2,616 N·m |

Les bosses de 5, 10 et 20 mm sur 10, 25 et 40 cm produisent toutes une variation de charge et un couple brut sous la roue avant ciblée. Le détail reste localisé lors des passages AVG/AVD ; le passage symétrique de 10 mm/25 cm crée 0,010 N·m d’écart de direction. Pour le 10 mm/25 cm à 9 m/s et phase décalée d’un demi-pas, le couple brut vaut 1,82/2,00/1,90 N·m à 400/800/1 000 Hz pour l’AVG ; l’AVD donne la réponse miroir. Le retard brut entre le pic de charge et celui du couple reste dans ±2,5 ms. Le joint coplanaire reste à 0 N·m. Comme le support triangulé contient déjà le relief et que la charge ainsi que le pivot le transmettent, `SampleTireSupport` et `TrySampleTireContact` n'ajoutent aucun bruit artificiel.

Le lissage facultatif (`FilterHertz`) a une constante de temps de 1000 / (2π f) ms : 10,61 ms à 15 Hz, 4,55 ms à 35 Hz, 2,27 ms à 70 Hz. Il retarde et atténue d'autant les transitoires brefs comme les bosses ; à 0 (défaut), il n'ajoute aucun retard.

Le banc `--ffb-benchmark realtime` de `RacingGame.DevTools` mesure le thread physique à pas fixe en headless (cadence, retard de réveil, rattrapages, lots abandonnés, délai publication → envoi). Il dépend de l’ordonnanceur, ne mesure ni le pilote DirectInput ni la réponse de l’actionneur, et ne justifie aucun changement de cadence par défaut. La télémétrie F7 garde ses métriques de cadence, âge d’échantillon, pas FFB sautés et envois acceptés pour l’essai Windows.

### Comparaison rFactor 2 et validation matérielle

Studio 397 documente l’afficheur de réglage FFB du mode développeur (`Ctrl+V`) et des réglages de base pour des bases MOZA. Ces pages décrivent les outils et réglages matériels ; elles ne fournissent pas une mesure comparable du couple de pneu ou des bosses. Les chiffres ci-dessus comparent seulement les traces de RacingGame ; ils ne prétendent pas reproduire rFactor 2. Une comparaison physique demande le même volant, la même jante, la même rotation, le même réglage de base, des masses/charges avant et pneus rapprochés, le même rayon, la même accélération latérale et la même surface. Égaliser d’abord perceptivement l’effort médian sous la limite, puis mesurer les deux bases à la jante pour comparer pente, chute, reprise et détail du relief. [Mode développeur de Studio 397](https://docs.studio-397.com/pages/viewpage.action?pageId=37945954) · [Guide MOZA de Studio 397](https://docs.studio-397.com/display/UG/MOZA%2BRacing)

Le signe sur l’actionneur, le seuil perceptible, la latence du choc, la stabilité, l’écrêtage matériel et la séparation du grip sous une texture de piste restent à vérifier sur une base physique. Pour le faire, relever modèle, firmware et pilote, diamètre de jante, couple maximal, rotation, interpolation, amortissement, friction et inertie ; garder la limite DirectInput de 5 % pour vérifier d’abord le signe et l’arrêt. Comparer ensuite le cercle et les bosses de 5–20 mm à 9 et 20 m/s sous un effort établi égalisé, avec traces synchronisées et si possible un capteur de couple à la jante.

### Coût mesuré du solveur à 400 Hz

i5‑7200U, .NET SDK 10.0.404, Windows x64, Release, compilation à plusieurs niveaux désactivée (`DOTNET_TieredCompilation=0`). Médianes de trois passages de 30 000 pas après 10 000 pas de chauffe : moyenne 28,81 µs par pas (p50 24,50, p95 48,80, p99 59,40, p99,9 137,60), maximum 606,50 µs, aucun des 90 000 pas au-delà du budget de 2 500 µs. Ce sont des temps muraux sensibles à l’ordonnanceur Windows et à la charge de la machine ; ils couvrent le solveur sur ce profil.

### Validation matérielle et comparaison externe

Le traitement, la fraîcheur, les reprises et le gain sont vérifiés avec la sortie simulée du module. Le signe sur la base, le couple mécanique, la cadence réellement tenue par le pilote, les transitoires brefs et le retour à zéro après interruption ou déconnexion restent à mesurer sur une base connectée.

rFactor 2 sert de référence de qualité. Une comparaison chiffrée demande des manœuvres comparables avec le même volant et le même réglage matériel, des charges et vitesses couplées à des traces synchronisées de couple et de consigne. Mesurer la pente de montée du couple en virage, la chute à la limite et le pic, le retard et la durée sur une bosse. Les données nécessaires à cette comparaison restent à acquérir. [Mode développeur rFactor 2](https://docs.studio-397.com/pages/viewpage.action?pageId=37945954) · [Profils MOZA de Studio 397](https://docs.studio-397.com/display/UG/MOZA%2BRacing)
