# Contrat — modèle de vent, physique, replay, options

## Modèle (`src/RacingGame.Physics/Weather/WindModel.cs`)

- `enum WindMode : byte { FromWeather, Calm, Light, Strong, Storm }`
- `readonly record struct WindSettings(WindMode Mode, float AzimuthDegrees, uint Seed, bool ActsOnCar)`
- `readonly record struct WindSample(float MeanMps, float SpeedMps, float AzimuthDegrees, Vector3 VelocityMps)`
- `sealed class WindModel(WeatherTimeline timeline, WindSettings settings)` ; `WindSample Evaluate(double simulatedSeconds)`, sans allocation, calcul en `double`.

Avec `w = timeline.Evaluate(t)`, `I = w.Intensity` (0 à 100), `t` en secondes **simulées** :

- `c = clamp((w.CloudCover01 - 0,2) / 0,8 ; 0 ; 1)` ; `U0 = 2 + 3c`.
- Moyenne `Um` : FromWeather : `I <= 60 ? U0 + (10 - U0)·I/60 : 10 + 7·(I - 60)/40` ; Calm 0 ; Light 3 ; Strong 10 ; Storm 18.
- Phases `φi = 2π·frac(Seed·0,6180339887·(i+1))`, i = 0 à 3.
- `g = 0,5·sin(2πt/23 + φ0) + 0,3·sin(2πt/7,3 + φ1) + 0,2·sin(2πt/3,1 + φ2)`.
- `U = max(0 ; Um·(1 + (0,15 + 0,20·I/100)·g))`.
- `θ = AzimuthDegrees + 20°·sin(2πt/420 + φ3)` : direction **vers laquelle** souffle le vent, depuis le nord vers l'est.
- Repère ISO 8855 monde, nord = +X, est = -Y : `VelocityMps = (U·cos θ ; -U·sin θ ; 0)`.

Cas (Seed 0, t = 0, donc `U = Um`) : `WeatherTimeline.Dry` → 2 ; intensité 30, nuages 0,2 → 6 ; 60 → 10 ; 80 → 13,5 ; 100 → 17 (± 1e-4). Azimut 90, sec : `(0 ; -2 ; 0)`. Pour tout t : `|U - Um| <= (0,15 + 0,2·I/100)·Um + 1e-4` ; Calm : vecteur nul.

## Physique et session

- `interface IWindReceiver { void SetWind(Vector3 velocityMps); }` (`Physics/Contracts`), implémentée par `VehicleSimulator` : remplace `WindVelocityMps` de l'atmosphère, densité inchangée.
- `PhysicsSession.ConfigureWind(WindModel)` : avant chaque pas, une seule évaluation, appliquée au joueur et aux adversaires, avec la même horloge de temps simulé que le ciel publié (remise à zéro à chaque essai). 0 allocation.
- `ReplayConditions` gagne `WindSettings? Wind` (null par défaut). `SessionComposer` appelle `ConfigureWind` seulement si `Wind` non nul et `ActsOnCar`. Sans `Wind` : identique au bit à aujourd'hui.
- Replay : clés `wind.mode`, `wind.azimuth`, `wind.seed`, `wind.car` ; absentes → `Wind` null ; `IsDefault` en tient compte.

## Options (groupe `weather`, `InRequest = true`, `OptionApply.NextStart`)

| Id | Type | Valeurs | Défaut | Libellé |
|---|---|---|---|---|
| `weather.wind` | Choice | `FromWeather`, `Calm`, `Light`, `Strong`, `Storm` | `FromWeather` | Vent |
| `weather.winddirection` | Integer | 0 à 355, pas 5, « ° » | 45 | Direction du vent |
| `weather.windcar` | Toggle | — | activé | Vent sur la voiture |

La graine du vent est `weather.seed`. Une partie lancée par l'hôte a toujours un `WindSettings`. Aucune option existante renommée (`docs/plans/archives/25-launcher/contrat-options.md`).
