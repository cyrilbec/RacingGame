# Prompt 05 — Dégâts complets des adversaires

Modèle : Sonnet, thinking medium

- Objectif : les adversaires subissent le mode de dégâts de la session (`Full` comme le joueur), impacts de châssis compris ; publication inchangée (`OpponentState` crush/casse). Pratique sans contact : résultats identiques au bit près.
- Fichiers de départ : `src/RacingGame.Session/Hosting/SessionComposer.cs` (~71-75, `DamageMode.VisualOnly` forcé), `src/RacingGame.Session/PhysicsSession.cs` (`ChassisImpactDetector` ~395-401, `AddOpponent`), `src/RacingGame.Session/OpponentWorkers.cs` (`StepOpponent` ~168). Un détecteur par adversaire, alloué dans `AddOpponent`, appelé dans `StepOpponent` (thread de son travailleur, aucun état partagé).
- Scénarios (`src/RacingGame.Physics.Headless/AdversairesScenarios.cs`) :
  - « adversaires : dégâts complets » : un adversaire lancé contre un mur à 30 m/s, mode `Full` : sa dynamique change (aéro ou direction endommagées, même mesure que le scénario équivalent du joueur, `grep -n "Full" src/RacingGame.Physics.Headless/*Degats*`), alors qu'en `VisualOnly` elle ne change pas.
  - « adversaires : solo identique », « adversaires : indépendants » restent verts sans changement de seuil.
- Ne pas modifier les seuils des scénarios existants ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=adversaires|dégâts|collisions`.
- Critère de sortie : scénarios verts ; banc `adversaires : coût` sans `FAIL` (`AVERT` signalé).
