# Prompt 05 — Aéro, refroidissement, moteur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-specs.md](contrat-specs.md), [contrat-etat.md](contrat-etat.md).

- **Objectif** : un avant ou un arrière abîmé change l'appui et la traînée ; un radiateur touché fait chauffer ; surchauffe et surrégime endommagent le moteur jusqu'à la casse.
- **Fichiers de départ** : `Physics/Simulation/AerodynamicsModel.cs` (`Compute` ~l.146), `Physics/Simulation/VehicleSystemsModel.cs`, `Physics/Simulation/PowertrainModel.cs`, `Physics/Dashboard/DashboardSignals.cs` (constantes `DashboardSignal`, `EngineAlarm`).
- **Aéro**
  - `FrontDownforceScale`, `RearDownforceScale`, `DragScale`, détachements : facteurs appliqués dans `AerodynamicsModel.Compute`, en entrée explicite, sur l'appui avant, l'appui arrière, l'équilibre et la traînée de la carte d'appui.
  - `coolingDrag.ductOpening` réduit si le radiateur est écrasé.
- **Refroidissement**
  - `CoolingEfficiency01` multiplie les termes de refroidissement par l'air de l'eau dans `VehicleSystemsModel`.
  - Fuite au-delà de `leakCrushMeters` : `CoolantFraction01` décroît et réduit la capacité thermique et le refroidissement de l'eau.
- **Moteur**
  - Endommagement par surchauffe (au-delà des seuils eau et huile) et par surrégime imposé, par exemple au rétrogradage (`(rpm − overrevRpm)² · k · dt`).
  - Casse immédiate au-delà de `instantFailureRpm`.
  - Couple réduit dans `PowertrainModel`. Moteur serré : arrêt sans redémarrage jusqu'au reset, roues motrices bloquées si l'embrayage est engagé (énoncer le choix avant de coder).
- **Tableau de bord** : `engineAlarm` reste piloté par la température ; ajout du signal `engineDamage01` (constante `DashboardSignal.EngineDamage01`).
- **Scénarios** (« Dégâts »)
  - Choc frontal à 60 km/h : appui avant réduit, puis montée de la température d'eau mesurable sur 60 s à vitesse constante face à la même voiture intacte.
  - Rétrogradage forcé à 9 800 tr/min : endommagement > 0 ; à 11 000 tr/min : casse.
  - `VisualOnly` : inchangé.
  - « Empreinte dégâts » régénérée et justifiée.
- **Scénarios d'itération** : `RG_ONLY=Dégâts|Empreinte du solveur|tableau de bord`.
- **Doc** : sections « Aéro et refroidissement » et « Moteur » de `docs/degats.md` ; `docs/aerodynamics.md` (facteurs de dégâts).
