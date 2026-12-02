# Prompt 07 — Travailleurs des adversaires

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-travailleurs.md](contrat-travailleurs.md), [contrat-mesure.md](contrat-mesure.md).

- Préalable : si « Acquis » du prompt 04 porte `Décision : cible atteinte`, ne rien modifier ; rendre `Fait — sans objet`.
- Objectif et périmètre : faire tourner en parallèle les grappes du prompt 06 (`Session/OpponentWorkers.cs`) et brancher le défaut de composition. Amender `docs/ARCHITECTURE.md` (deux points du contrat). Créer la variante `charge sur circuit` du contrat de mesure.
- Fichiers de départ :
  - `src/RacingGame.Session/PhysicsSession.cs` (`AdvanceOpponents`, `AdvanceBatch`, `Dispose`) ;
  - `src/RacingGame.Session/RealtimePhysicsLoop.cs` (priorité et affinité du thread de simulation) ;
  - `src/RacingGame.Session/Hosting/SessionComposer.cs` (~l.45-70) ;
  - `src/RacingGame.Host/GameHost.Compose.cs` (~l.160-175) ;
  - `docs/ARCHITECTURE.md` (« Threads » des règles ~l.57-59, tableau ~l.84-89) ;
  - `src/RacingGame.Physics.Headless/AdversairesScenarios.cs` (`AiGrid` ~l.198) pour la variante circuit.
  - Le sous-agent ne cherche rien d'autre.
- Contraintes :
  - aucun verrou ;
  - 0 octet par lot ;
  - pas de `Task` ni de `Parallel.For` (allocations, pool partagé) : threads dédiés ;
  - les travailleurs ne touchent ni au joueur ni à la publication ;
  - avec `workers == 0`, le code d'avant ce prompt s'exécute tel quel.
- Scénarios intouchables : ne pas modifier `ParallelismeScenarios.cs`, `AdversairesScenarios.cs` (sauf ajout de la variante circuit), `PasLegerScenarios.cs`, `fingerprints/` ni leurs seuils. Un seuil faux donne `Bloqué (échec : …)`.
- Robustesse : lancer `RG_ONLY=adversaires parallèles` cinq fois de suite. Un seul écart veut dire qu'il y a une course : la trouver, ne jamais réessayer jusqu'au succès.
- Scénarios d'itération : `RG_ONLY=adversaires parallèles|grappes|adversaires|charge|frontière : adversaires|hôte : adversaires` ; fin de prompt : headless complet.
- Mesure : trois lancements isolés de `charge à 31` et de `charge sur circuit` ; médianes.
- Acquis proposés :
  - `CHARGE 1000/2000 Hz` et `CIRCUIT réparti/peloton` en % ;
  - `ParallelOpponentSteps` / `SerialOpponentSteps` du peloton ;
  - nombre de travailleurs par défaut sur la machine.
- Critère de sortie : tous les scénarios réussis, cinq passes sans écart ; `CHARGE 2000 Hz` < 50 %. Sinon, rendre `Fait` avec l'écart chiffré, sans optimiser au-delà du contrat.
