# Prompt 05 — Fonctionnalités éteintes non composées

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ecrivains.md](contrat-ecrivains.md), [contrat-interface.md](contrat-interface.md), [contrat-reference.md](contrat-reference.md).

- Objectif et périmètre : chaque `Create` rend `null` dans les cas « éteint » du tableau du contrat ; bloc laissé à la valeur indiquée ; `HostOptions.SkidMarks` (vrai par défaut) qui conditionne `ConfigureSkidMarks` ; audio et dégâts sautés quand éteints ; scénario « fonctionnalités : désactivées ».
- Fichiers de départ : `src/RacingGame.Host/Features/HostFeatures.cs`, `GameHost.Compose.cs` (`Start` : `ConfigureSkidMarks`, audio), `GameHost.Tick.cs` (`UpdateAudio`, `DrainSkidMarks`, `CopyRubber`, `_damageMaxCrush`), `src/RacingGame.Host/HostOptions.cs` (grep), `src/RacingGame.Physics.Headless/FrontiereClientSessions.cs` (`Options`, `Drive`).
- Contraintes : référence intouchable (elle a tout allumé : elle doit rester identique) ; scénario `FonctionnalitesDesactiveesScenarios.cs` intouchable une fois écrit ; aucun changement de `Host.Contract` ; option `SkidMarks` non exposée au client.
- Scénarios d'itération : `RG_ONLY=fonctionnalités : désactivées|hôte : vue rejouée identique|ContratHote|oiseaux|frontière`.
- Critère de sortie : scénarios verts ; Acquis : modules éteignables (nom → condition), valeur par défaut de chaque bloc éteint.
