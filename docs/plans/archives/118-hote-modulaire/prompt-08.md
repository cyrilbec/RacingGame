# Prompt 08 — Registre et verrous

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-registre.md](contrat-registre.md), [contrat-interface.md](contrat-interface.md), [contrat-ecrivains.md](contrat-ecrivains.md).

- Objectif et périmètre : remplir `Registry` de chaque entrée (données, lecture Godot ou dérogation, scénario, doc) ; scénario « fonctionnalités complètes » ; verrou « architecture : partiels de GameHost » ; section « Ajouter une fonctionnalité à l'hôte » dans `src/RacingGame.Host/README.md` (une entrée dans `HostFeatures.All`, aucun partiel ni champ de `GameHost`, `Writes`, `Registry`, budget) et règle correspondante dans `docs/ARCHITECTURE.md`, « Règles », « Frontière client » (puce « écrivain unique » et « hôte modulaire », vérifiées par les scénarios nommés).
- Fichiers de départ : `src/RacingGame.Host/Features/HostFeatures.cs`, `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`Verify`), `ClientRegistry.cs` (`NotRead`, dérogations existantes), `FrontiereCouvertureScenarios.cs`, `src/RacingGame.Physics.Headless/Program.cs`.
- Contraintes : aucune valeur « à compléter » restante ; les scénarios des prompts précédents intouchables.
- Scénarios d'itération : `RG_ONLY=fonctionnalités complètes|architecture|frontière`.
- Critère de sortie : scénarios verts ; Acquis : nombre d'entrées, dérogations Godot (module → raison), liste fermée des partiels.
