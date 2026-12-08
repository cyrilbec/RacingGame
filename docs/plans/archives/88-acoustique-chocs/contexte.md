# Chantier « acoustique et chocs » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-07)

- **Symptôme** : les chocs de carrosserie sont muets, une roue qui tape (butée, retombée, vibreur attaqué) n'a pas de son propre, et l'acoustique est identique en rase campagne, entre deux murs ou sous un pont.
- **Réussi si** : scénarios headless (déclenchement, anti-répétition, seuils, choix de zone et de matière, valeurs du modèle de réverbération, 0 allocation, déterminisme) ; à l'oreille, la liste de [contrat-essais-oreille.md](contrat-essais-oreille.md), GT3 R et Cup.
- **Priorité** : ressenti, puis coût CPU (thread physique et callback DSP sans allocation ni verrou), puis durée.
- **Hors périmètre** : adversaires, spotter, public ; collision roue contre obstacle (la physique n'en a pas, voir faits) ; menu de réglages dans les clients.

## Faits établis (commit a1ff2cf2, 2026-12-07)

- `PhysicsSession.AdvanceCore` (~l.398-400) émet `SimulationAudioEventKind.Impact` **à chaque pas** tant que `|ChassisImpulseNewtonSeconds| > 22 N·s` : pas de front ni d'anti-répétition ; un frottement remplit la file (256) en moins d'une seconde. Seuil par pas, donc dépendant de la fréquence (400 Hz de référence).
- `ImpactForce` (~l.444) : énergie de dégâts / 150 kJ, sinon impulsion / 120 N·s ; testée par le scénario « Dégâts : … force audio » (Program.cs:601) : on la garde intacte.
- Télémétrie caisse : `ChassisContactCount`, `ChassisSoilContact`, `ChassisImpulseNewtonSeconds` ; ni point de contact, ni normale, ni matière. `DamageState.LastEventEnergyJ` par `DamageZone` (Front … Floor, Roof) quand les dégâts sont publiés.
- Roues : `WheelTelemetry.SuspensionCompressionMeters`, `SuspensionSpeedMps`, `HasContact`, `Surface` (dont `Curb`) ; butée `BumpStopEngagementTravelFraction`, `BumpStopForceN` (VehicleComponentSpecs.cs ~153). Aucune collision roue-obstacle : la caisse touche par des sphères de manifeste.
- `CabinVibrationSynth` ne lit que la force de suspension filtrée passe-haut (vibreurs compris) : pas d'événement ponctuel.
- Banques FMOD des trois voitures : rôles moteur, boîte, pétarades, transmission, crissement, vent ; aucun choc ; noms d'événements illisibles (GUID).
- Studio et Core partagent un seul système FMOD (`FmodCoreAudioBackend`, ~l.76-146) : groupe « RacingGame Core » enfant du master, limiteur en HEAD du master. Aucune réverbération.
- `obstacles.json` : boîtes orientées sans type. `trackside.json` (rendu seulement) : pneus, glissières, poteaux, avec position. Ponts et tribunes : seulement dans le `.glb` visuel (260 à 946 Mo par circuit) et `dressing.json`.
- Aucun réglage audio utilisateur ; les effets de rendu passent par le contrat et du code de menu dans les deux clients.

## Décisions (2026-12-07, validées par l'utilisateur)

- **Sons de choc hybrides** : synthèse Core (modes amortis + bruit, modèle de van den Doel, Kry et Pai, « FoleyAutomatic », SIGGRAPH 2001 ; Cook, *Real Sound Synthesis for Interactive Applications*, 2002) pour les roues, la couche modale de carrosserie et le frottement ; échantillons CC0 fournis par l'utilisateur pour le froissement des chocs de carrosserie. Écarté : tout synthétisé (gros chocs artificiels), tout en échantillons (frottement peu modulable).
- **Réverbération précalculée hors ligne** : outil Python sur `.glb` + obstacles + trackside + dressing, sortie `acoustics.json` + `acoustics.bin` par circuit, ajouté à l'import. Écarté : sondage à l'exécution (ne voit ni ponts ni tribunes), zones à la main (à refaire pour chaque circuit).
- **Portée** : tout le mix (Studio et Core) par un `SFXREVERB` sur le master avant le limiteur, dosé plus bas en vue intérieure.
- **Réglages** : fichier utilisateur `audio.json` de l'hôte, sans menu ; réglages fins de la réverbération dans `content/audio/acoustics-tuning.json` pour ajuster à l'oreille sans code.
- **Physique intacte** : rien ne change dans `RacingGame.Physics` ; les détecteurs lisent la télémétrie existante dans `RacingGame.Session` (thread physique, donc 0 allocation et banc).
- Seuils exprimés en force (N) et en secondes, pas en pas : même comportement à 400 et 1 000 Hz.
- Choc de roue contre obstacle : non traité (pas de collision roue en physique) ; un choc près d'une roue passe par la carrosserie (zone avant ou côté).

## Pré-mortem

- Réverbération caricaturale ou inaudible → modèle pur à valeurs de référence, plafonds dans le fichier de réglage, essai par lieu typé (ouvert, mur, canyon, pont).
- Ponts non détectés (géométrie mal classée, repère du `.glb`) → test d'alignement obligatoire dans l'outil, rapport des tronçons couverts par circuit (prompt 09) à confronter à la carte.
- Mitraillage de sons au frottement → détecteur à fenêtre, période réfractaire, frottement continu séparé ; scénarios dédiés.
- Doublon avec les vibrations de vibreur → choc de vibreur à l'entrée seulement, au-dessus d'un seuil de vitesse de suspension.
- Échantillons non livrés → couche modale seule, signalée au compte rendu final.
- Coût sur le thread physique ou le callback → scénarios 0 allocation, revue temps réel et banc (prompt 12).
