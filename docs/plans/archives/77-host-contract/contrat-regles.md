# Contrat — règles du contrat d'hôte

Lu par tous les prompts. Un prompt peut ajouter une règle par décision écrite, jamais en retirer ou en affaiblir une.

## L'assemblage `RacingGame.Host.Contract`

- Dossier `src/RacingGame.Host.Contract/`, `RacingGame.Host.Contract.csproj` : aucune `ProjectReference`, aucun `PackageReference`, aucune `Reference`, aucun `Import` ; seule la BCL (`System.*`) apparaît dans ses références compilées.
- Autorisé : `struct`, `enum`, `record struct` de données (champs et propriétés publics, `StructLayout` et `InlineArray` inchangés), interfaces, délégués sans état, constantes. Interdit : classe avec état ou logique, statique mutable, LINQ, collections dynamiques, E/S, horloge, `Environment`, `Process`, réflexion.
- Méthodes tolérées dans un type de données : accesseurs, constructeurs, et la liste « conversions de représentation sans règle » du [contrat-inventaire.md](contrat-inventaire.md) (par exemple `Utf8Text64.From` et `Text`). Tout ajout à cette liste est une décision écrite au compte rendu.
- Espaces de noms inchangés : `RacingGame.Host`, `RacingGame.Host.Presentation`. Aucun jeton `RacingGame.Physics|Session|Frontend|Controls|ForceFeedback|Audio|AI` dans le contrat, commentaires compris.
- Déplacement par `git mv` sans changement de comportement : mêmes champs, mêmes tailles, mêmes décalages ; `FrameView.CurrentVersion` et `RG_API_VERSION` inchangés. Un déplacement qui change une disposition : `Bloqué (décision : disposition <type>)`, aucune version réservée.

## Interfaces

- Une interface par rôle, implémentée une seule fois par une classe `sealed` de `RacingGame.Host` ; aucune implémentation hors de l'hôte, hors doublures de vérification du harnais.
- Appels directs : pas de `Func`, d'événement C#, d'`async`, d'`IEnumerable`, de LINQ. Vues passées par `ref`, `in` ou `ReadOnlySpan<T>`. Un appel d'interface par image au plus pour un rôle ; jamais un appel par roue, goutte ou point (passer un `Span`). Chargement de scène : appel par lot.
- 0 octet alloué par `Tick` et par lecture de vue (preuve : « contrat d'hôte : 0 octet par Tick », prompt 13).
- Un client ne construit aucun type de `RacingGame.Host` ; il reçoit un `IHostFactory`.

## Références autorisées (fermeture transitoire comprise)

| Projet | Références de projet |
|---|---|
| `RacingGame.Host.Contract` | aucune |
| `RacingGame.Client.Godot` | Contract |
| `RacingGame.Client.Probe` (client factice du harnais) | Contract |
| `RacingGame.Host.Native` (adaptateur) | Contract |
| `RacingGame.Composition` (racine Godot) | Contract, Host |
| `RacingGame.Composition.Native` (racine NativeAOT) | Contract, Host, Host.Native |
| `RacingGame.Host` | Contract et projets actuels du cœur |
| `RacingGame.Launcher` | Host.Contract seul (interfaces `ILauncherServices`, `ILauncherUserData`, `IHostControls`, `ILauncherSession` ; `Composition` chargée par nom, tâche MSBuild vue par `Graph`) |
| `RacingGame.Physics.Headless` | tous |

Dans le csproj d'un client, du client factice ou de l'adaptateur, sont interdits : `Compile Include` ou `Link` hors du dossier du projet, `Reference`, `HintPath`, `Import` hors de `Directory.Build.props`, `InternalsVisibleTo` depuis Contract ou Host vers eux. `Directory.Build.props` n'ajoute aucune référence.

## Exceptions

`FrontiereClientScenarios.ReadElsewhere` et `ZeroAllowed` sont vides ; toute entrée commence par `[plan NN-slug]` d'un plan existant de `docs/plans/` (non archivé), sinon le scénario échoue.

## Scénarios (libellés exacts, dans `ContratHoteScenarios.cs`)

- « contrat d'hôte : assemblage de données » : csproj du contrat vide de références ; références compilées = BCL ; types publics et internes = données, interfaces, constantes ; méthodes hors liste tolérée = échec.
- « contrat d'hôte : références des clients » : fermeture des `ProjectReference` de chaque ligne du tableau ci-dessus égale à son attendu ; interdits du csproj.
- « contrat d'hôte : jetons interdits » : aucun jeton interdit dans les sources de Contract, du client Godot, du client factice et de l'adaptateur.
- « contrat d'hôte : interfaces implémentées » : chaque interface du contrat a une et une seule implémentation, dans `RacingGame.Host`, `sealed`.
- « contrat d'hôte : aucune exception sans plan » : tables vides ou entrées `[plan NN-slug]` valides.
- Ajouts ultérieurs : « composition » (prompt 09), « 0 octet par Tick » (prompt 13), « adaptateur natif » (prompt 14).
- Déterminisme : analyse de fichiers et de réflexion seulement, aucune horloge ni durée.
