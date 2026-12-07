# Prompt 05 — Extras des adversaires

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 05).

- Objectif : `OpponentVehicleView` applique `view.OpponentExtras[i]` (`Spray`, `Front`, `Top`, `Wet`, `Dust`, et `ZoneWeights`, `DetachedMask` si le plan 71 les a publiés) avec les composants de surface et de dégâts du véhicule du joueur, au même indice que `view.Opponents[i]` ; les entrées `OpponentExtras.*` disparaissent des tables.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/OpponentVehicleView.cs` (~107-134), composant de surface du joueur (`Vehicle/VehicleSurface*.cs` : même chemin d'application que le joueur), `src/RacingGame.Host/FrameView.Parity.cs` (`OpponentExtraView`). Le plan 71 (prompt 09) a pu déjà brancher Godot : dans ce cas, retirer seulement les entrées devenues périmées et le dire au compte rendu.
- Pas de nouvel effet de rendu : si Godot n'a pas le composant correspondant, `Bloqué (décision : <champ>)` (grille du contrat).
- Ne pas modifier `FrontiereVueCommuneScenarios.cs`, « frontière : adversaires » ni leurs seuils ; retirer seulement les entrées du lot de `FrontiereClientScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=frontière : adversaires|champs consommés|client factice|architecture` ; build du client Godot. A et B restent rouges pour les autres lots.
- Critère de sortie : `OpponentExtras.*` absent de la liste de A ; build et scénarios verts, 0 octet par `Tick`. Essai en jeu à lister : Godot, trois adversaires sous la pluie (saleté, mouillé), après contact si des dégâts sont publiés.
