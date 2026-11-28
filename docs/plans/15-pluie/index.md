# Chantier « pluie » — index

Orchestrateur : aucun (une session par prompt)

Objectif : météo évolutive (intensité 0-100), eau sur la piste, adhérence, aquaplanage, pneus pluie, rendu, pare-brise, audio, IA, feu. Sans météo : identique au bit près.

Prérequis : plans 02, 03, 13 faits.

## Règles communes

- `verify-quick` seulement au dernier prompt ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Sans météo (`StageSetup.Weather` sec) : forces, rejeu et empreinte identiques au bit près ; assertions existantes vertes sans retouche de seuil.
- L'eau n'a qu'un écrivain, le pas du solveur ; les roues n'écrivent que par `ApplyWheelPass` (point d'entrée de la future course à plusieurs voitures).
- Scénarios dans un `*Scenarios.cs` propre au prompt, inscrits au catalogue du README headless. Valeurs initiales = estimations : tout changement justifié dans le compte rendu.
- Godot : une seule instance à la fois.

## Contrats figés

- [contrat-meteo.md](contrat-meteo.md) : chronologie, intensité → mm/h, préréglages, `StageSetup`, rejeu.
- [contrat-eau.md](contrat-eau.md) : carte `RWB1`, `TrackWaterState`, équations, humidité, instantané.
- [contrat-pneus.md](contrat-pneus.md) : composés multiples, pneu pluie, aquaplanage.
- [contrat-pare-brise.md](contrat-pare-brise.md) : `WindscreenWater`, frottement des balais sur vitre mouillée.

## Acquis

- Prompt 13 : verify-quick en échec (code 1). Restent : empreinte solveur (signal `RainLight` du prompt 12 : hachage par index ; décision utilisateur, non régénérée) ; replay « drapeaux inconnus » : les 16 bits des drapeaux sont tous attribués (bit 15 = `RainLight`), plus aucun bit inconnu dans 2 plans d'octets ; il faut un 3e plan (format) : décision à prendre. Eau : Step 26,1 µs sous charge seulement. `abs.cycle` corrigé : `ValidateCompoundModels` passe après les contrôles spécifiques. Non archivé.
- Prompts 01-04 : `WeatherTimeline`, `WeatherPresets`, `TrackDrainageMap`, `TrackWaterState`, `StageSetup.CreateWater`, `Aquaplaning.Lift`.
- Prompt 08 : `WindscreenWater`, `WiperSystem.Step(..., wetnessUnderBlade)` optionnel.
- Prompts 05-06 : `tires.compounds`, `StageSetup.TireCompound` (wet : 1,5 mm) ; `WeatherMenuSettings`, `ReplayConditions`.
- Prompt 07 : `ComposedSession.Water`, `RubberOverlay(..., water?)`, `WeatherLook`, `rg_offroad_wetness`.
- Prompt 09 : `RainParticles`, `WindscreenRain` + shader, `VehicleWiper.DisplayAnglesRad`. GPU I 60 : +0,08 ms.
- Prompt 10 : `RainAudioSynth`, `RainAudioSpec` (`AudioProfile.Rain`), `IAudioBackend.SetRain`, `AudioWheelState.Wet01`, `WetSquealAttenuation`.
- Prompt 11 : `WetGripField` + `AiDriver(wetGrip:)`, `SpeedProfile.Fill`, `Aquaplaning.OnsetSpeed`. Imola I 50 : slick +65 % (bande relevée à 40-90 %), pluie −15 % ; sec identique ; FFB 2 mm = TarmacWet.
- Prompt 12 : `RainLightToggle` (bit 15 du rejeu), signal `rainLight`, `visual.rainLight`, `RainHudStatus` (état de piste, tendance), ligne HUD.
- Ajouts du 03 : `Budget`, `Depths`, `Evaporation*`, `OffRoad*`.

## Prompts

- [Prompt 01 — Météo : chronologie, intensité, préréglages](prompt-01.md) — Fait
- [Prompt 02 — Carte de drainage automatique](prompt-02.md) — Fait
- [Prompt 03 — Eau sur la piste : état et évolution](prompt-03.md) — Fait — après prompts 01, 02
- [Prompt 04 — Adhérence progressive et aquaplanage](prompt-04.md) — Fait
- [Prompt 08 — Pare-brise : eau et frottement des balais](prompt-08.md) — Fait
- [Prompt 05 — Pneus pluie](prompt-05.md) — Fait
- [Prompt 06 — Menu, session et rejeu](prompt-06.md) — Fait
- [Prompt 07 — Rendu de la piste mouillée et du ciel](prompt-07.md) — Fait
- [Prompt 09 — Rendu de la pluie et du pare-brise](prompt-09.md) — Fait
- [Prompt 10 — Audio de la pluie](prompt-10.md) — Fait
- [Prompt 11 — IA et cohérence du retour de force](prompt-11.md) — Fait
- [Prompt 12 — Feu de pluie et affichage](prompt-12.md) — Fait
- [Prompt 13 — Validation complète et cohérence](prompt-13.md) — Fait — échecs documentés ci-dessous
