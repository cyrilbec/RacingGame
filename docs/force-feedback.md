# Retour de force du volant

La voiture du menu et les quatre manifestes de test fournissent un couple de direction. Le mode simulé est le réglage livré et fonctionne aussi au clavier. **F7** ouvre la télémétrie en pleine spéciale. **F8** ouvre les réglages du volant. Le passage à une sortie matérielle se configure explicitement.

## Principe : physique pure

Le couple envoyé à la base est l'effort de direction calculé par le moteur physique, sans effet inventé. Les curseurs de F8 ne sont que des **gains linéaires** sur des grandeurs physiques ; à 1 partout, la consigne vaut `NominalGain × T + SteeringSystemNm` : `T` est le couple physique de colonne, et la mécanique de direction du véhicule (`SteeringSystemNm`, voir plus bas) s'ajoute en N·m physiques **hors du poids**. Écart au contrat initial `NominalGain × (T + SteeringSystemNm)` : avec le poids 0,19, l'amortissement de 0,7 N·m·s/rad de la Porsche serait divisé par plus de cinq et le volant lâché diverge à 250 km/h ; la mécanique est donc un effort réel du véhicule, non pesé. Chantier : [plan 07](plans/archives/07-ffb-physique-pure.md).

**Autorisé** :

1. Le couple de colonne issu des efforts du pneu au contact et de la géométrie de direction (forces, Mz, chasse, déport, Ackermann, rapport).
2. La mécanique de direction du véhicule, en unités physiques et propre à chaque voiture : inertie ramenée au volant, frottement de crémaillère, amortissement de l'assistance, butée de crémaillère. Valeurs sourcées ou marquées « estimation » dans `SPECIFICATIONS.md`.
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

**Garde** (assertive) : `FfbPurityScenarios` rejoue une trace Porsche (virage lent, sous-virage, décrochage arrière, freinage ABS, blocage) et exige, force globale 100 %, sans rampe, gains à 1 et lissage 0, que la consigne égale `NominalGain × T + SteeringSystemNm` à moins de 1e-3 N·m (mesuré : 0,000), que `LateralNm + VerticalNm + LongitudinalNm = T` à 1e-4 N·m (résidu maximal 3,8e-6), et qu'un volant immobile sans couple physique reçoive une consigne nulle. `PuritySliders` vérifie la linéarité de chaque curseur sur une même trace déterministe (poids, latéral, charge et route, freinage et motricité, mécanique de direction ; écarts < 1e-6 N·m) et l'affinité du curseur Détails. Sortie : `artifacts/ffb-physique-pure/purete-rapport.txt`. Les vibreurs ne figurent pas dans la trace. Mesure initiale (avant retrait, Prompt 01) : écart RMS de 0,5 à 2,9 N·m selon la phase, porté par la saturation de l'avant, le décrochage arrière, l'ABS et la vibration de glissement.

## Du contact à la base

```mermaid
flowchart LR
    P["Physique · couple d’alignement + composantes (N·m)"] --> S["Session · 1 publication par lot (2 sous-pas à 2 000 Hz)"]
    S --> F["RacingGame.ForceFeedback · deux bandes, gains, amortissement, plafond de sécurité"]
    F --> W["DirectInput · force constante signée"]
    W --> B["Base"]
    F --> H["Historique borné · hub Godot"]
    S -.-> R["Publication séparée · rendu"]
```

Le solveur C# utilise le repère ISO 8855 avec X vers l’avant, Y vers la gauche et Z vers le haut. Un angle ou couple au volant positif tend à braquer à gauche. Le calcul de chaque pivot avant projette `(contact − pivot) × force + moment_du_pneu` sur l’axe orienté vers le haut. La somme transmise à la colonne pondère chaque moment par la dérivée de l’angle de roue selon l’angle volant. Cette transmission rigide tient compte du rapport, de l’Ackermann et du débattement. La colonne est neutre : ce couple d’alignement pur est publié sans imitation d’assistance ni frottement de colonne (supprimés). Les moments de pivot et le couple au volant sont en N·m. [Géométrie, pneumatiques et conventions](../src/RacingGame.Physics/README.md#direction-et-retour-de-force)

`PhysicsSession` publie un `SteeringTorqueSample` à chaque pas de simulation (2,5 ms à 400 Hz, 1,25 ms à 800 Hz, 1 ms à 1 000 Hz) ou, à 2 000 Hz, une fois par lot de deux pas de 0,5 ms (moyenne des sous-pas) sur un tampon à lecteur unique exclusivement réservé au FFB. Il contient la tentative, le pas, un horodatage monotone `Stopwatch.GetTimestamp()`, les moments et la validité. Le tick zéro est invalide. Le numéro de tentative demandé change dès la commande de reset. La boucle et le contrôle effectué autour de l’envoi écartent les publications antérieures. Les anciens solveurs et véhicules peuvent publier une image valide sans couple. Une sortie active attend alors un échantillon valide. [Publication de session](../src/RacingGame.Session/PhysicsSession.cs) · [Boucle temps réel](../src/RacingGame.Session/RealtimePhysicsLoop.cs)

Butée logicielle : le volant virtuel suit la base 1:1 dans la plage `WheelRotationRangeDegrees` jusqu’à la butée du véhicule (`steeringRatio × maximumRoadWheelAngleRadians`). Le dépassement au-delà est publié dans `SteeringLockExcessRad`. Le processeur ajoute un couple de rappel qui monte linéairement jusqu’au plafond de sortie sur `SoftLockRampRadians` (0,06 rad, environ 3,4°, par défaut). Ce couple ne dépend ni du gain global ni du filtre ; seul le plafond le borne. Avec 1440° réglés sur la base et dans le jeu, une voiture braquant à ±343° au volant bute donc à ±343° au lieu de laisser tourner la base jusqu’à ±720°. La raideur et l’absence d’amortissement propre restent à valider sur chaque base. [Réglages](../src/RacingGame.ForceFeedback/ForceFeedbackSettings.cs)

Le module `RacingGame.ForceFeedback` dépend du contrat C# de la session. Il accepte la source en direct ou la même structure créée à partir d’un CSV. Un processeur de remplacement peut reprendre cette entrée et le contrat `IForceFeedbackOutput`. Le traitement est remplaçable par `IForceFeedbackProcessor` (catalogue `ForceFeedbackProcessorCatalog`, choix dans F8) et le matériel est injecté par `IForceFeedbackHardware` : le runtime vit dans `RacingGame.Controls`, l'implémentation DirectInput dans `RacingGame.Controls.DirectInput`. Un adaptateur de remplacement implémente `Status`, `TrySend` et `StopForce`. Le service de commandes Godot conserve ces composants entre le menu et la spéciale. Le worker Windows possède les périphériques DirectInput, lit les axes et boutons de tous les appareils et pilote la force constante sur la sortie sélectionnée. La simulation et l’interface graphique tournent à leurs propres cadences. [Processeur](../src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs) · [Contrat de sortie](../src/RacingGame.ForceFeedback/IForceFeedbackOutput.cs) · [Service de commandes](../src/RacingGame.Client/Controls/ControlsHost.cs)

Le service suit les publications lorsque sa fréquence effective égale celle des lots et attend jusqu’à deux périodes de lot. À une fréquence inférieure, il moyenne les lots reçus et cadence les envois sur des échéances monotones dont la phase est conservée après un retard. Le panneau mesure les envois réussis. Le tampon favorise l’échantillon le plus récent. Si le lecteur saute un pas, le compteur du hub augmente et le filtre utilise l’intervalle entre les échantillons réellement reçus. Une publication vieille de plus de 35 ms par défaut coupe l’effet. À la perte de focus, à une déconnexion, au reset ou à l’arrêt, le client neutralise et arrête l’effet. La consigne est actualisée à chaque traitement; le bail DirectInput de l’effet dure 50 ms et son renouvellement natif reste à 50 Hz. Ce rythme protège contre les effets persistants si le travailleur s’arrête. Le comportement du bail doit être mesuré sur le pilote et la base. [Projet DirectInput Windows](../src/RacingGame.Controls.DirectInput/README.md) · [Travailleur Windows](../src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs) · [Effet DirectInput](../src/RacingGame.Controls.DirectInput/DirectInputDevices.ForceFeedback.cs) · [Documentation Microsoft](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/ee417952(v=vs.85))

