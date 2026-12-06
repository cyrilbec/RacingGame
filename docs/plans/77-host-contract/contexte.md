# Chantier « host-contract » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Règle de l'utilisateur, gravée : Godot et Unreal passent par la même interface, et l'entorse doit être **impossible à compiler**, pas seulement testée. Aujourd'hui `RacingGame.Client.Godot` et `RacingGame.Host.Native` référencent `RacingGame.Host`, donc, par transitivité, Physics, Session, Frontend, Controls, ForceFeedback, Audio : seuls des scénarios (jetons, listes tolérées `ReadElsewhere` et `ZeroAllowed`) empêchent de les utiliser. Les plans 73, 75 et 76 vident ces listes et prouvent qu'un moteur neuf suffit ; ce plan rend la violation non compilable.

## Architecture décidée par l'utilisateur

1. `RacingGame.Host.Contract` : données (`FrameView`, sous-vues, `SessionInfo`, événements, commandes) et interfaces (lecture des vues, envoi des commandes, réglages, options, menus, profils, rejeu, cycle de session). Aucune logique, aucune référence à Host, Physics, Session, Frontend, Controls, ForceFeedback, Audio.
2. `RacingGame.Host` implémente ces interfaces.
3. Le client Godot ne référence que le contrat ; une racine de composition (petit projet) référence l'hôte et le contrat et remet l'implémentation au client.
4. Unreal : `RacingGame.Host.Native` (exports `rg_*`) devient un adaptateur minimal qui ne référence que le contrat ; une racine de composition NativeAOT (hôte + adaptateur + contrat) produit la DLL.
5. Un scénario échoue si un client ou l'adaptateur référence autre chose que le contrat (csproj, fermeture transitoire, `using`) ; plus d'exception `ReadElsewhere` ou `ZeroAllowed` sans plan nommé.

## Fiche de cadrage

- Symptôme : la frontière client est une convention vérifiée par des scénarios ; un client peut compiler contre `Physics` ou `Session` tant qu'un jeton échappe aux regex. Mesuré : le client Godot référence 142 des 244 types publics de `RacingGame.Host`, dont une vingtaine de classes de logique (dynamiques de présentation, `SceneRules`, `HostSettings` statique) ; l'adaptateur natif en référence 37.
- Réussi si : les csproj du client Godot, du client factice et de l'adaptateur natif ne référencent que le contrat, y compris par fermeture ; le contrat ne référence que la BCL et ne contient que données et interfaces ; chaque interface a une seule implémentation dans l'hôte ; ABI C, `FrameView` et empreintes inchangés ; 0 octet par `Tick`. Essai en jeu : Godot et Unreal comme avant.
- Priorité : impossibilité de compiler l'entorse, puis comportement identique, puis coût CPU, puis durée.
- Hors périmètre : launcher Avalonia (reste sur `Host`, gelé par un scénario), audio FMOD, volant, rendu, toute version d'API.

## Options étudiées

| Option | Verdict |
|---|---|
| Scénarios plus stricts sur `Host` (jetons, listes) | écartée : l'entorse reste compilable, c'est la situation actuelle |
| Contrat en fichiers liés (`Compile Include`) dans chaque client | écartée : ne borne pas la fermeture, duplique les types |
| Godot par la DLL native (P/Invoke `rg_*`) | écartée : abandonne les types C#, hors décision |
| Assemblage `RacingGame.Host.Contract` + racines de composition | retenue (décision de l'utilisateur) |

## Pré-mortem

- Le contrat devient un miroir de 244 types : l'inventaire classe chaque type (donnée, interface, reste dans l'hôte) ; une classe de logique appelée par Godot devient un service de présentation derrière une interface, ou une donnée publiée par la vue.
- Une fuite transitive (un champ de vue typé par un type de Physics) : scénario par réflexion sur les références compilées du contrat, et sur la fermeture des csproj.
- Identité de type sous Godot (contexte de chargement distinct pour le contrat et la racine de composition) : impossible à essayer sans Godot ; scénario par contexte de chargement collectible dans le harnais, puis « Essai final ».
- DLL native : les 31 exports doivent rester exportés depuis une bibliothèque référencée, et l'initialiseur de module de la racine doit s'exécuter ; prompt 14 le prouve par publication et fumée Python avant tout reste.
- Coût : appels d'interface une fois par image, jamais par élément ; 0 octet par `Tick` contre un client qui ne connaît que le contrat ; banc en fin de plan.
- Régression d'ABI par déplacement de type : « host : frameview » et « natif : en-tête » restent verts à chaque prompt.

