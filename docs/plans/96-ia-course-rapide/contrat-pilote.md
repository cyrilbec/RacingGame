# Contrat — pilote humain (force, traits, aléa)

Lu par les prompts 02, 03, 09, 10. Un prompt peut ajouter, pas renommer.

## Aléa (`src/RacingGame.AI/DriverRandom.cs`)

`public struct DriverRandom` : SplitMix64. `DriverRandom(ulong seed)` ; `ulong NextUInt64()` (z += 0x9E3779B97F4A7C15 ; z = (z ^ z>>30)·0xBF58476D1CE4E5B9 ; z = (z ^ z>>27)·0x94D049BB133111EB ; z ^ z>>31) ; `float NextFloat()` ∈ [0, 1) = `(NextUInt64() >> 40) * (1f / (1 << 24))` ; `float NextSigned()` = 2·NextFloat − 1. Graine d'un pilote : `DriverSeed(ulong raceSeed, int carIndex) = raceSeed ^ ((ulong)(carIndex + 1) * 0x9E3779B97F4A7C15)`. Cas de référence : `new DriverRandom(0).NextUInt64() == 0xE220A8397B1DCDAF`.

## Traits (`src/RacingGame.AI/DriverPersona.cs`)

`public sealed record DriverPersona(float Strength, ulong Seed)`, `u = (Strength − 0,80) / 0,20` borné [0, 1]. Valeurs dérivées (propriétés calculées une fois au constructeur, tirage `DriverRandom(Seed)` dans cet ordre) :

| Trait | Formule |
|---|---|
| `ReactionSeconds` | 0,32 − 0,12·u + 0,04·NextSigned() |
| `SpeedNoiseSigma` (relatif) | 0,012 · (1 − 0,6·u) |
| `LineNoiseSigmaMeters` | 0,25 · (1 − 0,5·u) |
| `ErrorProbabilityPerCorner` | 0,004 · (1 − 0,75·u) |
| `MinTimeGapSeconds` (suivi) | 0,30 + 0,10·(1 − u) |
| `Aggression` ∈ [0, 1] | 0,35 + 0,3·u + 0,1·NextSigned() |

`DriverPersona.Perfect` = force 1, aucune dispersion ni erreur (bruits à 0) : sert au chrono de référence et aux essais existants (`AiDriver` sans persona se comporte exactement comme aujourd'hui, au bit près).

## Bruit par tour (dans `AiDriver`)

- Au premier ordre et à chaque passage du nœud 0 : tirage d'un champ par nœud, corrélé : valeurs aléatoires tous les 12 nœuds (60 m) pour la vitesse, tous les 20 nœuds (100 m) pour la ligne, interpolées linéairement (boucle refermée). Vitesse : `ε_i = σ_v · NextSigned() · √3` ; ligne : `δ_i = σ_l · NextSigned() · √3`.
- Erreur rare : à chaque entrée de virage (nœud où |courbure| passe au-dessus de 1/150 m⁻¹), tirage ; si `NextFloat() < p`, le coefficient de vitesse des 8 nœuds suivants est multiplié par 1,04.
- Coefficient effectif d'un nœud : `speedScale_i · k(s) · (1 + ε_i) · erreur_i`, avec `k(s) = AiTrackData.SpeedFactorAt(s)`. Profil recalculé **sans allocation** : `SpeedProfile.ComputeInto(RacingLine, DriverCapability, float pace, ReadOnlySpan<float> scale, Span<float> target)` (même calcul que `Compute`, `Compute` l'appelle).
- Mode trajectoire (plan 97) : le coefficient effectif multiplie `targetSpeedMps_i` au lieu du profil, `k` entre dans l'anticipation comme le prévoit le plan 97 ; le bruit de ligne s'ajoute au décalage suivi ; constructeur `AiDriver(in VehicleSpecs, OptimalTrajectory, RacingLine, DriverPersona, float speedFactor)`.
- Constructeur ajouté : `AiDriver(in VehicleSpecs, RacingLine, DriverCapability, float pace, IReadOnlyList<float>? speedScale, DriverPersona persona, float speedFactor, WetGripField? wetGrip = null)`.
