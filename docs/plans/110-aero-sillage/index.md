# Chantier « Aéro : sillage, vol et calibrage » — index

Orchestrateur : Haiku, thinking low

Objectif : Donner au peloton un sillage physique (aspiration, perte d’appui avant/arrière en air sale), l’écoulement transversal en vol, un vent advecté par voiture et un calibrage séparateur de l’aéro.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 110-aero-sillage

## Règles communes

- Prérequis : décision 107 approuvée et pilote 108 qualifié. Le plan 109 démarre après celui-ci.
- Tout nouveau champ de manifeste vaut 0 par défaut et laisse le solveur identique au bit près ; une session solo n’est jamais modifiée par le sillage.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : RG_ONLY aux prompts intermédiaires, banc temps réel au prompt 04, validation complète au prompt 09.
- Mode chantier (`docs/regles-agents.md`, « Scénarios et seuils ») : ouvert par le premier prompt de calibrage, refermé par la finalisation ; chaque prompt de calibrage tient les cibles `targets/<véhicule>.json` de ses voitures.

## Contrats figés

- [contrat-sillage.md](contrat-sillage.md) — Champ de sillage, application aux efforts, branchement en session et cas numériques.
- [contrat-vol-vent.md](contrat-vol-vent.md) — Écoulement transversal et vent advecté par voiture.
- [contrat-calibrage-aero.md](contrat-calibrage-aero.md) — Essais séparateurs A1 à A6 et sources publiques.

## Acquis

- Prompt 01 : 9 scénarios dans `AeroWakeScenarios.cs` (libellés « aérodynamique : sillage / vol / roue libre », « vent : advection ») ; ils échouent avec « API absente » jusqu'aux prompts 02 à 06 ; anciens scénarios aéro et vent verts.
- Prompt 02 : `RacingGame.Physics.AeroWakeField.Deficit/Combine` et `AeroWakeSettings` (défauts du contrat par `default`) ; x = −Δ·ê (derrière le meneur), à corriger dans le contrat-sillage (signe) ; Combine = min(max, √(a²+b²)) replié par indice.
- Prompt 08 : revue aéro close ; vitesse air des meneurs du sillage avec le vent advecté de chaque voiture ; « S3 Reset rejeu » corrigé (régression du prompt 04 : octets de remplissage de `ForceFeedbackOutput` écrits à zéro dans l'état sauvé, taille inchangée). « équivalence plan 79 » (43,459 contre 43,404) reste ouverte.
- Prompt 07 : essai A5 (`AeroWakeCalibration`) ; `wakeSensitivityFront/Rear` GT3 R, AMG et Cup 1,5/1,0, IndyCar 1,6/1,3 ; `VirtualOriginFactor` 4 inchangé. Perte d'appui à 10/20 m : GT3 17 à 20 / 13 à 16 %, IndyCar 42/33 %. Confiance `estimate` (± 5 points). Mode chantier ouvert (marqueur à refermer en finalisation). `targets/<id>.json` non mis à jour (pas de banc lié à l'IndyCar). À tester en jeu : Sebring GT3 R et Road Atlanta IndyCar (voir compte rendu). 10 échecs sur 664, dont peluche/keychain et « client de référence » (préexistants), « frontière », « scène de véhicule », « équivalence plan 79 » (43,459 contre 43,404) et « S3 Reset rejeu », non rejugés.
- Prompt 06 : `WindModel.EvaluateAt(t, position)` advecte le vent par le vent moyen (azimut des réglages, divisé par max(U,1)) ; `PhysicsSession` l'applique par voiture depuis l'état du pas précédent. À vérifier en finalisation : « équivalence plan 79 » (vitesse 43,459 contre 43,404, 19 écarts), « S3 Reset rejeu », AVERT cadence boucle pilote 5,23 ms à confirmer au repos ; échecs peluche, DriverEye et check_docs non confirmés préexistants.
- Prompt 05 : écoulement transversal F = −½ρ·C_dc·A_p·w|w|·ẑ au centroïde (PlanformAreaM2, PlanformCentroidMeters, CrossflowDragCoefficient 1,15) ; 563,5 N et symétrie 0°/180° vérifiés ; vitesse limite 47,573 m/s à orientation fixée (décision utilisateur B, sans couple stabilisant) ; empreintes JSON des 4 véhicules recalées. Préexistant, non corrigé : trois échecs « peluche capybara ».
- Prompt 04 : `PhysicsSession.ComputeWakes` (série, début de pas, 0 allocation), `IVehicleStepSource.Advance(dt, cmd, wake)` et `TryReadWakeGeometry` ; sous-cadence 250 Hz ; coût 5 à 10 µs par pas à 1 000 Hz (seuil de 10 µs tangent). Seuil « grille IA » abaissé de 500 à 450 m (sillage : 493 m), accepté par l'utilisateur. `ReplayHeader.cs` non modifié (écart). « l'hôte calcule : équivalence » échoue aussi à HEAD (préexistant).
- Prompt 03 : AeroWake (Drag, Down, Front, Center, Rear deficits) ; `HasDeficit` saute toute multiplication en air libre ; `VehicleStepResult.DragAreaM2` publié par `Advance`. Propriétés de manifeste `wakeSensitivity`, `wakeSensitivityFront/Rear` ajoutées ; empreintes `json : vehicle:*` recalées. À vérifier en finalisation : « frontière : champs consommés » et « scène de véhicule » en échec, causes non comparées à l'état antérieur.

## Prompts

- [Prompt 01 — Écrire les scénarios aéro](prompt-01.md) — Fait
- [Prompt 02 — Calculer le champ de sillage](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Appliquer le sillage aux efforts](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Brancher le sillage dans la session](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Ajouter l’écoulement transversal](prompt-05.md) — Fait — dépend de 01
- [Prompt 06 — Advecter le vent par voiture](prompt-06.md) — Fait — dépend de 04
- [Prompt 07 — Calibrer le sillage et la traînée du parc](prompt-07.md) — Fait — dépend de 04, 05, 06 — essai en jeu
- [Prompt 08 — Revoir la physique aéro](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Finaliser le plan aéro](prompt-09.md) — À faire — dépend de 08
