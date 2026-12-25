# Prompt 03 — Marge latérale retirée une seule fois, puis C1

Modèle : Sonnet, thinking high (réglage conjoint de marges et de contacts)

Contrats à lire : [contrat-scenario.md](contrat-scenario.md), [contrat-planificateur.md](../../142-ia-perception/contrat-planificateur.md) (§ 3), [contrat-course.md](../../144-ia-course/contrat-course.md).

- **Objectif.** `TacticalPlanner.SelfAt` ne retire la demi-largeur qu'une fois (`m` = max(0, demi-largeur − marge déjà retirée par le couloir) + `EdgeMarginMeters`), sans dégrader R3, R5, R7 ni `LesIaRoulent` ; puis C1 passe.
- **Fichiers de départ.** `src/RacingGame.AI/TacticalPlanner.cs` (`SelfAt`, `TacticalSettings`), `src/RacingGame.AI/DrivableCorridor.cs` (constructeur), `src/RacingGame.AI/RacecraftPlanner.cs` (`RoomOver` dans les fichiers partiels), `tests/RacingGame.AI.Tests/Ia/TacticalPlannerTests.cs`.
- **Piste.** La dégradation vient de l'espace gagné à chaque bord (environ une demi-largeur). Compenser par `EdgeMarginMeters` ou les réglages de course qui supposaient l'ancienne place, chiffres à l'appui.
- **Règles.** Scénarios et seuils intouchables. Test qui échoue avant : bords identiques entre un couloir de surface et le couloir d'une ligne.
- **Scénarios d'itération.** `-Palier unit -Only TacticalPlanner` ; `-Palier reference -Only DrapeauJaune`, `-Only RetourEnPiste`, `-Only LesIaRoulent`, `-Only VoitureLente` ; puis `-Only CourseSeizeIa` une fois, en arrière-plan.
- **Critère de sortie.** C1, D1, R1 à R8 et `LesIaRoulent` passent. Si la marge ne peut pas être corrigée sans dégrader un scénario mais que C1 passe sans elle : la laisser, le dire dans les Acquis, `Fait`.
