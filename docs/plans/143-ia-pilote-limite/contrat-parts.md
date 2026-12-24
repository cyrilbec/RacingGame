# Contrat — profils partagés, parts d'adhérence, niveau, style, pluie

Lu par les prompts 03, 05, 06, 07 et 09. Un prompt peut ajouter un membre, jamais en renommer un.

## 1. Deux parts

- **ρ, part du pilote** (`DriverShare`, de 0 à 1) : niveau, personnalité, erreur, retour sur la ligne. Elle ne change que la vitesse visée.
- **μ, part de la piste** (`TrackGrip`, de 0 à 1) : eau, pneus froids. Elle change la vitesse visée et la commande (§ 4).
- Le profil se lit à `g = ρ × μ`. À `g = 1`, tous les calculs sont ceux du code actuel, mêmes opérations dans le même ordre : les temps du banc ne bougent pas d'un millième.

## 2. `LimitCourse` (`src/RacingGame.AI/Limit/LimitCourse.cs`), immuable, partagé entre pilotes

```csharp
public sealed class LimitCourse
{
    public static readonly float[] GripRows = [1f, .9f, .8f, .7f, .6f, .45f, .3f];
    public static readonly float[] BrakeRows = [1f, .85f, .7f, .55f, .4f];
    public LimitCourse(LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> speedScale, ReadOnlySpan<float> brakeScale, bool allGrips = true);
    public LimitPath Path { get; }
    public LimitEnvelope Envelope { get; }
    public LimitUse Use { get; }
    public ReadOnlySpan<float> Speeds(int gripRow, int brakeRow);
    public float ReadSpeed(float position, float grip, float brakes);
    public float LapSeconds(int gripRow);              // freins à 1
    public float ShareForGap(float gap);               // § 5
}
```

- `allGrips` faux ne calcule que la rangée 1 : c'est le cas de `LimitRefiner`, qui construit un pilote par candidat.
- `LimitControl` reçoit un `LimitCourse`. L'ancien constructeur reste et en construit un avec `allGrips` faux.
- **Lecture.** Interpolation linéaire entre les deux rangées de g, puis entre les deux rangées de freins, comme `WeakBrakes` aujourd'hui. Sous la dernière rangée : `v(0,3) × √(g / 0,3)`. À `g ≥ 1`, seule la rangée 1 est lue.
- Cas : rangées constantes 50, 48, 46… ; `g = 0,95` donne 49. Dernière rangée à 30 et `g = 0,15` : 21,213.

## 3. `LimitProfile` avec une adhérence `grip`

Paramètre `float grip = 1f` ajouté à `Fill`, `CornerSpeed` et `Propagate` :

- virage et plage longitudinale : `load` devient `load × grip` ;
- freinage : `brake × share × load × grip` ;
- gaz : `min(drive × use.Drive × min(load, 1), grip × D)` si `grip < 1`, où `D` est le plus grand `DriveLimit` de l'enveloppe. À haute vitesse, la puissance limite avant l'adhérence : une IA de bas niveau n'est pas ralentie en ligne droite.
- poussée de l'hybride : à `grip < 1`, la somme est plafonnée, `min(gaz + boost, grip × D)` ; à `grip = 1`, `boost` s'ajoute comme avant, au bit. Le gain de la poussée se voit à haute vitesse, pas contre le plafond d'adhérence.

## 4. Commande sous μ < 1 (similitude du pneu)

- État établi : `μ × SteadyState(v, a_x / μ, a_y / μ)`, pour l'angle de roue et la dérive. Cas, avec `LimitFixtures` (limite 15 m/s², angle 0,06) : `a_y = 7,5` et `μ = 0,3` donnent 0,018 ; `a_y = 3` et `μ = 0,2` donnent 0,012.
- `LateralLimit(v, a)` devient `μ × LateralLimit(v, a / μ)`, et `LongitudinalRange(v, a_y)` devient `μ × LongitudinalRange(v, a_y / μ)`. Le côté gaz vaut `min(gaz lus à a_y / μ, μ × D)`, sans facteur μ sur la puissance.
- Angles limites des essieux et cible de glissement : multipliés par μ.
- `Pedal(v, a)` reste celle du sec : la pédale donne une force, pas une adhérence.

## 5. Niveau et style