### Fréquence de simulation et de traitement

Les réglages sont enregistrés dans `user://simulation.cfg` et chargés au démarrage. La physique propose 400, 800, 1 000 Hz (défaut) et 2 000 Hz, le FFB 360 Hz (défaut), 500 et 1 000 Hz. La cadence effective du FFB est limitée à celle des lots physiques. Un redémarrage applique les changements.

Le pas reste fixe et la cadence s’appuie sur `Stopwatch` monotone. Si une échéance est dépassée, la boucle rattrape jusqu’à `max_catch_up_batches` lots en rafale (4 par défaut) et abandonne le retard au-delà (voir la section Direct Drive). Le panneau expose la cadence physique demandée et mesurée, le temps moyen de calcul, le retard de réveil et le nombre d’échéances retardées de plus de 0,1 ms; côté FFB, il expose les envois réussis et les échantillons sautés. À 1 000 Hz, une fréquence sélectionnable est une possibilité d’expérimentation, pas une garantie. L’ordonnanceur Windows n’est pas temps réel; la résolution des minuteurs, la charge du thread, le pilote DirectInput, le firmware et la base peuvent limiter la cadence ou lisser les commandes. Les valeurs obtenues doivent être relevées sur chaque configuration matérielle.

Une mesure headless de 1,5 s sur l’environnement disponible ici a relevé **306/400, 498/800 et 487/1 000 pas/s**. Les temps moyens de calcul étaient de **0,168, 0,131 et 0,194 ms**; les retards maximaux de **27,253, 13,527 et 28,515 ms**. Ces résultats ne tiennent aucune des cadences demandées de façon fiable. L’environnement n’a pas exposé son modèle CPU ni son exécutable Godot, et cette mesure courte ne remplace pas une mesure sur le PC, le pilote et la base de volant ciblés. Garder 1 000 Hz pour expérimentation; ne pas le considérer comme garanti.

## Base Direct Drive : physique à 2 000 Hz, FFB jusqu’à 1 kHz

Cette chaîne vise une seule cible : une base **Direct Drive**, la **Moza R12 V2** (12 N·m annoncés), en circuit avec la Porsche 992 GT3 R. Aucun réglage n’existe pour les bases à courroie ou à engrenages.

### Cadencement : lots de 1 ms, 2 pas de 0,5 ms

À 2 000 Hz, `RealtimePhysicsLoop` exécute deux pas de 0,5 ms par échéance de 1 ms et publie leur couple moyen. À 400, 800 et 1 000 Hz, chaque échéance exécute un pas.

| Élément | Choix | Réglage |
| --- | --- | --- |
| Minuteur | `CreateWaitableTimerEx` haute résolution, puis attente active sur les **0,7 ms** finales (`MonotonicDeadlineWaiter`) | — |
| Priorité | Thread physique au niveau `Highest` | `[simulation] high_priority` (défaut `true`) |
| Affinité | Option : épingler le thread physique à un cœur logique | `[simulation] affinity_core` (défaut : aucune) |
| Rattrapage | Après une échéance manquée, la boucle conserve jusqu’à `max_catch_up_batches` lots de retard à rattraper et compte les lots excédentaires comme abandonnés. | `[simulation] max_catch_up_batches` (défaut 4) |
| Décimation | Moyenne des 2 sous-pas (couple, composantes, activations, angle du volant) avant publication ; aucun autre filtre | — |

Les réglages se trouvent dans `user://simulation.cfg` (section `[simulation]`, à côté de `frequency_hz`). L’attente active consomme environ 0,7 ms par échéance : sur un processeur chargé, épingler le thread physique sur un cœur dédié.

**Envoi.** Le travailleur DirectInput attend les publications lorsque le FFB suit les lots ; à une cadence inférieure, il utilise son minuteur et moyenne les lots reçus. Le thread DirectInput reste propriétaire du périphérique.

**Hub F7.** Le thread physique publie ses mesures après chaque fenêtre d’une seconde de simulation active, même quand le panneau est fermé. Le hub affiche la dernière fenêtre terminée. Elle contient la cadence physique mesurée et demandée, la cadence des lots, les temps de calcul et les retards de réveil moyens et maximaux, les lots hors budget (calcul supérieur à la période d’un lot), les rattrapages, les lots abandonnés et le délai entre la publication et l’envoi. Le hub affiche aussi les envois FFB par seconde et les pas FFB sautés. Le scénario « Cadence physique à 400 Hz : fenêtre stable entre deux lectures » vérifie que la lecture préserve la fenêtre terminée.

**Lien USB et SDK Moza.** Une base USB reçoit au mieux une consigne par milliseconde environ : l’envoi est limité à 1 kHz. Le site de Moza présente un SDK (effets constant, ressort, amortisseur, inertie, frottement et sinus, limites de couple, paramètres moteur) qui s’appuie sur Pit House. La documentation publique consultée ne démontre ni un envoi plus direct, ni un débit supérieur à la force constante DirectInput : il n’est donc **pas intégré** et DirectInput reste le chemin par défaut. À vérifier avec la documentation complète du SDK. **Bail de l’effet DirectInput** : l’effet constant a une durée finie de 50 ms. `SetParameters` met la magnitude à jour à chaque consigne (1 kHz) sans redémarrer l’effet, et l’effet est redémarré (`Start`) toutes les 20 ms pour renouveler le bail. Une mise à jour du bail à 1 kHz serait inutile ; le redémarrage toutes les 20 ms reste à écouter au volant (un à-coup serait perceptible dans les vibrations très fines).

### Processeur : composantes physiques, vrais N·m

Le processeur `ForceFeedbackProcessor` ne contient plus de passe-bas global ni aucun effet de son cru (plan 07, Prompt 06). Le couple de colonne physique `T` est publié en trois composantes dont la somme est exactement `T` (1e-4 N·m) :

- `LateralNm = T − VerticalNm − LongitudinalNm` : efforts latéraux et Mz (poids, transfert de charge, allègement à la limite, rappel au décrochage) ;
- `VerticalNm = Σ NormalForcePivotMomentNm × WheelPerColumn` : charge, relief, vibreurs, plat de pneu ;
- `LongitudinalNm = Σ LongitudinalForcePivotMomentNm × WheelPerColumn` : freinage, motricité, blocage, ABS, antipatinage.

`couple demandé = (LateralGain × LateralNm + VerticalGain × VerticalNm + LongitudinalGain × LongitudinalNm) × NominalGain + SteeringSystemGain × SteeringSystemNm`, multiplié par le signe et par la force globale ; `FilterHertz` (0 = aucun, 100 Hz au plus) est un lissage facultatif de la somme des composantes. Le curseur **Détails** ajoute `(DetailGain − 1) × (T − passe-bas(T))` : à 1 il n'ajoute rien, et un couple stable n'a pas de bande haute. Les curseurs F8 sont nommés par la grandeur physique qu'ils amplifient (Efforts latéraux, Charge et route, Freinage et motricité, Mécanique de direction, Détails) ; F7 trace `T` et ses trois composantes. Les profils de révision inférieure à 2 sont migrés au chargement : gains supprimés oubliés, sens, poids et force globale conservés. À 1 partout, la consigne vaut `NominalGain × T` (plus la mécanique de direction du véhicule). Le couple de référence est le couple maximal de la base (12 N·m par défaut), la consigne normalisée vaut `couple / 12`, et le plafond (`OutputLimit` × référence) n'est qu'une **sécurité** : pas de compression, la consigne est linéaire jusqu'au plafond.

**Retirés (Prompt 06)** : saturation de l'avant, décrochage de l'arrière, vibration de glissement longitudinal, impulsions ABS (`AbsGain`), gain du plat de pneu (`roadFlatSpotGain`), avance de la bande basse, amortissement selon la vitesse et sa relâche au décrochage, inertie et frottement du processeur, bandes basse et haute (`LowBandGain`, `HighBandGain`, `AlignmentGain`, `RoadGain`). Les indicateurs de télémétrie F7 (`SpeedMps`, grip, ABS) restent publiés ailleurs mais ne sont jamais lus par le processeur. Une clé `physics.steering.cues` encore présente dans un manifeste est refusée par le chargeur, avec un renvoi à « Principe : physique pure » ci-dessus.

