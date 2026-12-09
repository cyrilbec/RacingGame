# Prompt 05 — Air et couvertures, du launcher à la physique

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-depart.md](contrat-depart.md).

- Objectif : la température de l'air de la météo et l'option `session.tireBlankets` arrivent aux pneus de la voiture du joueur et des adversaires, et le rejeu les reproduit.
- Suivre pas à pas le chemin existant de `HostConditions.AirTemperatureC` et `TireCompound` ; points d'entrée dans le contrat (section « Hôte et session »). Libellé du menu : « Couvertures chauffantes (°C, 0 = sans) ».
- Frontière client : aucune lecture hors de `RacingGame.Host.Contract` ; le champ passe par `HostConditions` seulement.
- Scénarios à mettre à jour (et eux seuls, pour le nouveau champ) : `FrontiereReglagesScenarios` (jumelle `TireBlanketC`), `OptionsScenarios` (`ExpectedIds`, aller-retour `SessionRequest`), constructions de `HostConditions` dans `FrontiereClientSessions*.cs` si elles cassent. Ajouter un cas à l'aller-retour du rejeu de `ReplayConditions` (couverture 80 relue à 80, 0 absente des paramètres).
- Nouveau scénario « thermique pneu : couvertures en session » dans `TireWarmupScenarios.cs` : session composée par `SessionComposer` avec `TireBlanketC` 80 et air 25 °C → au départ, surface des quatre pneus du joueur à 80 °C ; sans couverture → 25 °C.
- Scénarios d'itération : `RG_ONLY=frontière|options|rejeu|thermique pneu`. Fin de prompt : headless complet (échecs MLTP et tour optimal du prompt 04 admis).
- Critère de sortie : scénarios ci-dessus verts ; client Unreal mis à jour seulement s'il a un miroir de `HostConditions` (sinon le dire).
