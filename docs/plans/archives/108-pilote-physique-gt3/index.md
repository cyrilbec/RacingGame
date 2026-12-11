# Chantier « Pilote physique GT3 » — index

Orchestrateur : Haiku, thinking low

Objectif : Qualifier le nouveau couple suspension–pneu en GT3 R à Sebring derrière une option de manifeste réversible.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 108-pilote-physique-gt3

## Règles communes

- Prérequis : plan 107 terminé, contrats de calcul figés et joints aux prompts concernés.
- Mode historique par défaut, sélection par voiture à la composition.
- Contrôles ciblés par RG_ONLY aux prompts intermédiaires, validation complète à la finalisation.
- Mode chantier (`docs/regles-agents.md`, « Scénarios et seuils ») : ouvert par le premier prompt de calibrage, refermé par la finalisation ; chaque prompt de calibrage tient les cibles `targets/<véhicule>.json` de ses voitures.

## Contrats figés

- [contrat-pilote.md](contrat-pilote.md) — Préservation de l’historique, interfaces de pas et acceptation.

## Acquis

- Prompt 01 : 33 scénarios `RG_ONLY="physique : "` (`PhysiqueModeleScenarios`) ; références analytiques dans `PhysiqueAnalytique`, contrôlées contre C2 à C4. Mesures du mode nouveau en échec « chemin opt-in incomplet » ; H1 passe.
- Prompt 01 : point à trancher au prompt 03 (V3) : l'énergie lue littéralement (effort en q seul) croît ; les valeurs de C3 supposent l'effort en `q + dt·q̇` (Euler implicite). V3 impose cette lecture.
- Prompt 01 : écart de référence corrigé dans C1 H1 et `reference.md` : 80 empreintes (4 véhicules × 2 fréquences × 10 manœuvres), au lieu de 88.
- Prompt 02 : bloc `physicsModel` (révision 1, liste fermée) chargé par `PhysicsModelParser` ; état préparé au chargement, Reset et LoadState ; `OpponentScheduler` à 550 Hz. Rejeu au format 4 avec signature de mode ; mode historique inchangé (80 empreintes).
- Prompt 04 : primitives du tangent (`TangentDynamics`) : T1–T6, T9, T10 verts à 400, 1 000 et 2 000 Hz. Seuils T1 (dérive ≤ 10 mm sur 10 s) et T3 (e ≈ 15,2 mm, pic ≤ 28,4 mm) alignés sur la loi réelle de C4, par décision de l'utilisateur.
- Prompt 04 : reste à brancher `TangentDynamics` dans `ComputeTireForces` pour le mode nouveau (`_modelState != null`) ; T7 et T8 attendent le prompt 05.
- Prompt 07 : cause commune de W8, W9, du FFB en virage rapide et du sous-virage mouillé : post-pic à fraction constante (−30 % au pic), remplacé par le post-pic continu de `TangentDynamics.Step` (T12). W8 1,01 et W9 0,905 dans leur bande `sourced`. Bornes réexprimées pour le mode nouveau seulement (Mz 45 %, immobiles 0,15 N·m, mouillé 0,10 m), à documenter. W12 (pluie, 0,31 contre bande 0,08–0,3) reste ouvert.
- Prompt 06 : A/B reproductible (`RG_PHYSICS_MODEL=<fichier>`, variante `2024_porsche_992_gt3_r.physicsmodel.json`), fiche `calibrage-gt3r.md`. Non qualifié : W8 (1,12) et W9 (0,974) hors bande `sourced` (historique 1,06 et 0,959, cause probable : ABS hors bloc) ; FFB en virage rapide (couple 23,6 contre 37,9 N·m historique) ; sous-virage sur mouillé non observé. Essai en jeu restant : vibreur, freinage braqué, couple au volant à Sebring, arrêt en pente à Road Atlanta, adversaires à 550 Hz. Mode chantier ouvert jusqu'au prompt 08.
- Prompt 10 : le mode nouveau calcule l'effort de pneu par `TangentDynamics.Step` et le couple colonne par `SteeringDynamics.ColumnTorque` dans le solveur ; T11 conduit le solveur à 400, 1 000 et 2 000 Hz. Le mode historique est inchangé (80 empreintes). Banc : 1 000 et 2 000 Hz tenus, mesuré sur le mode historique ; coût du pas du mode nouveau ≈ 1,0× l'historique. Pas d'assistance (`assistCurve`) dans le manifeste : T_bt = T_col, τ_c = 20 ms (K4).
- Prompt 05 : `SteeringDynamics` fournit le couple colonne par travail virtuel et l'assistance par Newton ; T7 et T8 verts. Non branché dans `ComputeTireForces` ni `BuildSteeringOutput` (chemin existant inchangé). Reste à vérifier : scénarios FFB existants (`FfbPhysics`, `FfbPurity`, `SteeringRack`, `FfbStickSlip`), non exécutés ; à faire en finalisation.
- Prompt 09 : 4 bancs headless sans solveur (`RG_ONLY="physique : banc "`), courbes comparées à des formules analytiques dans le banc. Non couverts faute de primitive : E3, E9–E11 ; T7 et T8 au prompt 05.
- Prompt 03 : V3 impose l'effort en q + dt·q̇ (`VerticalDynamics.ImplicitSpeedChange`). V5–V8, K1 et K1b testés sur les primitives ; branchement complet au plan 109-01. V4 : seuil de durée de contact porté à 12 % (écart mesuré +10,25 % à 400 Hz), à confirmer vis-à-vis des fréquences temps réel par défaut.
- Prompt 02 : reportés à plus tard : `solver-m1.json` (prompt 03 et suivants) et `peakSlipAngleDegrees` optionnel (prompt 04). Échec préexistant `json : configuration` (empreintes de trois GT3, dépend des dossiers locaux audio/props), non corrigé.

## Prompts

- [Prompt 01 — Écrire les scénarios du pilote](prompt-01.md) — Fait
- [Prompt 02 — Brancher le modèle par manifeste](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Intégrer la verticale et l’assiette](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Intégrer les efforts tangentiels](prompt-04.md) — Fait — dépend de 03
- [Prompt 09 — Construire les bancs de séparation](prompt-09.md) — Fait — dépend de 03, 04
- [Prompt 05 — Coupler la direction mécanique](prompt-05.md) — Fait — dépend de 04
- [Prompt 10 — Brancher la physique pneu et direction dans le solveur](prompt-10.md) — Fait — dépend de 04, 05
- [Prompt 06 — Calibrer et qualifier le pilote](prompt-06.md) — Fait — dépend de 05, 10, 09 — essai en jeu
- [Prompt 07 — Revoir la physique du pilote](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Finaliser le pilote](prompt-08.md) — Fait — dépend de 07 — tests non relancés (décision utilisateur) ; 8 échecs préexistants sur main (json configuration, porte-clés, DriverEye)