- `DriverStyle.NextLapGap(bool wet)` rend l'écart de tour (niveau, personnalité, bruit, jamais négatif). `NextLapFactor` l'appelle, mêmes tirages : le pilote historique reste identique au bit.
- `ShareForGap(gap)` : ρ tel que `LapSeconds(ρ) / LapSeconds(1) − 1 = gap`, par interpolation linéaire inverse sur `GripRows`, bornée à [0,3 ; 1]. Fonction pure : `LimitLevel.ShareForGap(ReadOnlySpan<float> grips, ReadOnlySpan<float> seconds, float gap)`.
- Cas, avec des temps 100, 102, 105, 109, 114, 125, 145 : écart 0 → 1 ; 0,035 → 0,85 ; 0,05 → 0,8 ; 0,10 → 0,68 ; 0,5 → 0,3.
- **Changement de tour.** ρ rejoint sa nouvelle valeur à 0,05 par seconde au plus.
- **Erreur.** Tirée une fois à l'entrée de chaque virage (`CornerConfidence.Corner`), tenue jusqu'au suivant : `ρ × 1,06` si le résultat ne dépasse pas 1, sinon `ρ × 0,95` (freinage trop tôt). 1,06 est 1,03², l'erreur de vitesse actuelle. Cas : 0,90 → 0,954 ; 0,97 → 0,9215. ρ ne dépasse jamais 1.

## 6. Pneus froids

- `μ_f(d) = c + (1 − c) × min(1, d / D_f)`, `d` étant la distance parcourue depuis `Reset`.
- `c` = plus petit `ColdGripFloor` des deux essieux si la température de départ est sous `OptimalMinC`, sinon 1. Température de départ : couverture si elle est posée, sinon l'air.
- `D_f` : distance au bout de laquelle les quatre pneus sont dans leur fenêtre. Mesurée au prompt 05, une constante commune (la plus longue des quatre voitures).
- **Palier** `p` (prompt 07) : `μ_f(d) = c + (p − c) × min(1, d / D_f)`. `p` est l'adhérence que laisse la température stabilisée (moins de 1 °C par tour, au rythme du niveau 100), du côté froid seulement ; la perte à chaud est déjà dans les temps mesurés de la ligne. Table `ColdTirePlateau` (`src/RacingGame.AI/Limit/ColdTirePlateau.cs`), une voiture inconnue valant 1 : Cup 1, GT3 R 1, Mercedes 1, IndyCar 0,99 (ses pneus avant chauffent sur 13 tours à Long Beach et se stabilisent à 0,989). Contrôle `PneusFroids` : `p` ne dépasse pas l'adhérence mesurée de plus de 0,01, et les voitures à palier 1 atteignent leur fenêtre avant `D_f`.
- Cas : `c = 0,95`, `D_f = 2 000 m`, `d = 1 000 m` → 0,975 (palier 1) ; `p = 0,99` : 0,970.
- Effet mesuré sur le sec, conditions du jeu : voir l'index du plan 143 (« Acquis », prompt 07). À pleine adhérence et pneus dans leur fenêtre au départ, rien ne change.

## 7. Pluie

- `WetGripField` est créé par `AiDriver.BindTrackState` comme aujourd'hui, sur la ligne du pilote à la limite, et relu toutes les 5 s.
- À chaque relecture, dans des tableaux alloués une fois : `μ_e` d'un nœud = plus petite adhérence des 150 m qui suivent ; plafond d'un nœud = `SpeedCap` propagé vers l'arrière par `v² = v_suivant² + 2 × a × ds`, avec `a = 0,4 × μ_e × BrakeLimit(v_suivant)` (0,5 à l'écriture ; baissé au prompt 07, un contact de l'IndyCar à Long Beach sous 50 mm/h).
- `μ = μ_e × μ_f`. Le pas ne fait que lire ces tableaux.
- Le pilote lit ces tableaux à son nœud : `TrackGrip = μ_e` (× `μ_f`) et `WetCapMps` (plafond appliqué à la vitesse visée, comme un plafond imposé). Classe `LimitWet` (`src/RacingGame.AI/Limit/LimitWet.cs`) ; piste sèche liée : `μ_e = 1`, plafond infini, commandes identiques au bit.
- `WetValidated` : posé par l'outil `--ai-limit` après un relais de pluie (50 mm/h, un tour d'échauffement et 3 tours, ni perte, ni mur, ni sortie, meilleur tour au-delà de 1,02 × son meilleur tour sec de validation). Bloc avec `WetValidated` faux et spéciale avec de l'eau : `AiRoster` fabrique le pilote historique, décidé à la composition.
- Hybride sans réglage importé : `AiLimitGenerator` (étape 1) et le cran 2 de `AiLineSource.ResolveLimit` partent de `LimitLine.DefaultHybridKilojoules` (245 kJ par tour) pour une voiture à hybride, 0 pour les autres ; la génération garde ce réglage si son relais est valide et plus rapide qu'à 0.

## 8. Capacité donnée à `AiDriver`

Le pilote à la limite reçoit une vraie `DriverCapability`, tirée de l'enveloppe : accélération et freinage lus par tranches de 2 m/s (0,05 au moins), adhérence latérale ajustée sur les vitesses extrêmes, vitesse maximale. Le plan 142 la lira pour ses distances.
