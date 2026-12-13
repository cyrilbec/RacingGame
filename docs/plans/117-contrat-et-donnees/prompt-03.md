# Prompt 03 — Suivi de surface publique du contrat

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-surface.md](contrat-surface.md), [contrat-politique.md](contrat-politique.md).

- Préalable (phase 2) : `git merge origin/main` ; puis `git branch --no-merged main` et, pour chaque entrée de `git worktree list` autre que la sienne, `git -C <worktree> status --porcelain`. Si une branche non fusionnée (`git diff --name-only main...<branche>`) ou un worktree modifie `src/RacingGame.Host.Contract*` : `Bloqué (prérequis : phase 2, <branche ou worktree> modifie <fichiers>)`, aucun commit.
- Objectif et périmètre : `PublicApiAnalyzers` sur `RacingGame.Host.Contract` et `RacingGame.Host.Contract.Launcher`, fichiers `PublicAPI.*.txt` à l'état initial (tout dans `Shipped`), scénario « contrat : dépréciations », étape ajoutée au README de l'hôte. Aucun membre public modifié.
- Fichiers de départ : `src/ProjectGraph.props` (lignes `RacingGame.Host.Contract`, `RacingGame.Host.Contract.Launcher`, attribut `Packages`) ; `src/Directory.Build.targets` (contrôle `RG0001` des paquets) ; `src/RacingGame.Host.Contract/RacingGame.Host.Contract.csproj`, `src/RacingGame.Host.Contract.Launcher/RacingGame.Host.Contract.Launcher.csproj` ; `docs/ARCHITECTURE.md` (tableau des projets, section « Modules ») ; `src/RacingGame.Physics.Headless/Program.cs` (enregistrement `Run("…", Classe.Verify)`).
- Remplissage de `Shipped` : construire, puis reprendre les signatures des messages `RS0016` (ou le correctif « ajouter à l'API publique » en ligne de commande s'il existe) ; vérifier qu'un second build est sans diagnostic.
- Garde-fous : `RG1005` (contrat sans logique) et `RS0030` restent actifs ; le scénario « garde-fous » doit passer ; si un garde-fou refuse le paquet, `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=contrat : dépréciations|architecture|garde-fous|frontière : surface`.
- Critère de sortie : build sans avertissement, scénarios verts ; Acquis : version du paquet, nombre de lignes `Shipped` par projet.
