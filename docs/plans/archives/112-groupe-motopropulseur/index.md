# Chantier « Groupe motopropulseur » — index

Orchestrateur : Haiku, thinking low

Objectif : Moteur à frottements sourcés, wastegate, push-to-pass et hybride de l’IndyCar, freins à friction et thermique physiques, calibrés par un essai séparateur par paramètre sur le parc actuel.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 112-groupe-motopropulseur

## Règles communes

- Prérequis : plan 109 terminé (pneus, suspension, aéro et ambiante météo figés).
- Tout bloc nouveau est facultatif ; bloc absent = solveur identique au bit près et `SolverRevision.Current` inchangé.
- Paramètres sourcés : `docs/plans/etudes/groupe-motopropulseur/sources.md` et `SPECIFICATIONS.md` de chaque véhicule.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : RG_ONLY aux prompts intermédiaires, banc temps réel au prompt 08, validation complète au prompt 13.
- Mode chantier (`docs/regles-agents.md`, « Scénarios et seuils ») : ouvert par le premier prompt de calibrage, refermé par la finalisation ; chaque prompt de calibrage tient les cibles `targets/<véhicule>.json` de ses voitures.

## Contrats figés

- [contrat-moteur.md](contrat-moteur.md) — Frottements, pompage, wastegate et push-to-pass, avec cas numériques.
- [contrat-hybride.md](contrat-hybride.md) — Moteur électrique sur le vilebrequin, énergie, récupération, cas numériques.
- [contrat-freins.md](contrat-freins.md) — Friction selon la température, thermique du disque, cas numériques.
- [contrat-commandes.md](contrat-commandes.md) — Entrées pilote, sorties de télémétrie et de HUD, rejeux.
- [contrat-calibrage-gmp.md](contrat-calibrage-gmp.md) — Sources publiques, essais G, H, B, D et ordre de calibrage.

## Acquis

