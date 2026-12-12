# Contrat — constantes en miroir

Lu par les prompts 01 et 04.

## Inventaire (prompt 01)

Script réutilisable `tools/content/list_mirrored_constants.py` (sortie texte, une ligne par groupe) : relève les `const` numériques de `src/RacingGame.Host.Contract`, `src/RacingGame.Session`, les `#define RG_*` numériques de `rg_host.h` et `rg_frame_view.h`, les affectations `NOM = <nombre>` de niveau module de `tools/unreal/*.py` et `tools/reference_client/*.py` ; groupe les noms qui se ressemblent (même nom normalisé : minuscules, sans `_`, sans préfixe `rg`) **et** ont la même valeur. Les valeurs 0, 1, 2, 4 sont ignorées (bruit).

## Scénario « constantes : source unique » (prompt 04)

Fichier `src/RacingGame.Physics.Headless/ConstantesSourceUniqueScenarios.cs`, `Verify()`, enregistré dans `Program.cs`. Table fermée `(miroir, source)` :

| Miroir | Source |
|---|---|
| `PhysicsSession.MaxOpponents` | `OpponentViews.MaxOpponents` |
| chaque groupe retenu de l'inventaire du prompt 01 (Acquis) | la définition du contrat C# (`Host.Contract`) |
| constante d'un script Python | `#define` de `rg_host.h` ou `rg_frame_view.h` qu'elle recopie |

- Lecture : C# par `typeof(...).GetField(..., BindingFlags.Public | NonPublic | Static).GetRawConstantValue()` ; en-têtes et Python par expression régulière sur une ligne `NOM = valeur` ou `#define NOM valeur`.
- Échec si une valeur diffère, si un miroir ou une source a disparu, ou si l'inventaire trouve un groupe absent de la table (le scénario relance la logique de groupement en C#, sans appeler Python).
- Un script Python qui recopie une valeur de `rg_host.h` passe de préférence à la lecture par `host_constant` (`tools/unreal/rg_constants.py` en modèle) ; alors il sort de la table. Aucune modification du C++ Unreal ni de l'import.
- `PhysicsSession.MaxOpponents` : commentaire `/// Miroir de OpponentViews.MaxOpponents (le graphe interdit la référence) ; vérifié par « constantes : source unique ».`
