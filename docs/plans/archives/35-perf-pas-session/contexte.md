# Chantier « perf-pas-session » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-02)

- **Symptôme** : impossible de rouler à 2 000 Hz avec une grille d'adversaires. Estimation : 32 voitures × 2 pas × ~11 µs ≈ 0,70 ms par lot de 1 ms, avant l'IA et sans marge. Aucune mesure au-delà de 15 adversaires (`adversaires : coût par voiture`).
- **Réussi si** :
  - `CHARGE 2000 Hz` < 50 % du budget à 31 adversaires (`charge à 31`) ;
  - empreintes au bit près ;
  - 0 octet par pas ;
  - en jeu, à 2 000 Hz avec 31 adversaires : panneau F8 avec `calcul` moyen sous 0,5 ms et `lots abandonnés` à 0.
- **Priorité** : coût CPU sans changer un bit, ni pour le joueur ni pour les adversaires. Consigne de l'utilisateur : « faire mieux qu'un jeu AAA », c'est-à-dire pleine fidélité pour toutes les voitures, ni niveau de détail ni dépôt différé.
- **Hors périmètre** : rien selon l'utilisateur. Le plan laisse la frontière client (`HostControls`) à un autre chantier.

## Faits établis (2026-12-02)

- Banc jetable (Porsche Cup, sol plat, Release) :
  - `VehicleSimulator.Step` avec son frame : ~11 µs ;
  - `ReadSnapshot` + `FromSnapshot` : 1,3 µs, environ 12 % du pas.
- Tailles : `PublishedStep` 6 680 o, `VehicleFrame` 2 592 o, `VehiclePresentation` 2 464 o, `FrameView` 5 800 o.
- À 1 000 Hz, un lot = un pas, et chaque pas est publié. Construire la présentation « à la publication » ne fait donc rien gagner au joueur à 1 000 Hz. À 2 000 Hz, un sous-pas sur deux construit une `PublishedStep` complète jetée, et `with` recopie la présentation (essuie-glaces, adversaires).
- La session lit, à chaque pas : l'état, `BackfireActive`, `WheelSpeedsRadPerSec` (finitude), `ForceFeedback`, `GearChange` ; pour les adversaires, pose, vitesses de roue, braquage et compression (`OpponentState`). `ReadSnapshot` et `FromSnapshot` sont purs.
- Les empreintes (`SolverFingerprintScenarios`) hachent le frame rendu par `Step`. `Step` reste donc tel quel ; le pas léger est une interface facultative, sur le modèle d'`IPhysicsTelemetrySource`.
- Adversaires : en série sur le thread de simulation. Ils partagent avec le joueur une seule `TrackRubberState` et une seule `TrackWaterState` (`SessionComposer` ~l.47-68).
  - Ils écrivent pendant leur pas : dépôts de gomme, débris, passages d'eau, plus la somme globale `TrackWaterState._wheel`.
  - Ils relisent la gomme et l'eau.
  - Seul le joueur fait avancer et publie l'eau.
  - `RoadAlignment` est en lecture seule.
  - Les `AiDriver` de `GameHost` n'ont pas de `WetGripField`.

## Options

- **A, retenue** : pas léger (`IVehicleStepSource`) et une seule `PublishedStep` par lot. Faible risque, empreintes inchangées. Gain modeste (~10 % par adversaire, plus les copies à 2 000 Hz) : seule, elle n'atteint très probablement pas 50 % (estimation ~62 %).
- **B, retenue sous condition (prompt 04)** : parallélisme des adversaires par grappes d'empreinte. Résultat identique au bit à l'ordre série, sans retard ni niveau de détail.
- B', écartée : la pratique courante des moteurs (job par voiture et dépôts de piste en double tampon fusionnés en fin de pas). Elle change le comportement des adversaires (dépôts vus avec un pas de retard) et la révision du solveur ; l'utilisateur veut faire mieux.
- C, écartée : niveau de détail des adversaires (sans grille thermique, déformation ni émissions). Il change le comportement, et il est inutile si B suffit.

## Raisonnement de B

- Une roue dont la projection est exacte ne touche que des cellules à moins de `R` (portée d'accès) de son point de contact, en coordonnées de route.
- En monde, la distorsion en virage est bornée par `K = 1 + (HalfWidth + R)·κmax`.
- Deux voitures dont toutes les roues sont à plus de `D = 2RK + déplacement + 1 m` ne partagent donc aucune cellule. Leur ordre relatif n'a pas d'effet.
- Une roue hors grille (projection ambiguë possible, accès bornés au bord) force un pas en série.
- La somme globale `_wheel` passe par un journal rejoué dans l'ordre des indices.
- Les sources de commande qui liraient l'état de piste partagé (IA avec eau) forcent la série.

## Pré-mortem

- Départ groupé : les 31 voitures forment une seule grappe, et le pas repasse en série au moment le plus chargé. Mesuré par `CIRCUIT peloton` (prompt 07) et par l'essai en jeu départ compris. Si la cible y échoue, un plan suivant traitera la parallélisation à l'intérieur d'une grappe.
- Course de données non vue par la règle : scénario 3 (31 IA, pluie, peloton, bouclage, hors route) comparé au bit à la série, cinq passes au prompt 07, revue au prompt 08.
- Réveil des travailleurs trop lent à 1 kHz : le thread de simulation prend lui-même des grappes ; le gain se dégrade sans blocage.
- `charge à 31` sur sol plat est optimiste (aucun état partagé) : `charge sur circuit` et l'essai en jeu la complètent.

## Décisions

- 2026-12-02 : option A, puis B seulement si `CHARGE 2000 Hz` > 50 % après A (prompts 05 à 07 conditionnels au prompt 04). B doit être identique au bit à la série (consigne « faire mieux qu'un jeu AAA »).