Mécanique de direction : à partir de la vitesse angulaire du volant (angle publié à 1 kHz, dérivé puis filtré à `AngularVelocityFilterHertz`), seul le bloc du véhicule (`physics.steering.system`) produit un couple ; la **butée** (`SoftLockDampingNmsPerRad` en repli) ignore la force globale, seul le plafond la borne. La vitesse du volant est bornée à 40 rad/s et son accélération à 300 rad/s² : au-delà, ce sont des sauts d'entrée (reset, changement de périphérique). Le frottement sec est un élément élasto-plastique (Prandtl ; Olsson et al., 1998) piloté par l'angle et non par une vitesse : son couple suit la rotation sur `FrictionPreSlidingRadians` (0,02 rad), puis reste à la valeur de Coulomb tant que le volant glisse, et retient le volant à l'arrêt (adhérence) sans commuter sur le bruit du codeur. La loi précédente, `tanh(vitesse / 0,3 rad/s)` sur une vitesse dérivée d'un angle quantifié, faisait chasser le volant lâché autour de l'arrêt (stick-slip : 5,6 mrad crête à crête et 0,06 N·m efficaces à la base à l'arrêt, avec un retard d'envoi d'un échantillon). Le volant lâché lentement peut donc rester à quelques degrés du centre (0,086 rad à 50 km/h pour la GT3 R : 0,5 N·m de frottement contre le rappel d'alignement), ce qui n'est pas une oscillation. La condition de stabilité de l'élément (ressort de raideur frottement / 0,02 rad avec le retard d'envoi) demande un amortissement supérieur à cette raideur × le retard (0,7 N·m·s/rad contre environ 0,13). L'accélération de l'inertie est la dérivée d'une vitesse filtrée à 10 Hz (`AccelerationFilterHertz`, plan 31), elle-même filtrée à 10 Hz : le pas du codeur ne fait plus cliquer le terme d'inertie.

