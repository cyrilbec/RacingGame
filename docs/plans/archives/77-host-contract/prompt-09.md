# Prompt 09 — Racine de composition et chargement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : créer `src/RacingGame.Composition/RacingGame.Composition.csproj` (bibliothèque net10, références Contract et Host, `EnableDynamicLoading` vrai, sortie à côté du client Godot) avec une classe publique `sealed` `HostComposer : IHostFactory` qui délègue à `HostFactory` du prompt 07. L'ajouter à `RacingGame.sln`, au `Graph` d'`ArchitectureScenarios.cs` (Contract, Host) et aux tableaux de `ContratHoteScenarios.cs`.
- Chargeur côté client (écrit au prompt 10, spécifié ici) : charge `RacingGame.Composition.dll` par nom, depuis le dossier de l'assembly du client, dans `AssemblyLoadContext.GetLoadContext(typeof(IHostFactory).Assembly)` (même contexte que le contrat, donc même identité de type), cherche l'unique type implémentant `IHostFactory`, l'instancie. Écrire ici sa copie testable dans le harnais (`ContratHoteScenarios.Composition.cs`), pas dans le client.
- Scénario « contrat d'hôte : composition » : dans un `AssemblyLoadContext` collectible créé par le harnais, charger le contrat puis la racine comme ci-dessus ; vérifier `factory is IHostFactory`, ouvrir `IHostServices`, créer une session Imola de 1 s virtuelle (`HostConditions` par défaut), lire une image par `ref FrameView`, détruire ; décharger le contexte. Échec si le type de la fabrique n'est pas celui du contrat chargé.
- Le projet Godot ne référence pas la racine (elle est chargée par nom) ; `tools/godot` et l'export copient `RacingGame.Composition.dll` et ses dépendances à côté de l'assembly du jeu : lire `RacingGame.Client.Godot.csproj` et `tools/verify.ps1`, noter ce qui manque (l'ajout du paquet de sortie se fait au prompt 13).
- Fichiers de départ : `src/RacingGame.Host/HostFactory` (prompt 07), `src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj`, `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (~15), `ProbeClient.cs`.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte : composition|contrat d'hôte : références|architecture`. Aucun scénario existant modifié, hors le `Graph` autorisé.
- Critère de sortie : « composition » PASS ; build Host, Composition, Headless vert ; commit.
