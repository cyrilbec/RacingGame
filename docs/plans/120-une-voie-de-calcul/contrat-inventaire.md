# Contrat — inventaire et mesures de référence

Écrit par le prompt 01, lu par les prompts 02, 03, 06, 09 et 10. Les prompts suivants n'ajoutent qu'une colonne « fait ».

## Mesures (prompt 01)

| Mesure | Valeur |
|---|---|
| Lignes de `src/RacingGame.Physics/VehicleSimulator*.cs` | à remplir |
| Champs privés de `VehicleSimulator` | à remplir |
| Branches `_modelState` (grep) | à remplir |
| Contrôles de la suite headless (total, échecs) | à remplir |

Coût du pas (banc « coût du pas par voiture »), µs par pas, moyenne / 99e centile :

| Voiture | 1 000 Hz | 2 000 Hz |
|---|---|---|
| `2024_porsche_992_gt3_r` | à remplir | à remplir |
| `porsche_992_gt3_cup` | à remplir | à remplir |
| `mercedes_amg_gt3` | à remplir | à remplir |
| `indycar_2026_road` | à remplir | à remplir |

Échecs préexistants de la suite complète (libellés exacts) : à remplir.

## Contrôles qui passent par l'ancien mode ou par `ITireForceModel` (prompt 01)

Une ligne par contrôle qui échoue quand le solveur refuse un `VehicleSpecs` sans modèle, plus ceux qui citent `ITireForceModel`, `BrushTireForceModel` ou `SimulationSetup.TireForceModel`.

| Libellé du contrôle (fragment `RG_ONLY`) | Fichier et symbole | Cause | Sort prévu | Prompt |
|---|---|---|---|---|

Causes : `specs sans modèle`, `HistoricalManifest`, `ITireForceModel`. Sorts : `converti` (même intention, voiture livrée ou variante avec modèle), `réécrit` (intention conservée, autre mesure), `supprimé` (raison : il ne teste que le mode ou l'interface retirés). Prompt : 02 pour `converti` et `réécrit`, 03 pour `ITireForceModel`, 06 pour les empreintes et bancs de l'ancien mode.
