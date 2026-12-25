# Contrat — planificateur tactique

Lu par les prompts 02, 04 et 05. Un prompt peut ajouter un membre, jamais en renommer un. Les constantes sont les valeurs initiales : le prompt 06 peut les régler, dans les bornes du § 5, sans toucher aux scénarios.

## 1. Types (`src/RacingGame.AI/TacticalPlanner.cs`)

```csharp
public sealed record TacticalSettings
{
    public float HorizonSeconds { get; init; } = 3f;
    public float MinHorizonMeters { get; init; } = 40f;
    public float MaxHorizonMeters { get; init; } = 120f;
    public int Neighbours { get; init; } = 6;              // de chaque côté dans l'anneau
    public float StandstillGapMeters { get; init; } = 3f;  // d0
    public float HeadwayAtZeroAggression { get; init; } = 0.45f;   // s
    public float HeadwayAtFullAggression { get; init; } = 0.25f;   // s
    public float BrakeShare { get; init; } = 0.5f;         // part de la décélération maximale prise pour freiner
    public float SideMarginMeters { get; init; } = 0.4f;
    public float AlongsideMeters { get; init; } = 2f;      // marge de longueur du « à côté »
    public float AlongsideHysteresisMeters { get; init; } = 0.3f;
    public float EdgeMarginMeters { get; init; } = 0.5f;   // du bord du couloir au centre de la voiture
    public float MaxShiftMeters { get; init; } = 3f;
    public float SlowRatio { get; init; } = 0.6f;          // voiture lente : vitesse < SlowRatio × la sienne
}

public readonly record struct TacticalSelf(float LineLateralMeters, float LeftLimitMeters, float RightLimitMeters, float DecelerationMps2);

public readonly record struct TacticalPlan(float LateralShiftMeters, float SpeedCapMps);   // SpeedCapMps = +∞ : pas de plafond

public sealed class TacticalPlanner
{
    public TacticalPlanner(float aggression, TacticalSettings? settings = null);                              // noyau seul (tests)
    public TacticalPlanner(RoadAlignment road, RacingLine line, float aggression, TacticalSettings? settings = null);   // avec les tables de la ligne
    public TacticalSettings Settings { get; }
    public float HeadwaySeconds { get; }       // lerp(HeadwayAtZeroAggression, HeadwayAtFullAggression, clamp(aggression, 0, 1))
    public TacticalPlan Decide(RaceView view, int selfId, in TacticalSelf self);
    public TacticalPlan Decide(RaceView view, int selfId, float fractionalNode, float previewMeters, float decelerationMps2);
}
```

- La seconde `Decide` lit les tables de la ligne (§ 3) puis appelle la première. Elle exige le constructeur avec route.
- `Decide` ne modifie rien, n'alloue pas, ne lit que `RaceView` et ses arguments. `view.Car(selfId).Present` faux : plan neutre `(0, +∞)`.

## 2. Algorithme de `Decide(view, selfId, self)`

Notations : `me = view.Car(selfId)`, `v = max(me.SpeedAlongMps, 0)`, `a_c = BrakeShare × self.DecelerationMps2`, `T = HeadwaySeconds`. Pour une autre voiture `o` d'indice `j` : `ds = view.GapAhead(selfId, j)` (centre à centre, positif devant), `dl = o.LateralMeters − me.LateralMeters` (positif : `o` est à gauche), `g = ds − me.HalfLengthMeters − o.HalfLengthMeters` (pare-chocs à pare-chocs), `C = me.HalfWidthMeters + o.HalfWidthMeters + SideMarginMeters + o.SigmaMeters` (dégagement), `vj = max(o.SpeedAlongMps, 0)`.

