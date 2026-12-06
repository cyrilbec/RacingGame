# Prompt 11 — Complément de contrat natif (API v17)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-complement.md](contrat-complement.md).

- Version : v17 est prise par ce prompt ; le plan 76 passera à v18. `FrameView.CurrentVersion` 13, `RG_API_VERSION` 17, 33 exports. Ajouts additifs seulement, comme dans le contrat.
- Ordre : (1) champs, export et miroirs C# présents mais non remplis (rien ne casse, en-tête régénéré par `--write-native-header`) ; (2) scénarios, qui échouent sur comparaison de valeur ; (3) remplissage jusqu'au vert.
- Scénarios : `src/RacingGame.Physics.Headless/FrontiereContratNatifScenarios.cs`, enregistrés après « natif : champs au sol » dans `Program.cs` (~425). « natif : télémétrie FFB complète » (champs au bit près contre `HostFfbPoint`, écarts de `age_seconds` égaux aux écarts d'horodatage, `sizeof` 56) ; « natif : géométrie des pneus » (`enabled` à 0 sans appel puis à 1 après `rg_host_set_tire_geometry`, `rim_radius_meters` égal à la valeur donnée, arguments invalides refusés) ; « natif : longueur du porte-clés » (égale à `SessionInfo.Keychain.LengthMeters`, nulle sans peluche). Aucune valeur dépendant de l'horloge. Fichier intouchable après son écriture ; valeur attendue fausse : `Bloqué (échec : …)`.
- Godot : `VehicleTireDeformation.cs` ~296 lit `RimRadiusMeters` ; `Keychain.LengthMeters` : exception transitoire selon le contrat.
- Versions à mettre à jour : `GameHostScenarios.cs` ~94 et `SimulationFaultScenarios.cs` ~133 (13), `NativeHostScenarios.Api2.cs` ~589 (17) et liste des exports ~304, `Tests/RoadApiTest.cpp` ~12 (17, exécuté au prompt 12). Documentation : `src/RacingGame.Host/README.md` (~97 : FrameView 13, API 17, 33 exports), `docs/portage-moteur.md` (~195 et section FFB), `rg_host.h`.
- Scénarios d'itération : `RG_ONLY=natif :|frontière|architecture|client factice|adversaires` ; `dotnet build` du client Godot, sans le lancer.
- Critère de sortie : tous verts, 0 octet par `Tick`. Banc au prompt 10. Pas d'essai en jeu.
