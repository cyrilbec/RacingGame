# Prompt 09 — Option « Oiseaux » du launcher

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md).

- Objectif : `HostBirdDensity` et `WildlifeSettingsView` (`Host.Contract.Launcher/HostSettingsViews.cs`), `HostSettings.Wildlife` (persisté, défaut `Normal`), `OptionCatalog.Wildlife.cs` avec l'`OptionEntry` `wildlife.birds` (section « Option »), appel de son `Build…` dans `OptionCatalog.cs`, champ de `SessionRequest` écrit par `BuildRequest` ; le launcher l'affiche par son catalogue, sans règle propre.
- Fichiers de départ : `Host/Options/OptionCatalog.Weather.cs` (modèle complet, `BuildWeather` ~29), `Host/Options/OptionCatalog.cs` (appels ~35-43, `SaveRequest` ~130, `BuildRequest` ~143), `Host/HostSettings.cs` (`Weather` ~52, `SetWeather` ~55), `Host.Contract.Launcher/HostSettingsViews.cs` (~16), `Host/Session/SessionRequest.cs`.
- Le plan 82 (réglages graphiques) ajoutera `OptionCatalog.Render.cs` : ne pas y toucher, ne rien mettre sous `render.`.
- Scénario : dans le fichier des scénarios d'options le plus proche, « options : oiseaux » (défaut, persistance, trois choix, requête).
- Contrôles : `RG_ONLY=options|frontière|architecture`.
- Critère de sortie : verts.
