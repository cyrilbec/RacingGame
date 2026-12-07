# Contrat — comportement

Comportement : `RacingGame.Host/Wildlife/` ; types de définition : `RacingGame.Frontend/Wildlife/` (lecteur des fichiers) ; `HostBirdDensity` : `Host.Contract.Launcher`. Repère physique, SI. Aucune horloge, aucun `System.Random` : tirages par hachage SplitMix64 de (graine, groupe, numéro d'envol, oiseau, usage). Aucune allocation après le constructeur.

## API

- `BirdSpecies`, `BirdSite`, `BirdGroup`, `SoarArea`, `BirdWorldDefinition(Species, Groups, Soar, Seed)` : miroirs de [les données](contrat-donnees.md).
- `BirdWorld(BirdWorldDefinition, HostBirdDensity)` ; `Reset(float rainPercent)` ; `Step(in WildlifeTrafficSample, float rainPercent, Vector3 windMps)` ; `int Evaluate(double timeSeconds, Vector3 viewerMeters, Span<BirdPose>)` (pure : ne modifie rien).
- `BirdPose(Vector3 PositionMeters, float YawRad, float PitchRad, float RollRad, float Scale, float FlapPhase01, float FlapAmplitude01, float Head01, byte Species, byte Mesh)`.
- Lecture : `BirdGroupState State(int group)` (`Calm`, `Alert`, `Airborne`, `Landing`), `int FlushCount(int group)`, `float Habituation(int group)`.

## Menace (par pas, par groupe ; plan horizontal)

Centre c = moyenne des points du site courant, ρ = plus grande distance à c. Par voiture : r = c − p, s = |v|, d = max(0, |r| − ρ), k = 1 − 0,5·h.
`near` = (d < Rn·k et s > 1) ou d < 6. Si s > 3 et r·v > 0 : tA = max(0, r·v/s − ρ)/s, dca = max(0, |r − v·(r·v)/s²| − ρ).
Envol : `near`, ou (tA ≤ H et dca ≤ Rf·k). Alerte : d < 2·Rn·k, ou (tA ≤ 2H et dca ≤ 2·Rf·k). Rejet rapide : |r| − ρ > 250 m.
Accoutumance : +0,2 à chaque envol (plafond 1) ; h ×= exp(−dt/240) à chaque pas.

## Fuite et vol (`ground`, `perch`)

gauche = (−v.y, v.x)/s ; côté = signe(r·gauche) (0 → +1) ; dir = normalise(0,8·côté·gauche + 0,2·v/s) ; s ≤ 3 : dir = r/|r|. Vent |w| > 0,5 : dir = normalise(dir − 0,4·min(|w|/8, 1)·w/|w|).
Délai par oiseau u·stagger ; écart propre : dir tourné de ±25°, Hc × [0,8 ; 1,2].
- Avec `alternate` : Bézier cubique P0 = point actuel, P3 = point d'arrivée, P1 = P0 + dir·0,35·|P3−P0| + haut·Hc, P2 = P3 + haut·Hc ; durée T = max(2,5 ; (|P3−P0| + 2Hc)/Vc) ; abscisse u²(3−2u) (départ et arrivée à vitesse nulle). Le site courant devient la destination.
- Sans : Bézier vers W = c + dir·40 + haut·Hc, abscisse u²(2−u), P2 = W − tangente·Vc·T/3 (arrivée à Vc), puis orbite de centre c + haut·Hc, rayon 40, départ en W, vitesse Vc. Retour quand aucune menace depuis un délai tiré dans `calm` : Bézier, abscisse u + u² − u³, de la pose courante (P1 = pos + vitesse unitaire·Vc·T/3) au point (P2 = point + haut·4), durée max(3 ; 1,2·distance/Vc), délai par oiseau.
Nouvelle menace en vol (≥ 1 s après le dernier envol) ou à l'atterrissage : nouveau plan depuis les positions courantes.

## Pose

Lacet et tangage : direction de la vitesse (tangage borné à ±45°). Roulis = −atan(Vc·dψ/dt / 9,81), borné à ±50° (virage à gauche : roulis négatif).
Vol : phase = frac(flapHz·τ + u) ; amplitude 1 à l'envol et à l'arrivée, en croisière alternance battement/plané (part planée `glide01`, amplitude 0,05).
Posé (`Mesh` 0) : cycle propre de 2 à 5 s, picorage `Head01` 0→1→0 ou tête droite ; lacet ±0,4 rad autour de celui du point ; en `Alert`, `Head01` = 0. Amplitude 0.
`soar` : cercle (rayon × [0,6 ; 1,3], phase propre), altitude z + Hc ± 8 et ondulation de 3 m, vitesse Vc, toujours en vol.

## Densité, pluie, publication

`Few` : groupes d'indice pair seulement, effectifs `soar` divisés par 2 (arrondi haut). Au `Reset`, pluie > `rainShelterPercent` : 30 % des oiseaux posés (au moins 1), aucun `soar`.
`Evaluate` : oiseaux à ≤ 400 m du point de vue (`soar` : 1 500 m), groupes les plus proches d'abord, jusqu'à la taille de `destination`.