1. **Horizon** `H = clamp(HorizonSeconds × v, MinHorizonMeters, MaxHorizonMeters)`.
2. **Voisins.** Rang `r = view.RankOf(selfId)` ; examiner `IdAtRank((r + k) mod Count)` pour k = 1 à `Neighbours`, tant que `ds ≤ H` et `ds ≥ 0` (devant), puis `IdAtRank((r − k) mod Count)` tant que `−ds ≤ me.HalfLengthMeters + o.HalfLengthMeters + AlongsideMeters` (derrière, voitures « à côté »). Un voisin d'indice `selfId` ou absent est ignoré.
3. **À côté** (`|ds| < me.HalfLengthMeters + o.HalfLengthMeters + AlongsideMeters`) : si `|dl| < C + AlongsideHysteresisMeters`, la voiture est à gauche (`dl ≥ 0`) ou à droite. Cible de décalage latéral absolu `l* = o.LateralMeters − C` si à gauche, `+ C` si à droite. Si une voiture à gauche et une voiture à droite sont toutes deux dans ce cas : pressée, décalage 0. Sinon la cible est prioritaire sur le point 5 ; elle est bornée à [`RightLimit`, `LeftLimit`] puis à ±`MaxShiftMeters` autour de `LineLateralMeters`. Une voiture à côté ne donne jamais de plafond de vitesse.
4. **Devant** (`ds` au-delà du « à côté », `ds ≤ H`) : la plus proche (plus petit `g`) dont `|dl| < C + AlongsideHysteresisMeters` est le bloqueur `j*` (l'hystérésis garde le décalage tant que la voiture n'est pas dépassée). Sans bloqueur : ni plafond, ni décalage.
   - `g_eff = g − (StandstillGapMeters + T × vj)`.
   - Plafond de suivi `cap_j` : si `g_eff ≥ 0` : √(vj² + 2 a_c g_eff) ; sinon `max(0, vj + 0,5 × g_eff)`.
5. **Voiture lente** (`vj < SlowRatio × v`) : chercher un côté libre.
   - Cibles `l_gauche = o.LateralMeters + C` et `l_droite = o.LateralMeters − C`.
   - Un côté est praticable si sa cible est dans [`RightLimit`, `LeftLimit`], si `|cible − LineLateralMeters| ≤ MaxShiftMeters`, et si aucune autre voiture `m` examinée avec `0 ≤ ds_m ≤ ds_j + 10` n'a `|m.LateralMeters − cible| < me.HalfWidthMeters + m.HalfWidthMeters + SideMarginMeters + m.SigmaMeters`.
   - Deux côtés praticables : celui de plus petit `|cible − LineLateralMeters|`, à égalité la gauche. Décalage = cible − `LineLateralMeters`.
   - Plafond : `cap_j` tant que `|me.LateralMeters − o.LateralMeters| < C` (encore en recouvrement), sinon aucun. Aucun côté praticable : décalage 0, plafond `cap_j`.
6. **Voiture qui roule** (non lente) : décalage 0, plafond `cap_j`.
7. Résultat : décalage du point 3 s'il existe, sinon celui du point 5 ; plafond = celui des points 5 et 6 (le point 3 n'en donne pas).

## 3. Tables de la ligne (constructeur avec route)

Pour chaque nœud `i` de `line.Corridor` (alloué une fois) : `lineLateral[i]` = `road.Project(line.Points[i]).Offset` ; bords du couloir = projection de `corridor.Point(i, LowerOffset(i))` et de `corridor.Point(i, UpperOffset(i))` ; `leftEdge[i]` = le plus grand des deux décalages, `rightEdge[i]` = le plus petit. Le décalage d'un point du couloir est positif à gauche dans le repère de la route, alors que les décalages du couloir sont positifs à droite : seule la projection fait foi.

`Decide(view, selfId, s, previewMeters, a)` : nœuds de `floor(s)` à `ceil(s + previewMeters / SpacingMeters)` ; `LineLateralMeters` = `lineLateral` interpolé au nœud de fin ; `LeftLimit` = min des `leftEdge` − `me.HalfWidthMeters` − `EdgeMarginMeters` ; `RightLimit` = max des `rightEdge` + `me.HalfWidthMeters` + `EdgeMarginMeters`.

## 4. Branchement dans `AiDriver`

