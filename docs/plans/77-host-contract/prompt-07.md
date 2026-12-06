# Prompt 07 — Interfaces, lot C : réglages, catalogues, contenu, fabrique

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : ajouter `IHostSettings`, `IHostCatalog`, `IContentSource`, `IHostFactory` et `IHostServices` (squelette : `CreateSession` et les propriétés des lots déjà faits ; les propriétés `Replays`, `UserData`, `Presentation` s'ajoutent au prompt 08). Les statiques de `HostSettings` appelées par Godot (`Stages`, `Vehicles`, `StageVisual`, `ReadDashboardLights`, `WeatherScales`, `DefaultSimulation`, `DefaultWeather`, `Open`) deviennent des méthodes d'instance de ces interfaces ; les statiques restent pour l'hôte et l'adaptateur jusqu'au prompt 14.
- `HostContent` (classe abstraite que `GodotContentStore` étend) devient `IContentSource` dans le contrat ; `HostContent` et `DirectoryHostContent` restent dans l'hôte, la première implémentant la seconde interface. Les options passées au client (`OptionCatalog`) restent derrière `IHostSettings` : un `OptionDescriptor` (donnée) par entrée, `Set` et `Get` par identifiant.
- Implémentation : `HostServices : IHostServices` (nouveau, `sealed`, dans l'hôte, mince : délègue aux classes existantes) et `HostFactory : IHostFactory` (traduit `HostLaunch` en `HostOptions` par `HostOptionsMapping` du prompt 04, appelle `GameHost.Create` et `Compose`). Une fabrique par processus ; aucune lecture de fichier hors de ce que l'hôte lit déjà.
- Appels de chargement et de menu : un appel par catalogue, jamais par élément ; la liste revient en `IReadOnlyList<T>` ou `ReadOnlySpan<T>` copiée une fois.
- Fichiers de départ : `src/RacingGame.Host/HostSettings.cs`, `HostSettings.Catalogs.cs`, `HostContent.cs`, `HostOptions.cs`, `GameHost.Options.cs`, `GameHost.Compose.cs`, `Options/OptionCatalog.cs`.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte : interfaces|options|réglages|frontière : surface|frontière : chargement|natif :|architecture`. Aucun scénario ni seuil modifié.
- Critère de sortie : « interfaces » ne signale plus que le lot 08 ; vérifications de réglages vertes ; commit.
