# Prompt 04 — Émission des traces de glisse

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-session.md](contrat-session.md).

**But.** Produire, côté session, des échantillons de traces espacés régulièrement, sans dépendre de la cadence d'affichage.

**Fichiers.** Nouveaux : `src/RacingGame.Session/SkidMarks.cs` (`SkidMarkSample`, `SkidMarkQueue`, `SkidMarkSettings`, émetteur), `src/RacingGame.Physics.Headless/SkidMarkScenarios.cs`. Modifiés : `src/RacingGame.Session/PhysicsSession.cs`, `Program.cs`.

**Modèle à suivre.** `CabinVibrationQueue` / `ConfigureCabinVibration` dans `PhysicsSession.cs` (alimentation à chaque pas, sous-pas compris) et `src/RacingGame.Session/CabinVibration.cs`.

**Travail.**
1. À chaque pas, pour chaque roue en contact : puissance de glissement à partir de `WheelTelemetry` (forces, `LongitudinalSlipRatio`, `SlipAngleRadians`, vitesse du véhicule). Intensité = `clamp((P − StartWatts) / (FullWatts − StartWatts), 0, 1)`.
2. Émettre un échantillon chaque fois que le contact a parcouru `SpacingMeters` depuis le dernier, en interpolant la position entre deux pas (à 400 Hz, 80 m/s = 20 cm par pas). `StartsStrip = true` au premier échantillon après une interruption (intensité nulle, perte de contact, nouvel essai).
3. `NormalUp` et `OnCurb` : interroger `ITrackQuery` de la session au point de contact (`MaterialId == Curb`).
4. File pleine : ignorer l'échantillon, compter les pertes (propriété `Dropped`).

**Scénarios.**
- Roue bloquée en ligne droite (freinage sans ABS) : ruban continu, espacement 5 cm ± 1 cm, intensité > 0,8.
- Freinage ABS : intensité qui oscille ; nombre de rubans (`StartsStrip`) cohérent avec la période du modulateur à ±1 cycle (réutiliser la configuration d'`AbsModulatorScenarios`).
- Roulage normal à 50 km/h : aucun échantillon.
- File SPSC : producteur et consommateur sur deux threads, aucune perte ni duplication sous la capacité.

**Doc.** `src/RacingGame.Session` : section dans le README le plus proche ou dans `docs/ARCHITECTURE.md` (« Flux d'une commande et de l'état publié » : nouvelle file), réglages `SkidMarkSettings`.

---