- `public TacticalPlanner? Tactics { get; init; }` ; `UsesRaceView` vaut `Tactics is not null` ; `BindRaceView(view, id)` garde la vue et l'indice.
- `public const float PlanPeriodSeconds = 0.05f, ShiftRateMps = 2.5f` ; `public float LateralShiftMeters` (décalage appliqué, gauche positif) ; `public float SpeedCapMps` (plafond appliqué, +∞ sans plafond).
- Dans `GetCommand`, **seulement si** `Tactics` et une vue liée existent :
  1. minuteur de plan : `_planTimer += dt` ; à `PlanPeriodSeconds`, retirer la période et appeler `Tactics.Decide(view, id, s, speed × 0,6 + 10, capability.Deceleration(speed))` ; garder décalage et plafond cibles. Au `Reset`, minuteur = `(id mod 16) × 0,003` s, décalage et plafond neutres.
  2. `_shift` = `Approach(_shift, décalage cible, ShiftRateMps × dt)`.
  3. `lateralError = Vector2.Dot(onLine − point, left) + _shift` : `left` est le vecteur gauche de la ligne, le décalage est donc positif à gauche comme dans la vue.
  4. `targetSpeed = min(targetSpeed, plafond)` et `nextSpeed = min(nextSpeed, plafond)`, avant `UpdateRecovery`.
- Sans `Tactics` (ou sans vue liée), aucun de ces calculs : le chemin reste identique au bit près.
- Perte de contrôle (scénarios) : `|OffLineMeters − LateralShiftMeters| > 4` ou `IsRecovering`.

## 5. Valeurs de référence (prompts 02 et 04)

Tous les cas : `me` d'indice 1, station 100, décalage 0, vitesse 50 m/s ; `o` d'indice 2 ; demi-longueur 2,2 m et demi-largeur 0,95 m pour les deux ; incertitude 0 ; `TacticalSelf(0, +6, −6, 15)` ; agressivité 0,5 (T = 0,35 s) ; circuit fermé de 1 000 m ; `a_c` = 7,5 m/s² ; `C` = 2,3 m.

| Cas | `o` : station, décalage, vitesse | Résultat (décalage ; plafond), à 0,01 près |
|---|---|---|
| A suivi | 130, 0, 48 | 0 ; 48,90 (g = 25,6, g_eff = 5,8) |
| B trop près | 120, 0, 48 | 0 ; 45,90 (g_eff = −4,2) |
| C voie libre | 130, 3,0, 48 | 0 ; +∞ |
| C' incertitude | 130, 2,4, 48, `SigmaMeters` 0,14 (C = 2,44) | 0 ; 48,90 |
| D arrêtée, côtés libres | 160, 0, 0 | +2,30 ; 28,09 (côté gauche à égalité) |
| E arrêtée, côtés bloqués | 160, 0, 0 avec `TacticalSelf(0, +1, −1, 15)` | 0 ; 28,09 |
| F à côté | 101, +1,5, 50 | −0,80 ; +∞ |
| J pressée | deux voitures `o` en 100, décalages +1,5 et −1,5, vitesse 50 | 0 ; +∞ |
| K derrière | 70, 0, 48 | 0 ; +∞ |
| L anneau | `me` en 990, `o` en 20, décalage 0, vitesse 48 | 0 ; 48,90 |
| M hors horizon | `me` vitesse 20 (H = 60), `o` en 180, vitesse 0 | 0 ; +∞ |
| N agressivité 0 | cas A, T = 0,45 | 0 ; 48,16 |
| O agressivité 1 | cas A, T = 0,25 | 0 ; 49,63 |

- Cas D : la voiture est encore en recouvrement (`me.LateralMeters` = 0) : le plafond de 28,09 s'applique. Cas D' (D avec `me.LateralMeters` = +2,4) : `|dl|` = 2,4 est sous `C` + 0,3 mais pas sous `C` : décalage +2,30 conservé, plafond +∞ (résultat 2,30 ; +∞).
- `TacticalPlanner(0,5).HeadwaySeconds` = 0,35 ; `TacticalPlanner(0).HeadwaySeconds` = 0,45 ; `TacticalPlanner(1).HeadwaySeconds` = 0,25 ; `TacticalPlanner(7)` borne à 0,25.