**Mécanique de direction du véhicule** (plan 07, Prompt 03). Le bloc `physics.steering.system` du manifeste (`SteeringSystemSpecs`) décrit la mécanique propre à la voiture, vue du volant : `inertiaKgM2` (roues autour du pivot ÷ rapport², crémaillère, colonne, **moins** la jante de la base, 0), `frictionNm` (Coulomb, 0), `dampingNmsPerRad` (visqueux, 0), `rackStopRampRadians` (0,06) et `rackStopDampingNmsPerRad` (2) pour la butée. La session le transmet au processeur au chargement du véhicule (`PhysicsSession.ConfigureSteeringSystem`, `RealtimePhysicsLoop.SteeringSystem`) ; le solveur ne l'utilise pas. Le processeur calcule `SteeringSystemNm = frottement élasto-plastique − (amortissement·ω + inertie·α)` à partir de l'angle de la base (cadence d'envoi) et l'ajoute après le poids, avec le gain `SteeringSystemGain`. 0 partout (hors butée) : couple de colonne seul. Sans bloc (`null`), la butée vient de `SoftLock*`. Aucune de ces valeurs ne dépend d'un indicateur d'état ni de la vitesse du véhicule.

Porsche 992 GT3 R : inertie 0,02 kg·m², frottement 0,5 N·m, amortissement 0,7 N·m·s/rad (estimations, voir `SPECIFICATIONS.md`). Mesure (le processeur n'a plus ni avance, ni amortissement, ni inertie, ni frottement) : le volant lâché (modèle du scénario, inertie 0,035 kg·m²) se stabilise à 50 / 150 / 243 km/h (0,009 / 0,002 / 0,002 rad après 5 s) ; avec ce bloc à 0, il diverge à 150 et 243 km/h (366 et 316 rad), comme la référence physique seule. Le retard de réponse du pneu rend le ressort d'alignement légèrement négatif en amortissement ; l'amortissement de la crémaillère l'absorbe, sans anticipation. L'inertie du bloc s'ajoute à l'inertie de la jante, que la base fournit elle-même.

| Paramètre (`ForceFeedbackSettings`) | Rôle | Unité | Défaut |
| --- | --- | --- | --- |
| `ReferenceTorqueNm` | Couple maximal de la base | N·m | 12 |
| `OutputLimit` | Plafond de sécurité, part du couple de référence | 0–1 | 1 |
| `NominalGain` | Poids de la direction, gain linéaire | — | 0,19 |
| `FilterHertz` | Lissage facultatif de la somme des composantes (curseur Lissage F8) | Hz, 0–100 | 0 (aucun filtre) |
| `DetailGain`, `DetailCutoffHertz` | Gain linéaire (0–3) de la bande haute de `T` au-dessus de la coupure ; filtres complémentaires : bande basse (passe-bas du premier ordre) + bande haute (reste) = `T` exactement | —, Hz | 1, 20 |
| `LateralGain`, `VerticalGain`, `LongitudinalGain` | Gain linéaire de `LateralNm` (0–2), `VerticalNm` (0–3), `LongitudinalNm` (0–3) | — | 1, 1, 1 |
| `AngularVelocityFilterHertz` | Filtre de la vitesse angulaire de la mécanique de direction | Hz | 40 |
| `SoftLockRampRadians`, `SoftLockDampingNmsPerRad` | Rampe et amortissement de la butée (repli quand le véhicule ne fournit pas `physics.steering.system`) | rad, N·m·s/rad | 0,06, 2 |
| `SteeringSystemGain` | Gain linéaire de la mécanique de direction du véhicule (`SteeringSystemNm`), 0 à 2 | — | 1 |
| `MaxSampleAgeSeconds`, `GainRampSeconds` | Péremption d’un échantillon, rampe de la force globale | s | 0,035, 0,14 |
| `Sign` | Sens de la sortie | ±1 | +1 |

Un profil enregistré avant cette refonte (filtre 35 Hz, référence 80 N·m) est remis aux défauts au chargement en gardant `Sign` et la force globale ; la sauvegarde ajoute `directDriveRevision`. Les **gains par composante** et le poids se règlent dans le panneau **F8** (le Prompt 07 en refond les curseurs et la migration des profils ; les gains supprimés d'un profil antérieur sont ignorés à la lecture) et sont enregistrés dans le profil actif.

### Composantes physiques

| Composante | Source physique | Ce que le pilote ressent |
| --- | --- | --- |
| Latérale (`LateralNm`) | Forces latérales, Mz du pneu (chasse pneumatique), chasse mécanique, torsion statique | Le poids normal, le transfert de charge, l'allègement à la limite (chute de la chasse pneumatique) et le rappel au décrochage |
| Verticale (`VerticalNm`) | Moment de pivot de la force normale (déport) | Le relief, les vibreurs, le plat de pneu (environ 0,002 N·m au volant par mm de plat à 19 Hz) |
| Longitudinale (`LongitudinalNm`) | Moment de pivot des forces longitudinales | Le freinage, la motricité, le blocage, les cycles de l'ABS (rapides et profonds à niveau bas, fins à niveau haut, nuls ABS coupé ou voiture arrêtée) |

**FFB en physique pure.** Mesures sur la Porsche (scénarios `FfbPhysicalScenarios`) : le couple d'alignement culmine à 4,1° de dérive avant, bien avant le pic d'effort latéral (7,0°), et le couple de colonne physique vaut 86 à 88 % de son maximum à ce pic ; décrochage arrière : 20,6 N·m de rappel physique 300 ms après +1° de dérive arrière. L'ancienne composante synthétique (qui portait ce rapport à 38 %) est supprimée.

**Couple par la crémaillère (plan 08).** Avec une cinématique de suspension (`kinematics`) et `physics.steering`, chaque moment de pivot est l'effort de crémaillère obtenu par les travaux virtuels (transposée de la jacobienne de la pose appliquée aux efforts et au moment du contact), ramené au volant par le rapport de direction. La partition en composantes latérale, verticale et longitudinale est inchangée ; braquage induit, chasse, déport et Ackermann découlent des points d'ancrage, sans effet synthétique. [Cinématique de suspension](../src/RacingGame.Physics/README.md#cinématique-de-suspension)

**Essais restants sur la Moza R12 V2 (plan 08)** : sens et niveau du couple au volant Porsche et Mercedes avec la crémaillère ; ressenti du braquage induit et de l'anti-plongée au freinage ; butée de crémaillère ; cadence de 360 Hz tenue en sortie DirectInput réelle (les scénarios ne mesurent que la sortie simulée).

Le contrat des composantes est décrit dans la [documentation de la physique](../src/RacingGame.Physics/README.md#direction-et-retour-de-force). La voiture arrêtée, volant tenu, les composantes verticale et longitudinale restent immobiles.

### Réglages de Pit House pour une base Direct Drive

Pour que le jeu contrôle tout le signal, neutraliser dans Pit House (les libellés exacts sont **à confirmer sur la version installée**) : les filtres propres à la base (filtre de vitesse, lissage du signal), les effets ajoutés par la base (amortissement naturel, inertie naturelle, frottement naturel, centrage adaptatif, amortissement mécanique), la courbe non linéaire de force (la laisser linéaire), tout compresseur de couple ou limiteur de pic et toute assistance de direction. Régler l’angle de rotation de la base sur la même plage que `WheelRotationRangeDegrees`, laisser la force maximale de la base à 100 % (le plafond de sécurité est dans le jeu) et l’intensité de l’effet de jeu à 100 %. Le poids se règle ensuite avec `NominalGain` dans le jeu, pas dans Pit House.

### Couple de colonne et chaîne de sortie (plan 31, prompt 18)

Mesures (`--limit <véhicule>` pour F1, F2, le bruit et l'écart L9 ; `--stage imola_2024 --lap <véhicule>` pour F3), colonne physique puis consigne à la base par la chaîne par défaut (poids 0,19, base 12 N·m, sans filtre, sans rampe, [`FfbMeter`](../src/RacingGame.Physics.Headless/FfbMeter.cs)) :

| Voiture | F1 : colonne à 1 g, R 80 m (bande 5-25) | F2 : maximum, R 80 m (25-55) | F3 : 99e centile du tour d'Imola (maximum) (25-60) | Base à 1 g / au maximum de F2 | Base, 99e centile du tour (poids seul) |
| --- | --- | --- | --- | --- | --- |
| GT3 R | 37,8 N·m | 51,8 N·m | 56,0 N·m (223 N·m) | 7,2 N·m (60 %) / 10,3 | 10,6 N·m |
| AMG GT3 | 39,6 N·m | 54,0 N·m | 55,6 N·m (148 N·m) | 7,5 N·m (63 %) / 10,3 | 10,6 N·m |
| Cup | 23,9 N·m | 29,5 N·m | 31,3 N·m (138 N·m) | 4,5 N·m (38 %) / 5,6 | 5,9 N·m |

- Aucune voiture ne sature 12 N·m au 99e centile avec le poids par défaut (88 % pour les GT3, 49 % pour la Cup) et le couple à 1 g dépasse 25 % de la pleine échelle (38 à 63 %) : `NominalGain` 0,19 reste la valeur par défaut. Le maximum du tour est un pic isolé (bordure, correction), au-delà de la base (28 à 45 N·m demandés pour 12 N·m) ; le virage rapide de 80 m du scénario d'écrêtage monte à 11,1 N·m pour la GT3 R (seuil 10,8) depuis le recalage du glissement latéral du slick.
- F1 des deux GT3 dépasse la bande : la colonne est le seul bras de levier mécanique (chasse géométrique, déport) et la chasse pneumatique, sans assistance de direction ; la bande est une estimation, aucun levier n'est retouché.
- L9 : le poids et les gains sont linéaires, le rapport du couple à a_y max sur le couple maximal est identique sur la colonne et sur la consigne (écart 0,000 pour les trois voitures). La mécanique de direction (inertie, frottement, amortissement) s'ajoute hors du poids et déplace le maximum de la consigne en fin d'essai (GT3 R 0,932 → 0,807, Cup 0,758 → 0,789, AMG 0,622 → 0,648 depuis son bloc `steering.system` ; avant le frottement élasto-plastique : GT3 R 0,819, Cup 0,796).
- Bruit en ligne droite et à l'arrêt : le couple physique est muet sur sol plat (écart type < 0,002 N·m). Avec un angle de volant lu à ±1 pas d'un codeur supposé de 16 bits sur 900° (2,4e-4 rad), la mécanique de direction dérivait ce bruit : 0,42 N·m efficaces et 1,0 N·m de crête (frottement 0,24, inertie 0,16) ; après l'élargissement de la zone de frottement et le filtrage de l'accélération : 0,12 N·m efficaces et 0,33 N·m de crête ; avec le frottement élasto-plastique et l'accélération dérivée d'une vitesse filtrée : 0,037 N·m efficaces et 0,10 N·m de crête (contrôle « retour de force : ligne droite et arrêt sans vibration… »). En boucle fermée (volant lâché sur une base simulée : inertie 0,035 kg·m², codeur de 16 bits, chaîne à 500 Hz, un échantillon de retard, filtre du joueur à 0, 10 et 25 Hz ; contrôle « retour de force : volant lâché sans vibration entretenue… »), GT3 R, Cup et AMG à l'arrêt : 0,062 N·m efficaces et 5 à 6 mrad crête à crête avant, 0,018 à 0,024 N·m et moins de 0,1 mrad après (limites : 0,03 N·m efficaces, 2 mrad). Le filtre du joueur n'intervient pas à l'arrêt (le couple physique y vaut 2 N·m/rad × 0,19) ; à 200 km/h, volant lâché et filtre à 10 Hz, la boucle d'alignement filtrée diverge (le retard du filtre retire l'amortissement de 0,7 N·m·s/rad, comme avant la correction) : un volant tenu l'amortit, rien n'est modifié. La résolution réelle de la base n'est pas publiée : à confirmer sur la Moza R12 V2.

### Mesures de la refonte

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

Les mesures du sous-virage, du survirage, du blocage, de la stabilité et de la cohérence entre cadences sont dans [les scénarios headless](../src/RacingGame.Physics.Headless/README.md#couple-de-direction-et-retour-de-force). Les essais au volant sur la Moza R12 V2 restent à faire : réglage de `NominalGain`, ressenti des vibrations de glissement, rappel à 1 à 2° de dérive, redémarrage du bail toutes les 20 ms, charge processeur de l’attente active, et mesure du délai réel entre publication et envoi DirectInput dans le hub F7.

## Référence physique seule

Mesure du plan 07 (Prompt 02), sans code de production modifié : [`PhysicsOnlyReferenceReport`](../src/RacingGame.Physics.Headless/FfbReferenceScenarios.cs), Porsche 992 GT3 R, 400 Hz, poids 0,19, force globale 100 % sans rampe. « Physique seule » : parts physiques à 1, `roadFlatSpotGain` à 1, saturation avant, décrochage arrière, vibration de glissement, ABS et avance de la bande basse à 0, amortissement, inertie et frottement du processeur à 0. Bande haute : signal au-dessus de 8 Hz.

| Manoeuvre | Grandeur | Actuel | Physique seule | Unité |
| --- | --- | --- | --- | --- |
| Allègement avant (rayon 24 m, jusqu'à la limite) | couple à 98 % du pic latéral / maximum | 37,9 | 88,0 | % |
| Rappel au décrochage arrière (+1°, 300 ms après) | couple mélangé | 7,05 | 3,68 | N·m moteur |
| idem | alignement physique | 19,47 | 19,47 | N·m volant |
| Blocage (160 km/h) | bande haute RMS / crête | 0,477 / 0,738 | 0,006 / 0,040 | N·m moteur |
| ABS niveau 8 (160 km/h) | bande haute RMS / crête | 1,414 / 7,397 | 0,113 / 0,320 | N·m moteur |
| Vibreur (arête 7 cm, 9 m/s) | pic de variation du couple | 4,04 | 3,13 | N·m moteur |
| Plat de pneu avant (0,63 mm, 150 km/h) | bande haute RMS | 0,374 | 0,037 | N·m moteur |
| Volant lâché 50 km/h | amplitude après 5 s | 0,002 | 0,002 | rad |
| Volant lâché 150 km/h | amplitude après 5 s | 0,002 | 368 (diverge) | rad |
| Volant lâché 243 km/h | amplitude après 5 s | 0,002 | 316 (diverge) | rad |

Lecture : le physique seul garde 88 % du couple à la limite avant (contre 38 %) et le même rappel physique au décrochage ; il perd 97 à 99 % du signal de blocage, d'ABS et de plat de pneu (voie physique 0,006 à 0,11 N·m RMS avant gain), et le volant lâché diverge à 150 et 243 km/h sans avance ni amortissement.

**Cibles pour les Prompts 03 à 05** : Prompt 03 (fait : voir « Mécanique de direction du véhicule »), volant lâché stable à 50 / 150 / 243 km/h (< 0,03 rad, < 0,3 rad/s après 5 s) avec avance, amortissement et inertie du processeur à 0, par la mécanique de direction seule ; Prompt 04 (fait : voir « Allègement avant par la physique »), allègement à 98 % du pic latéral proche de 88 % (courbe Mz(α) sourcée) et rappel physique au décrochage conservé (19,5 N·m) ; Prompt 05, blocage, ABS et plat de pneu portés par les efforts longitudinaux et la route physiques (aujourd'hui 0,006 / 0,11 / 0,037 N·m RMS), amplifiables seulement par les curseurs, sans retomber sous le niveau du vibreur (3,1 N·m).

### Allègement avant par la physique

Plan 07, Prompt 04. Aucun signal ajouté : le pneu avant de la Porsche suit une courbe Mz(α) de slick, et le scénario [`AlignmentTorqueAB`](../src/RacingGame.Physics.Headless/FfbPhysicalScenarios.cs) en tire ses seuils.

- `peakSlipAngleLoadExponent` à 0,3 sur sec (l'angle de saturation croît avec la charge : la roue extérieure, plus chargée, sature plus tard que l'intérieure) et `pneumaticTrail.decayExponent` à 3 (carcasse qui garde la chasse plus longtemps, puis la perd vite au voisinage de la limite). Le mouillé garde un exposant de charge 0 et hérite du même exposant de décroissance.
- Les rampes jusqu'à la limite (scénarios de rayon constant, d'anticipation du sous-virage, A/B Mz(α), garde de pureté) s'arrêtent sur la **saturation de l'axe** (utilisation des deux roues avant pondérée par leur charge verticale), non sur la première roue : la roue intérieure atteint 98,5 % avant l'extérieure et arrêtait la rampe à 4,2° au lieu de 7,0°.
- Le rappel au décrochage arrière reste physique (20,5 N·m, 300 ms après +1° de dérive arrière) : aucun changement de code.

**Courbe de référence Mz(α) d'un slick de course.** Sources publiques : H. B. Pacejka, *Tire and Vehicle Dynamics*, 3e éd., Butterworth-Heinemann, 2012 (chap. 1, modèle à brosses et chasse pneumatique ; chap. 4, Mz de la Formule Magique) ; W. F. et D. L. Milliken, *Race Car Vehicle Dynamics*, SAE, 1995 (chap. 2, couple d'alignement en fonction de la dérive) ; T. D. Gillespie, *Fundamentals of Vehicle Dynamics*, SAE, 1992 (chap. 6, couple d'alignement et chasse pneumatique) ; essais de pneus de Formula SAE (Tire Test Consortium, Calspan TIRF, Hoosier R25B ; Kasprzak et Gentz, SAE 2006-01-3606). Les valeurs ci-dessous sont lues sur la **forme** de ces courbes, pas sur des fichiers de mesure téléchargés : estimation, confiance moyenne.

| Grandeur (normalisée) | Bande de référence | Mesure Porsche (avant, sec) |
| --- | --- | --- |
| Angle du pic de Mz / angle du pic d'effort latéral | 0,38 à 0,55 | 0,44 (2,9° et 6,5°) |
| Mz à l'angle du pic d'effort / pic de Mz | −0,10 à 0,40 | 0,32 |
| Couple de colonne physique à 98 % du pic d'effort / maximum | 75 à 92 % (calculé) | 89 % |

Le seuil du couple de colonne vient de la courbe : au pic d'effort, le terme de l'effort latéral au bras de levier mécanique (chasse géométrique 58 mm) et de la charge verticale, plus la part de Mz de la bande de référence, rapportés au maximum du couple de colonne de la rampe. Le bras de levier mécanique porte près de 90 % du couple au pic d'effort : tant que la chasse géométrique reste de 0,165 rad, la physique seule ne peut alléger la colonne que d'environ 10 à 15 % au pic d'effort latéral, même avec une chasse pneumatique entièrement épuisée. Les 38 % de la référence « actuel » venaient de la composante de saturation synthétique, qui sera retirée au Prompt 06.

**Écarts de seuils** (expliqués dans le compte rendu du prompt) : cohérence 400 / 4 000 Hz de la saturation avant 10 % → 25 % (la manoeuvre soulève la roue intérieure à 450 N contre 3 900 N, sa charge diffère de 20 % entre les deux pas ; l'alignement physique reste à 5 %) ; plafond de l'essai d'Imola 1,15 → 1,25 fois 12 N·m (couple physique du virage le plus lent 51,7 → 56,2 N·m, pic demandé 13,7 → 14,6 N·m, 49 échantillons au-delà du plafond contre 29).

### Allègement par aquaplanage

Plan 15 (pluie), prompt 04. Aucun signal ajouté : sous un film d'eau, la portance `λ` de chaque roue multiplie la chasse pneumatique du modèle à brosses par `1 − 0,8 λ` et l'adhérence par `1 − 0,85 λ`. Le couple d'auto-alignement et le couple de colonne s'allègent donc d'eux-mêmes quand les roues avant décollent (Porsche, 3 mm à 82 km/h, λ 0,66 : couple d'auto-alignement avant en baisse de 91 % par rapport à 0,05 mm à la même vitesse). Sans état d'eau, aucun changement.

### Cohérence mouillé

Plan 15 (pluie), prompt 11. Aucun réglage modifié. Le scénario `IA mouillée` ([`WetAiScenarios`](../src/RacingGame.Physics.Headless/WetAiScenarios.cs)) compare, sur un virage tenu (R 30 m, 12 m/s, Porsche slick), le couple de colonne établi sur `TarmacWet` à celui sous 2 mm d'eau uniforme sur asphalte sec : écart mesuré sous 0,1 % (16,87 N·m contre 16,86 N·m), seuil ± 5 %.

### Efforts longitudinaux et route par la physique

Plan 07, Prompt 05. Vérification, sans nouveau signal et sans gain du manifeste : blocage, ABS, patinage et antipatinage passent par le moment des efforts longitudinaux autour du pivot (`LongitudinalForcePivotMomentNm` × rapport, futur `LongitudinalNm`), le plat de pneu par le moment de la charge verticale (futur `VerticalNm`).

- Scénario [`LongitudinalPhysicalFelt`](../src/RacingGame.Physics.Headless/FfbLongitudinalScenarios.cs), 400 et 4 000 Hz, colonne avant le poids 0,19, au-dessus de 8 Hz. Blocage (sans ABS, 32 m/s) : RMS 0,44 / 0,49 N·m, pic à 19 / 21 Hz. ABS niveau 8 (160 km/h) : RMS 0,61 / 0,49 N·m, pic à 19 / 20 Hz, pour 17,7 / 20,3 cycles par seconde et par roue du modulateur : le pic suit la fréquence des cycles. Soit environ 0,1 N·m au volant à 0,19, comme la mesure du Prompt 02.
- Plat de pneu : la route (sans le gain de 56 retiré du manifeste) vaut 0,0028 N·m au volant pour 1,35 mm à 19 Hz, soit 0,002 N·m/mm, contre 0,0006 sans plat.
- Patinage et antipatinage : sur la Porsche (propulsion) ils ne mettent aucun effort longitudinal sur les pivots avant (0,0003 N·m RMS) ; ils se sentent par le décrochage arrière (composante latérale). L'ancienne vibration de 32 Hz était leur seul chemin vers le volant.
- Cause de la faiblesse : le bras de levier de l'effort longitudinal et de la charge autour du pivot est le déport au sol (12 mm sur la Porsche, estimation). Aucune correction de physique n'est faite (changer le déport décalerait la fiche cible et la direction) ; le niveau se règle par les curseurs « Freinage et motricité » (0 à 3) et « Charge et route » (0 à 3). À fond, le plat de pneu reste à environ 0,02 N·m/mm en consigne : le ressenti du plat dépend de la base et des essais matériels.
- Le seuil de `SteeringCue` sur la consigne à la fréquence de roue (1,5 fois le couple pur) gagne un plancher de 2 mN·m : à 0,0005 N·m le rapport ne mesure plus que la mécanique de direction.

### Carcasse et carrossage de la Porsche

Plan 07, Prompt 09. Effet sur le couple physique (`PhysicsOnlyReferenceReport`, 400 Hz, avant → après, colonne « physique seule ») ; valeurs et raisons dans les [spécifications de la Porsche](../src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md#carcasse-et-carrossage-valeurs-estimées).

| Grandeur | Avant | Après |
| --- | --- | --- |
| Couple à 98 % du pic latéral / maximum | 88,4 % | 91,0 % (bande 75 à 92 %) |
| Rappel physique au décrochage (+1°, 300 ms) | 20,5 N·m | 20,7 N·m |
| Blocage, bande haute RMS | 0,007 | 0,007 N·m moteur |
| ABS niveau 8, bande haute RMS | 0,111 | 0,112 N·m moteur |
| Vibreur, pic de variation | 3,29 | 3,37 N·m moteur |
| Plat de pneu avant, bande haute RMS | 0,036 | 0,034 N·m moteur |
| Entrée en virage (échelon de volant, 30 m/s) : délai de 90 % de Mz avant / dépassement | 12,5 ms / 0,39 % | 12,5 ms / 0,39 % |

Le carrossage (avant −2,3°, pente −0,17°/cm) et la relaxation longitudinale à 0,05 m ne changent presque pas le couple ; un carrossage avant plus fort (−0,06 rad, −0,6 rad/m) ou une poussée de 0,4 et plus fait échouer la cohérence 400 / 4 000 Hz du blocage et l'A/B Mz(α) (valeurs gardées : voir les spécifications). La carcasse latérale ressort-amortisseur est la seule à retarder la montée de Mz (25 ms à ζ = 1, 172 ms à ζ = 1,5) ; elle reste désactivée : elle fait échouer la continuité du braquage de l'IA et le plafond FFB à Imola, et un retard de Mz n'est pas un défaut de retour de force mais de pilote IA à réétalonner. Les gardes de la fiche cible (g latéral, freinage, Imola) ne bougent pas (1,50 / 1,64 / 1,74 g, 118 m, quasi-statique 120,6 s). Essais Moza R12 V2 à faire par l'utilisateur : entrée en virage, transitions gauche-droite, freinage en appui.

### Volant décentré après un choc

En `Full`, un choc de roue décale le pincement, le carrossage et la crémaillère (`docs/degats.md`, « Train roulant et pneus ») : les roues avant ne sont plus droites à volant droit. Le couple au volant vient toujours des moments de pivot ; il devient asymétrique sans code propre au retour de force (Porsche, frottement de 40 km/h : couple moyen volant fixe 2,0 N·m contre 0,15 N·m). Essai Moza R12 V2 à faire par l'utilisateur : sensation après un choc.

## Configurer et essayer sous Windows

Dans les réglages du volant (F8), la simulation propose 400, 800, 1 000 Hz (défaut) et 2 000 Hz. La fréquence FFB propose 360 Hz (défaut), 500 et 1 000 Hz ; elle est limitée par la cadence des publications physiques. Ces choix sont enregistrés dans `user://simulation.cfg` et prennent effet au redémarrage.

1. Ouvrir **Options → Commandes → Retour de force**. Le mode **Simulé** permet de vérifier le couple dans le hub F7. **DirectInput** permet de choisir une base et son actionneur indépendamment de l’axe de direction. Un nouveau profil matériel propose un gain de 0 %. [Guide des commandes](../src/RacingGame.Client/controls.md)
2. Pour tester une sortie DirectInput, ouvrir une fenêtre autonome au premier plan, choisir la base et lancer l’essai volontaire. L’essai dure 0,8 s au maximum. Sa force est limitée à 5 % ou au plafond configuré si celui-ci est inférieur. Le bouton **Arrêter**, la fermeture de l’écran, la perte de focus, la perte d’acquisition et la déconnexion arrêtent l’essai.
3. Avec **Limiter la conduite DirectInput à 5 %** activé, le même plafond s’applique en spéciale. Après l’essai, régler le gain par petits incréments. Si la base pousse dans le sens du braquage, revenir à 0 % et vérifier le réglage **Sens de la force**.
4. Appliquer le brouillon. En spéciale, le jeu acquiert exclusivement la sortie sélectionnée lorsque le gain est positif. L’onglet Retour de force et le hub affichent les états de détection et d’acquisition.

| Réglage | Fonction |
| --- | --- |
| Gain global | Valeur du profil partagée entre F7, F8 et Commandes. À 0 %, le service arrête la sortie de conduite. |
| Plafond | Limite absolue de la consigne envoyée à l’actionneur. |
| Couple de référence | Couple maximal de la base, correspondant à 100 % de consigne : 12 N·m pour une Moza R12 V2. Le plafond (100 % par défaut) n’est qu’une sécurité : un plafond de 50 % limite la consigne à 6 N·m. |
| Multiplicateur nominal | Multiplicateur appliqué au signal traité. |
| Sens de la force | Le sens normal conserve le signe physique. Le sens inversé le change. |
| Filtrage | Fréquence de coupure du passe-bas du premier ordre. À 35 Hz, la constante de temps est de 4,55 ms. |
| Âge maximal de l’échantillon | Durée pendant laquelle le dernier échantillon peut alimenter l’actionneur. |
| Rampe de gain | Temps pour parcourir la plage du gain. Le passage à 0 % coupe l’effet dès le prochain passage du service. |

DirectInput reçoit une force constante entre −10 000 et +10 000. Un pourcentage dépend de l’échelle DirectInput, de la calibration, du logiciel de la base et du pilote. La mise à jour réussie signifie que l’adaptateur a accepté et transmis une consigne. Le hub peut afficher le couple mesuré si un adaptateur fournit une mesure mécanique fraîche. La sortie DirectInput et la simulation signalent cette mesure comme indisponible.

## Lire le hub et régler le gain sur une spéciale

La courbe en N·m montre le couple physique brut en bleu et le couple demandé à la base (bandes, poids, effets, signe, gain et plafond) en vert. L’orange indique les zones saturées. Le second graphique présente la dernière consigne envoyée avec succès en pourcentage, ou la consigne simulée. Le panneau affiche le statut, les pics absolus sur 2,5 s, la proportion de points saturés et les pas sautés depuis le début de l’essai. Une commande périmée disparaît du relevé courant et la courbe affiche une coupure.

Le gain est commun à **F7**, **F8** et **Commandes**. Comparer les pics et la saturation sur le même passage, avec des vitesses et trajectoires proches. Monter le gain pour rendre visibles les réactions faibles. Le diminuer si la saturation masque régulièrement les pics et les reprises d’adhérence. À plafond inchangé, l’augmentation du gain réduit la marge avant saturation. La valeur est sauvegardée dans le profil actif. Le fichier historique `user://force_feedback.cfg` fournit le gain lors du premier import. **Échap**, la touche d’ouverture ou le bouton Fermer masque le panneau.

## Compiler, enregistrer et rejouer

Depuis la racine du dépôt, avec le SDK .NET 10. Les chemins CSV de sortie doivent être libres.

```powershell
dotnet build RacingGame.sln
dotnet run --project src/RacingGame.Physics.Headless -c Release
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-benchmark cpu
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-trace direction.csv
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-replay direction.csv gain-25.csv --gain 25 --filter-hz 35 --gain-ramp-ms 0
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-replay direction.csv gain-100.csv --gain 100 --filter-hz 35 --gain-ramp-ms 0
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-replay direction.csv gain-0.csv --gain 0 --filter-hz 35 --gain-ramp-ms 0
```

La trace brute contient l’état de validité, les forces, les charges, les glissements, `Mz` et les moments de pivot. Le rejeu calcule le filtre, le couple avant et après plafond, la consigne simulée et la saturation à partir du temps de la trace. Les lignes des trois rejeux se comparent par tentative et pas. Pour mesurer le retard d’un transitoire, comparer le temps de montée et le temps du pic du couple brut et filtré, avec le même gain et un plafond suffisamment haut pour conserver la forme. Le compteur de pertes part de zéro à chaque essai. Dans un CSV complet, les intervalles restent ceux du solveur. Dans le jeu, les pas sautés, le délai du service et celui du pilote s’ajoutent au filtre. [Guide du banc headless](../src/RacingGame.Physics.Headless/README.md)

Le test d’interface lance deux processus Godot avec un dossier de données isolé. Le premier teste le hub, la coupure à 0 % et le changement en direct à 63 %. Le second vérifie la valeur rechargée. Le script charge par défaut la Porsche à Imola ; un troisième argument choisit un autre identifiant de véhicule livré. Les journaux Godot signalent des ressources graphiques encore présentes à la fermeture du client, y compris avec le client de référence `11d9986`. Compiler le client en Debug et importer le projet dans Godot avant le test. [Script de vérification](../tools/verify_ffb_ui.gd)

```powershell
$godot = 'C:/chemin/vers/Godot_v4.7.2-stable_mono_win64_console.exe'
$project = (Resolve-Path src/RacingGame.Client).Path
$script = (Resolve-Path tools/verify_ffb_ui.gd).Path
$scratch = New-Item -ItemType Directory -Force -Path ("artifacts/ffb-ui-test/" + [guid]::NewGuid())
$previousAppData = $env:APPDATA
try {
    $env:APPDATA = $scratch.FullName
    $userdata = Join-Path $env:APPDATA 'Godot/app_userdata/RacingGame'
    & $godot --headless --max-fps 60 --path $project --script $script -- write $userdata
    if ($LASTEXITCODE -ne 0) { throw 'Échec de la vérification du hub' }
    & $godot --headless --max-fps 60 --path $project --script $script -- read $userdata
    if ($LASTEXITCODE -ne 0) { throw 'Échec de la vérification de persistance' }
}
finally { $env:APPDATA = $previousAppData }
```

## Diagnostic

| Symptôme | Vérification |
| --- | --- |
| Couple brut absent | Attendre un pas valide après le reset et vérifier le flux dans le hub. Avec un véhicule ajouté, vérifier le bloc `physics.steering` du manifeste. Un solveur sans couple expose « Couple physique indisponible » avec une sortie disponible. |
| Bon couple brut et sortie muette | Vérifier le mode, le gain, le focus, le périphérique et son axe actionneur. Pendant la configuration, l’essai volontaire est le seul à envoyer une force. |
| Sens inversé | Comparer le signe du couple brut et celui de la courbe traitée, puis vérifier le sens de la base à très faible force. Corriger **Sens de la force** si la convention du pilote est inversée. |
| Oscillations | Relever si elles apparaissent dans le couple brut, après le filtre ou uniquement à la base. Consigner le gain, la coupure, le mode de la base et la cadence. Réduire la force pendant le diagnostic. |
| Pointes aplaties | Utiliser le taux de saturation et comparer le traitement avec le signal brut. Réduire la force globale avant de revoir le plafond de sortie. |
| Coupures | Relever le statut du hub et les pas sautés. Si le flux reste frais, contrôler les pertes d’acquisition et la cadence dans le journal. |

## Calibration et référence

Les profils de retour de force reposent sur des estimations de géométrie, d’assistance, de torsion et de chasse pneumatique. Chaque profil réutilise le rapport de direction et les paramètres d’adhérence de son manifeste. La référence est la Porsche 992 GT3 R.

Sur sol meuble, la rugosité du catalogue module la charge de contact selon la position, la longueur d'onde, la vitesse et l'enfoncement. Le couple au pivot inclut aussi les forces de compactage et de poussée latérale ; la direction s'allège sur l'herbe où la chasse pneumatique du profil est faible. Ces efforts suivent la même chaîne physique que les autres forces de roue. La texture supplémentaire de sol est nulle sur l'asphalte.

Les contrôles headless mesurent la cohérence interne et les régressions du modèle. Pour remplacer les estimations, relever l’alignement et le déplacement de la géométrie selon le braquage et le débattement, les charges statiques, les forces et `Mz` du pneu selon la charge et les glissements, puis le couple d’une colonne instrumentée selon l’angle, la vitesse et l’assistance. Les données de compliance de la direction restent à mesurer.

### Porsche 992 GT3 R

Trois défauts limitaient le retour de force de la GT3 : aucune chasse pneumatique sur mouillé, une chasse qui tendait vers zéro sans devenir négative, et un couple de 24–25 N·m en virage rapide, au-dessus du plafond de 20 N·m. La chasse sèche garde 41 mm nominaux mais disparaît plus vite au freinage (fade longitudinal 0,28) et tend vers −15 % du nominal en glisse. Le mouillé reçoit la même carcasse (fade longitudinal 0,24). La `roadTorqueRetention` passe de 0,78 à 0,58; elle n’agit que sur la sortie FFB. Mesures à 400 Hz, cercle de 24 m (sec à 11,5 m/s, mouillé à 8,5 m/s) et cercle rapide de 80 m en 3e :

| Mesure | Avant | Chasse seule | Chasse + rétention 0,58 |
| --- | ---: | ---: | ---: |
| Sec : couple établi / pic / limite | 15,66 / 24,49 / 22,11 N·m | 15,51 / 23,27 / 19,88 N·m | 11,54 / 17,31 / 14,80 N·m |
| Sec : baisse du pic à la limite | 9,7 % | 14,6 % | 14,5 % |
| Sec : chasse établie → limite | 36,7 → 7,1 mm | 36,0 → 2,6 mm | 36,0 → 2,6 mm |
| Mouillé : couple établi / pic / limite | 4,38 / 7,72 / 7,67 N·m | 8,27 / 9,58 / 8,18 N·m | 6,15 / 7,13 / 6,10 N·m |
| Mouillé : baisse du pic à la limite | 0,6 % | 14,6 % | 14,4 % |
| Mouillé : chasse établie → limite | 0,0 → 0,0 mm | 31,1 → 2,8 mm | 31,1 → 2,8 mm |
| Virage rapide : pic (pas au-delà de 20 N·m) | 25,23 N·m (5 851) | 23,95 N·m (5 886) | 17,81 N·m (0) |

La chasse à la limite reste légèrement positive (2,6 mm) : l’allègement vient surtout de la chute de chasse.

**Modèle à brosses (pneus revus).** La chasse et l’effort latéral sortent désormais de la même empreinte ([modèle](tire-model.md#modèle-defforts-à-brosses)). La chasse nominale passe à 34 mm et croît légèrement avec la charge (`loadExponent` 0,2). Le mouillé reçoit la longueur de relaxation du sec, et `roadTorqueRetention` passe de 0,58 à 0,56 pour garder le pic du virage rapide sous 18 N·m. Avec le même scénario à 400 Hz :

| Mesure | Ancien modèle (rétention 0,58) | Modèle à brosses (rétention 0,56) |
| --- | ---: | ---: |
| Sec : couple établi / pic / limite | 11,28 / 16,95 / 14,46 N·m | 10,19 / 16,93 / 12,89 N·m |
| Sec : baisse du pic à la limite | 14,7 % | 23,9 % |
| Sec : chasse établie → limite | 36,3 → 2,6 mm | 31,7 → 1,9 mm |
| Mouillé : couple établi / pic / limite / reprise | 6,02 / 6,96 / 5,95 / 5,90 N·m | 5,62 / 6,74 / 5,18 / 5,41 N·m |
| Virage rapide : pic (pas au-delà de 20 N·m) | 17,48 N·m (0) | 17,63 N·m (0) |

Le couple monte davantage avant la limite (pic/établi 1,66 contre 1,50 sur sec), puis chute nettement plus fort quand l’avant sature. L’allègement est plus marqué et plus précoce. Ces chiffres comparent des traces headless de RacingGame : la proximité de ressenti avec rFactor 2 reste à évaluer au volant, sur la même base et avec un effort établi égalisé.

La série de bosses arrondies est construite sur une piste triangulée déterministe. Chaque résultat est la différence avec le passage plat à mêmes commandes et même phase. Le couple indiqué est brut, avant traitement FFB.

| Relief et conditions | Charge différentielle | Avant calibration | Après calibration |
| --- | ---: | ---: | ---: |
| 5 mm × 40 cm, 9 m/s, AVG | 795 N | 0,553 N·m | 0,522 N·m |
| 10 mm × 25 cm, 9 m/s, AVG | 1 751 N | 1,659 N·m | 1,541 N·m |
| 20 mm × 10 cm, 9 m/s, AVG | 17 880 N | 37,250 N·m | 34,177 N·m |
| 10 mm × 25 cm, 20 m/s, phase 0 | 2 573 N | 1,833 N·m | 1,705 N·m |
| 10 mm × 25 cm, 9 m/s, en virage | 1 714 N | 2,567 N·m | 2,616 N·m |

Les bosses de 5, 10 et 20 mm sur 10, 25 et 40 cm produisent toutes une variation de charge et un couple brut sous la roue avant ciblée. Le détail reste localisé lors des passages AVG/AVD; le passage symétrique de 10 mm/25 cm crée 0,010 N·m d’écart de direction. Pour le 10 mm/25 cm à 9 m/s et phase décalée d’un demi-pas, le couple brut vaut 1,82/2,00/1,90 N·m à 400/800/1 000 Hz pour l’AVG; l’AVD donne la réponse miroir. Le retard brut entre le pic de charge et celui du couple reste dans ±2,5 ms. Le joint coplanaire reste à 0 N·m. Comme le support triangulé contient déjà le relief et que la charge ainsi que le pivot le transmettent, `SampleTireSupport` et `TrySampleTireContact` ne sont pas modifiés et aucun bruit artificiel n’est ajouté.

Le rejeu du signal calibré utilise la référence livrée de 80 N·m, le plafond de 25 % (20 N·m calculés après filtrage) et le filtre de 35 Hz. Sur les 108 470 échantillons de la trace courante, la saturation passe de 0,70 % et 1 665 ms en huit épisodes (maximum 1 080 ms) à 0,23 % et 618,7 ms en cinq épisodes (maximum 212,5 ms). À 75 % de gain, elle tombe à 0,01 % et 11,3 ms; un plafond hypothétique de 40 % n’écrête pas cette trace. Cette marge accrue ne justifie pas d’augmenter le plafond sans essai matériel.

À gain et plafond constants, les coupures de 15/35/70 Hz ont des constantes de temps de 10,61/4,55/2,27 ms. Pour une bosse de 10 mm/25 cm en ligne droite à 9 m/s, le pic de différence traité vaut 0,70/0,93/1,14 N·m pour 1,54 N·m bruts, avec un retard de 10/2,5/0 ms. En virage, il vaut 1,19/1,62/2,22 N·m pour 2,62 N·m bruts, avec 32,5/22,5/2,5 ms de retard. Une bosse de 20 mm/10 cm donne 6,98/14,55/20,00 N·m; la valeur à 70 Hz atteint le plafond de 20 N·m. Le réglage livré à 35 Hz conserve davantage de marge sur ce transitoire. Les essais à 70 Hz documentent la variante; ils ne changent pas le filtre global livré.

Une mesure du thread physique à pas fixe, en tête-à-tête headless pendant 0,85 s, est disponible par `dotnet src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll --ffb-benchmark realtime`. Trois mesures par cadence ont donné des médianes de 327/543/560 pas/s à 400/800/1 000 Hz (plages 319–335, 534–598 et 547–563). Les temps moyens de calcul sont restés sous 0,13 ms dans les séries dédiées; la majorité des échéances étaient tardives, avec des retards maximaux ponctuels de 3 à 9 ms après le premier échantillon de chauffe. Cette mesure courte dépend de l’ordonnanceur et ne justifie aucun changement de cadence par défaut. Elle ne mesure ni le pilote DirectInput ni la réponse de l’actionneur. Le hub garde ses métriques de cadence, âge d’échantillon, pas FFB sautés et envois acceptés pour l’essai Windows.

### Comparaison rFactor 2 et validation matérielle

Studio 397 documente l’afficheur de réglage FFB du mode développeur (`Ctrl+V`) et des réglages de base pour des bases MOZA. Ces pages décrivent les outils et réglages matériels; elles ne fournissent pas une mesure comparable du couple de pneu ou des bosses. Les chiffres ci-dessus comparent seulement les traces de RacingGame; ils ne prétendent pas reproduire rFactor 2. Une comparaison physique demande le même volant, la même jante, la même rotation, le même réglage de base, des masses/charges avant et pneus rapprochés, le même rayon, la même accélération latérale et la même surface. Égaliser d’abord perceptivement l’effort médian sous la limite, puis mesurer les deux bases à la jante pour comparer pente, chute, reprise et détail du relief. [Mode développeur de Studio 397](https://docs.studio-397.com/pages/viewpage.action?pageId=37945954) · [Guide MOZA de Studio 397](https://docs.studio-397.com/display/UG/MOZA%2BRacing)

Aucune base physique n’est disponible dans cet environnement. Le signe sur l’actionneur, le seuil perceptible, la latence du choc, la stabilité, l’écrêtage matériel et la séparation du grip sous une texture de piste restent à vérifier. Pour le faire, relever modèle, firmware et pilote, diamètre de jante, couple maximal, rotation, interpolation, amortissement, friction et inertie; garder la limite DirectInput de 5 % pour vérifier d’abord le signe et l’arrêt. Comparer ensuite le cercle et les bosses de 5–20 mm à 9 et 20 m/s sous un effort établi égalisé, avec traces synchronisées et si possible un capteur de couple à la jante.

### Coût mesuré du solveur à 400 Hz

Mesure historique, i5‑7200U, .NET SDK 10.0.404, Windows x64, Release et compilation à plusieurs niveaux désactivée avec `DOTNET_TieredCompilation=0`. Le même harnais a été compilé contre `11d9986` et la version FFB. Chaque version compte trois passages de 30 000 pas après 10 000 pas de chauffe. Les valeurs du tableau sont les médianes des trois passages en µs par pas.

| Version | Moyenne | p50 | p95 | p99 | p99,9 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Avant | 36,08 | 29,90 | 63,70 | 130,40 | 459,40 |
| Après | 28,81 | 24,50 | 48,80 | 59,40 | 137,60 |

Le maximum observé passe de 5 158,00 à 606,50 µs. Le nombre de pas au-delà du budget de 2 500 µs passe de 13 à 0 sur 90 000 pas mesurés par version. Ce sont des temps muraux sensibles à l’ordonnanceur Windows et à la charge de la machine. Ils couvrent le solveur sur ce profil.

### Validation matérielle et comparaison externe

L’énumération DirectInput sous Windows a été exercée avec la sortie désactivée. Aucun contrôleur n’a été détecté dans l’environnement de test. Le traitement, la fraîcheur, les reprises et le gain ont été vérifiés avec la sortie simulée du module. Le signe sur la base, le couple mécanique, la cadence réellement tenue par le pilote, les transitoires brefs et le retour à zéro après interruption ou déconnexion restent à mesurer sur une base connectée.

rFactor 2 sert de référence de qualité. Studio 397 documente une vue de réglage FFB dans le mode développeur et des configurations de roues MOZA. Une comparaison chiffrée demande des manœuvres comparables avec le même volant et le même réglage matériel, des charges et vitesses couplées à des traces synchronisées de couple et de consigne. Mesurer la pente de montée du couple en virage, la chute à la limite et le pic, le retard et la durée sur une bosse. Les données nécessaires à cette comparaison restent à acquérir. [Mode développeur rFactor 2](https://docs.studio-397.com/pages/viewpage.action?pageId=37945954) · [Profils MOZA de Studio 397](https://docs.studio-397.com/display/UG/MOZA%2BRacing)
