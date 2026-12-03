# Chantier « gerbes-eau » — index

Orchestrateur : Haiku, thinking low

Objectif : sous la pluie, chaque voiture (joueur et adversaires) soulève une vague d'étrave et un jet, et laisse un nuage de traîne qui gêne la vue du suiveur et mouille son pare-brise. Calcul dans l'hôte (`SprayPlume`), rendu Godot.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 40-gerbes-eau

## Règles communes

- Le solveur ne change pas : l'empreinte reste identique, sans `--update-fingerprints` ni `SolverRevision`.
- Toute masse, vitesse ou concentration est calculée par l'hôte ; le client n'applique que les règles d'affichage du contrat de rendu.
- Scénarios « gerbe : » du prompt 01 intouchables (valeurs du contrat du panache).
- Prérequis du prompt 04 : correctif de la vapeur (`feature/vapeur-pluie`) fusionné dans `main` puis dans cette branche.
- Validation : règle d'`AGENTS.md` ; exception : au prompt 01, les quatre scénarios « gerbe : » échouent par construction.

## Contrats figés

- [contrat-panache.md](contrat-panache.md) : `SprayPlume`, répartition étrave/jet/brume, bouffées, concentration, pare-brise, cas de référence.
- [contrat-frontiere-gerbe.md](contrat-frontiere-gerbe.md) : `VehicleStepResult`/`OpponentState`, `SprayPublisher`, champs `FrameView`, exceptions de la frontière.
- [contrat-rendu-gerbe.md](contrat-rendu-gerbe.md) : `SprayView` (émetteurs partagés, nuage en `MultiMesh`, niveau de détail), retrait de `TireSpray`.

## Acquis

- Prompt 01 : `SprayPlume.cs` (squelette, `SprayPlumeSettings` avec constructeur explicite, nécessaire pour les initialiseurs de champ d'un struct) et 4 scénarios « gerbe : » (`SprayPlumeScenarios.cs`) enregistrés dans Program.cs ; ils échouent par `NotImplementedException` jusqu'au prompt 02.
- Prompt 02 : `SprayPlume` implémenté selon le contrat. Anneau de 64 bouffées par voiture dans des tableaux alloués au constructeur, positions évaluées analytiquement, entrées non finies ignorées, `Split` et `Step` conformes aux cas de référence ; scénarios « gerbe : » 4/4.
- Prompt 03 : `SprayPublisher` (Host) publie `FrameView.SprayCars/SprayPuffs/SprayPuffCount/WindscreenSprayKgPerM2PerS` (version 5, en-tête natif régénéré) depuis `WaterSprayKgPerS` et `WaterDepthMeters` ; émetteur arrière = `RearAxleOffsetMeters − R` (offset négatif) ; scénario « gerbe : publication des adversaires » vert, empreinte du solveur inchangée.
- Prompt 04 : `SprayView` (Gameplay) alimenté depuis `FrameView.SprayCars/SprayPuffs` : étrave et jet en `GpuParticles3D` partagés avec accumulateurs préalloués (0,5 et 0,3 kg, plafond 64, rien au-delà de 80 m), brume en `MultiMesh` de 512 quads (fondu 100 à 150 m) ; `TireSpray` retiré ; API `WheelContactPosition` et `WheelRadius` sur les deux vues ; `SprayState()` pour la vérification Godot.
- Prompt 05 : `FrameView.WindscreenSprayKgPerM2PerS` transmis à `WindscreenRain` (`SprayKgPerM2PerS`) via `VehicleView.SetWindscreenSpray` ; scénario « gerbe : pare-brise reçu » vert ; exception « lu au prompt 05 » retirée de `FrontiereClientScenarios`.

## Prompts

- [Prompt 01 — Scénarios du panache et squelette](prompt-01.md) — Fait
- [Prompt 02 — Implémenter le panache](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Publication de la gerbe (adversaires, hôte, FrameView)](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Rendu Godot : étrave, jet, nuage de traîne](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Gerbe sur le pare-brise du suiveur](prompt-05.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 06 — Finalisation](prompt-06.md) — À faire — dépend de 04, 05