- Prompt 01 : 24 scénarios dans `PowertrainPhysicsScenarios.cs` (`RunPowertrain`, `Program.cs`), 4 patchs de test, noms d'API attendus listés dans le résumé de la classe ; échec attendu « API absente » jusqu'aux prompts 03 à 07. Non compilé.
- Prompt 03 : blocs engine.friction, turbo.wastegateAbsoluteBar/availableBoostCurve, engine.pushToPass, engine.hybrid, physics.brakes.thermal déclarés au schéma, chargés et refusés hors plage ; VehicleSpecs.EngineFriction/Wastegate/PushToPass/Hybrid/BrakeThermal nullables. Non compilé, non testé.
- Prompt 05 : `TurboWastegate` et `PushToPassState` ajoutés ; T_i = (T_e+T_f)·p/p_ref avec friction. Save/Load écrit toujours 5 valeurs push-to-pass (format de session modifié, même sans bloc) : à vérifier sur les tests de taille ou de version de sauvegarde. `DriverInputs.PushToPass` lu, non branché aux commandes (prompt 08). Non compilé, non testé.
- Prompt 12 : revue physique faite ; Save/Load n'écrit push-to-pass et hybride qu'avec leur bloc (état des voitures sans bloc inchangé) ; plafond de puissance aligné sur les dégâts. Écarts hors contrat signalés : MGU actif pendant les coupures de combustion ; récupération par le frein à l'arrêt moteur. Non compilé, non testé.
- Prompt 11 : GT3 R, AMG GT3 et Cup ont frottements moteur (A 0,4 bar ; C 0,03 à 0,04 ; D 0,0019 à 0,0025 ; PMEP 0,6) et disques thermiques (fonte, μ nominal 0,45) à valeurs estimées, sans identification. Écart d'inertie GT3 R (0,27) contre Cup (0,112) signalé, non tranché sans G3. Rendement GT3 R ramené à 0,95. Non mesuré.
- Prompt 10 : blocs friction, wastegate, push-to-pass, hybride et brakes.thermal de l'IndyCar renseignés à leurs valeurs sourcées ou estimées ; cibles G4/H1 ajoutées ; mode chantier ouvert. Aucun banc, aucune empreinte régénérée, essai en jeu Road Atlanta non fait. Non compilé, non testé.
- Prompt 09 : `PowertrainBench` imprime G1-G6, H, B1-B3 et D1 par voiture (commande `RG_ONLY="calibrage groupe motopropulseur"`). D1 sans mesure (pas de modèle d'assistance de direction). Non compilé, non testé.
- Prompt 08 : commandes P (push-to-pass), O (hybride déploiement), L (récupération) ; `FrameView.Powertrain` v25 (en-tête édité à la main : à régénérer et comparer) ; replay format 5 ; HUD Godot. Signaux du tableau de bord reportés (structure figée à 29). Lecture Unreal non câblée. Non compilé, non testé.
- Prompt 07 : `BrakeThermal` (fonctions pures), facteur μ dans `MaxBrakeTorque`, thermique par roue dans `UpdateWheelRotation` ; sans bloc, chemin historique conservé. À vérifier au build : `using` implicites de `BrakeThermal.cs` et visibilité de `BrakeDiscThermalSpecs`. Non compilé, non testé.
- Prompt 06 : `UpdateHybrid` ajoute T_mgu au couple net après le démarreur ; E en double, bornes au prorata, redémarrage MGU. Save/Load écrit toujours E et la puissance (format modifié : à vérifier sur les tests de version). `HybridEnergyKj` et `HybridPowerKw` publiés ; contrat client et `DashboardSignals` non câblés (prompt 08). Non compilé, non testé.
- Prompt 04 : mode friction dans `UpdateEngineCombustion` (T = load·(T_e+T_f) − T_f − T_p·(1 − scale·load)) ; bloc absent = code historique. Le facteur de suralimentation historique reste jusqu'au prompt 05. Non compilé, non testé.
- Prompt 02 : `sources.md` rempli pour les 4 voitures ; paramètres sans source publique marqués « estimation » avec plage. À rouvrir au prompt 10 : règlement IndyCar 2026 (pression de suralimentation, quotas), catalogue d'étriers et de disques.

## Prompts

- [Prompt 01 — Écrire les scénarios du groupe motopropulseur](prompt-01.md) — Fait — non validé : tests non lancés, sur consigne
- [Prompt 02 — Sourcer les paramètres du parc](prompt-02.md) — Fait — parallélisable avec 01 (aucun code)
- [Prompt 03 — Déclarer les blocs du manifeste](prompt-03.md) — Fait — non validé : tests non lancés, sur consigne — dépend de 01
- [Prompt 04 — Frottements et pompage du moteur](prompt-04.md) — Fait — non validé : tests non lancés, sur consigne — dépend de 03
- [Prompt 05 — Wastegate et push-to-pass](prompt-05.md) — Fait — non validé : tests non lancés, sur consigne — dépend de 04
- [Prompt 06 — Moteur électrique hybride](prompt-06.md) — Fait — non validé : tests non lancés, sur consigne — dépend de 05
- [Prompt 07 — Friction et thermique des freins](prompt-07.md) — Fait — non validé : tests non lancés, sur consigne — dépend de 03
- [Prompt 08 — Brancher commandes et sorties](prompt-08.md) — Fait — non validé : tests non lancés, sur consigne — dépend de 05, 06, 07
- [Prompt 09 — Bancs virtuels moteur, transmission et frein](prompt-09.md) — Fait — non validé : tests non lancés, sur consigne — dépend de 04, 07
- [Prompt 10 — Calibrer l’IndyCar](prompt-10.md) — Fait — non validé : aucune mesure ni essai lancés, sur consigne — dépend de 02, 08, 09 — essai en jeu
- [Prompt 11 — Calibrer les GT3 R, AMG GT3 et Cup](prompt-11.md) — Fait — non validé : aucune mesure ni essai lancés, sur consigne — dépend de 10 — essai en jeu
- [Prompt 12 — Revoir la physique du groupe motopropulseur](prompt-12.md) — Fait — non validé : revue faite, tests non lancés, sur consigne — dépend de 11
- [Prompt 13 — Finaliser le groupe motopropulseur](prompt-13.md) — Fait — non validé : revue faite, tests non lancés — dépend de 12