## Faits établis (6 décembre 2026)

- Base : `campagne/clients-68-72` (HEAD 689d13da au moment de l'écriture). Plans 73 à 76 écrits sur des branches séparées, non intégrés.
- `RacingGame.Client.Godot.csproj` : `ProjectReference` vers Host seul ; `RacingGame.Host.Native.csproj` : Host seul (`PublishAot`, `NativeLib` Shared, `InternalsVisibleTo` Headless) ; `RacingGame.Launcher` : Host seul ; `RacingGame.Physics.Headless` référence tout.
- `GameHost.Tick(double, ref FrameView)` (`GameHost.Tick.cs` ~70) ; `HostBuffers`, `HostCommands`, `HostEvents` sont des classes scellées de l'hôte ; `GameHost.Create(HostOptions)` est appelé par `RacingGameRoot` (~110) et `NativeHost.Create` (~45) : les deux composent.
- `HostBuffers.DescribeFfbStatus` référence `RacingGame.Controls` et `RacingGame.ForceFeedback` ; `FrameView.cs` importe `RacingGame.Physics.Contracts` : fuites à mesurer au prompt 01.
- `tools/native/publish-host.ps1` publie `src/RacingGame.Host.Native` vers `artifacts/native/bin/RacingGame.Host.Native.dll` et contrôle 31 exports ; Unreal et plan 76 consomment ce nom et ce chemin.
- `ArchitectureScenarios.Graph` (~15) liste les références autorisées par projet ; « frontière : références du client » compare le csproj Godot à `ExpectedReferences`.

## Décisions

- Espaces de noms inchangés (`RacingGame.Host`, `RacingGame.Host.Presentation`) pour les types déplacés : aucun `using` à toucher dans les clients, jetons interdits inchangés.
- `HostBuffers`, `HostCommands`, `HostEvents` : l'état reste dans l'hôte ; le contrat porte `IHostBuffers`, `IHostCommands`, `IHostEvents` et les structures de données (`SkidPointView`, `HostFfbPoint`, `HostEvent`).
- Création : le client reçoit un `IHostFactory` (remis par la racine de composition), ouvre `IHostServices` (réglages, catalogues, rejeu, dossier utilisateur, services de présentation), puis `CreateSession`. Plus de statique de l'hôte appelée par un client.
- Mécanisme de remise à Godot : le projet de jeu Godot est l'assembly chargé par le moteur et ne peut référencer l'hôte ; il charge `RacingGame.Composition.dll` par nom au démarrage, dans le même contexte de chargement que le contrat, et y cherche l'implémentation de `IHostFactory`. Alternative écartée : faire du projet Godot la racine (il référencerait l'hôte). Le chargeur est du câblage du client (une quinzaine de lignes), pas une règle.
- Adaptateur natif : exports `rg_*` et blocs de marshalling dans `RacingGame.Host.Native` (contrat seul) ; `RacingGame.Composition.Native` (hôte + adaptateur + contrat) installe la fabrique par un initialiseur de module ; la DLL garde son nom et son chemin (copie renommée par `publish-host.ps1`). Aucun export nouveau.
- Exceptions : une entrée de `ReadElsewhere` ou `ZeroAllowed` doit commencer par `[plan NN-slug]` d'un plan existant ; sinon le scénario échoue.
- Le launcher est un client de plus mais reste hors périmètre (question ouverte Q1) ; un scénario fige sa référence à `Host`.

## Questions ouvertes (pour l'utilisateur, aucune bloquante)

- Q1 : faire passer le launcher par le contrat (réglages, profils, lien) dans un plan suivant ?
- Q2 : si le chargement par nom échoue sous Godot à l'essai final, autre mécanisme à choisir (`[ModuleInitializer]` ou bibliothèque native).
- Q3 : si un déplacement de type change une disposition de `FrameView` ou de `rg_frame_view.h`, décision avant tout ; aucune version d'API n'est réservée ici (v14 à v16 prises, v17 attendue par le plan 76).

## Ordre dans la campagne

Après les plans 71, 73, 74, 75 et 76 (ils modifient le code client et l'hôte que ce plan rebranche) ; le plan 72 reste le dernier et contrôle aussi le contrat. Voir l'index du plan 77 pour les ajustements demandés aux index des plans 72 à 76.
