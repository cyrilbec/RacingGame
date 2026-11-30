# Prompt 09 — Dégâts, essuie-glaces, feux

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-frameview.md](contrat-frameview.md), [contrat-chargement.md](contrat-chargement.md).

- Objectif et périmètre : remplir `Wipers` et compléter `Damage` ; `VehicleDamageVisualizer`, `VehicleWiper` et les feux ne lisent plus `VehiclePresentation`.
  - Tests d'abord : « frontière : équivalence dégâts et essuie-glaces » : `Wipers` égale `VehiclePresentation.Wipers` lame par lame ; `Damage.ZoneWeight01[z]` (champ ajouté à `DamageView`, `[InlineArray(10)] float`, inscrit au contrat) égale `CrushMeters[z] / maxCrushMeters` de la zone ; `SplitterDetached` et `WingDetached` inchangés.
  - L'hôte calcule les poids avec les bornes de `DamageSpecs` ; le client reçoit les noms de zones dans `SessionInfo.Vehicle.Visual` (déjà prévus au prompt 04) et ne calcule plus rien.
  - Migrer `VehicleDamageVisualizer.cs` (~46-57), `VehicleWiper.cs` (~117-129 ; le cockpit lit aujourd'hui `system.Presentation()`, ligne `VehicleView.Cockpit.cs` ~103 : l'hôte publie le même contenu dans `Wipers`), `WindscreenRain.cs` si besoin d'orientation seulement (déjà via `Body`).
  - Les feux (`BrakeLightOn`, `BackfireActive`) sont déjà publiés au prompt 06 ; vérifier qu'aucun autre accès à `VehiclePresentation` ne reste dans `Vehicle/`.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleDamageVisualizer.cs`, `VehicleWiper.cs`, `VehicleView.Cockpit.cs` (~103), `src/RacingGame.Host/FrameView.Damage.cs`, `FrameViewBuilder.cs`.
- Cliquet : retirer les lignes des fichiers migrés ; à la fin de ce prompt, plus aucun fichier de `Vehicle/` ne doit lire `VehiclePresentation` (grep).
- Scénarios d'itération : `RG_ONLY=frontière|host|dégâts` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, empreinte inchangée.
