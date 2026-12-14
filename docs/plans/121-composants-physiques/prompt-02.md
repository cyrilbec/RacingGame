# Prompt 02 — Analyseurs : composants par domaine

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-composants.md](contrat-composants.md).

- Objectif : les analyseurs reconnaissent `RacingGame.Physics.Components.*` et refusent un composant qui lit un autre domaine ; aucun fichier de `Components/` n'existe encore, les espaces actuels restent contrôlés.
- Fichiers de départ : `src/RacingGame.Analyzers/PhysicsDirectionAnalyzer.cs` (`IsSolver`, `IsComponent`, `Visit`, `MinimumComponents`), `src/RacingGame.Analyzers/SourceTextAnalyzer.cs` (`GearboxLine`), `src/RacingGame.Physics.Headless/GardeFousScenarios.Physique.cs` (`PhysiqueCases`), `src/RacingGame.Physics.Headless/GardeFousScenarios.Analyseur.cs` (cas « GearboxKind dans le pas »). Le sous-agent ne cherche rien d'autre.
- Section « Analyseurs » du contrat : `IsComponentNamespace`, RG2003 et RG2004 étendus, `IsComponent` étendu, nouveau cas RG2005 inter-domaines, RG2007 (`Components/` accepté en plus de `Simulation/`). `MinimumComponents` reste à sa valeur actuelle (5) ici.
- Écrire les cinq cas fautifs de la section (ils échouent sans les nouvelles règles, passent avec) : le dépôt n'ayant pas encore de fichier sous `Components/`, chaque cas crée les siens dans l'arbre temporaire. Les cas existants ne sont pas modifiés. Ne modifier aucun fichier de `src/RacingGame.Physics/`.
- Scénarios d'itération : `RG_ONLY="solveur appelle une classe de présentation|présentation atteint le solveur|composant référence VehicleSimulator|composants|GearboxKind dans le pas"` ; build de `src/RacingGame.Physics` sans nouveau diagnostic RG20xx : `dotnet build src/RacingGame.Physics -c Release`.
- Critère de sortie : les cinq nouveaux cas et les cas existants passent ; un cas fautif volontaire sans la règle correspondante échoue (vérifier un, puis le rétablir) ; compte rendu avec les règles ajoutées par diagnostic.
