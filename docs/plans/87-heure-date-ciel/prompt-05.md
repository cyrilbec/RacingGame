# Prompt 05 — Options « Heure » du launcher

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-options-heure.md](contrat-options-heure.md).

- Objectif : réglage `HostSettings.Time`, entrées `time.*` du catalogue, nouveaux genres `Date` et `Time`, calendrier et sélecteur d'heure dans le launcher.
- Fichiers de départ : `src/RacingGame.Host.Contract.Launcher/OptionTypes.cs` (l.3, `OptionKind`) ; `src/RacingGame.Host/Options/OptionCatalog.Weather.cs` (modèle d'entrées, l.31-39) ; `src/RacingGame.Host/Options/OptionEntry.cs` ; `src/RacingGame.Host/HostSettings.cs` et `HostSettings.Catalogs.cs` ; `src/RacingGame.Launcher/OptionReader.cs` (l.87-112).
- Texte d'unité de `time.local` : `SiteClock.Zone` et `SiteClock.LocalToUtc` (prompt 03), site lu par `SiteData.Load` pour le circuit du réglage de séance. Si `OptionEntry` n'a qu'une unité figée, ajouter une surcharge à fonction (sans changer les entrées existantes).
- Scénarios : contrôles existants du catalogue et des réglages (`RG_ONLY=catalogue|réglages` ; si aucun ne correspond, `./tools/rg-only-from-diff.ps1`). Ajouter un cas : aller-retour de persistance de `TimeSettings`, dans le fichier de scénarios des réglages existant.
- Critère de sortie : scénarios verts ; launcher compilé (`dotnet build src/RacingGame.Launcher -c Release`) ; à l'essai, le groupe « Heure » montre le calendrier et l'heure.
