# Prompt 05 — Interrupteurs d'effets : hôte et API native

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-effets.md](contrat-effets.md).

- Objectif : énumération, 22 options, stockage, `HostSettings.RenderEffects`, export natif. Aucun client modifié.
- Fichiers de départ : `Host/Options/OptionCatalog.Render.cs`, `Host/RenderSettingsFile.cs`, `Host/HostSettings.cs` (section « Rendu » ~l.150), `RacingGame.Host.Native/include/rg_host.h` (`RG_API_VERSION` l.15, `rg_host_render_quality` ~l.364), `Exports.cs` (~l.230), `Physics.Headless/OptionsScenarios.cs` (~l.323), `NativeHostScenarios.Api2.cs` (~l.505-600).
- Scénarios : étendre « options : catalogue » et « options : écriture » (défauts tous actifs, coupure d'un bit relue, bit inconnu conservé) et le contrôle natif du nouveau symbole.
- Vérifier que le launcher affiche un Toggle du groupe `render` sans code dédié.
- Scénarios d'itération : `RG_ONLY=options :|natif :|frontière|architecture`.
- Critère de sortie : verts.
