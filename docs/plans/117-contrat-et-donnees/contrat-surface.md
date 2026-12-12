# Contrat — suivi de surface publique

Lu par le prompt 03.

- Paquet : `Microsoft.CodeAnalysis.PublicApiAnalyzers` (dernière version stable compatible avec `Microsoft.CodeAnalysis.BannedApiAnalyzers` 4.14.0 déjà utilisé, même famille de versions), `PrivateAssets="all"`, ajouté aux projets `RacingGame.Host.Contract` et `RacingGame.Host.Contract.Launcher`. Déclaration : attribut `Packages` de ces deux lignes dans `src/ProjectGraph.props` et tableau des projets de `docs/ARCHITECTURE.md` (règle « Dépendances » : même changement).
- Fichiers par projet : `PublicAPI.Shipped.txt` (état initial complet, première ligne `#nullable enable`), `PublicAPI.Unshipped.txt` (`#nullable enable` seul), `PublicAPI.Deprecated.txt` (vide au départ ; format d'une ligne : `<signature telle qu'elle figure dans Shipped>;plan NNN`), tous en `AdditionalFiles`.
- Diagnostics `RS0016`, `RS0017`, `RS0026`, `RS0027`, `RS0036`, `RS0037` en erreur (déjà le cas via `TreatWarningsAsErrors`) ; aucune suppression.
- Scénario « contrat : dépréciations » (`src/RacingGame.Physics.Headless/ContratDeprecationsScenarios.cs`, `Verify()`, enregistré dans `Program.cs`) :
  1. Pour chaque membre public des deux assemblages portant `[Obsolete]` : message conforme à `^Retiré par le plan \d{3}$`, et une ligne de `PublicAPI.Deprecated.txt` le cite avec le même numéro.
  2. Chaque ligne `*REMOVED*<signature>` de `PublicAPI.Unshipped.txt` a sa signature dans `PublicAPI.Deprecated.txt`.
  3. Chaque ligne de `PublicAPI.Deprecated.txt` cite une signature présente dans `Shipped` ou dans un `*REMOVED*`.
  4. Cas négatif en mémoire : un `*REMOVED*` fictif sans dépréciation fait échouer la fonction de contrôle (appelée sur des chaînes, pas sur les fichiers).
- README de l'hôte, « Ajouter un champ à FrameView » : étape « ajouter la ligne signalée par `RS0016` à `PublicAPI.Unshipped.txt` (correctif de l'IDE ou copie du message) ».
