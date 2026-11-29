# Prompt 03 — JSON par génération de code, AOT sans avertissement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md).

- Objectif et périmètre : remplacer le JSON par réflexion par des `JsonSerializerContext`, corriger les autres avertissements AOT relevés au prompt 02 (voir « Acquis »), puis activer `WarningsAsErrors` du contrat.
- Fichiers de départ : `src/RacingGame.Physics/Configuration/VehicleConfigLoader.cs` (`Options` ~14, 3 appels), `src/RacingGame.Physics/Surfaces/SurfaceCatalog.cs` (`Options` ~10), `src/RacingGame.Session/StagePackage.cs` (`Json` ~11, `Read` ~37), `src/RacingGame.Controls/ProfileStore.cs` (~14), `src/RacingGame.Controls/VehicleSettingsStore.cs` (~13).
- **Étape 1, avant toute modification** : écrire le scénario headless « json : configuration » (fichier `src/RacingGame.Physics.Headless/JsonContextScenarios.cs`, enregistré comme ses voisins dans `Program.cs`). Pour chaque `vehicles/*/vehicle.json` de `Client/vehicles`, il charge la configuration par `VehicleConfigLoader` et calcule une empreinte canonique. Calcul : parcours par réflexion (permise dans Headless) des propriétés publiques, triées par nom, récursif sur les objets et tableaux, nombres en `"R"` invariant, puis SHA-256. Il fait de même pour le catalogue de surfaces et pour `StagePackage.Read` de chaque `stages/*`. Lancer avec le code actuel, inscrire les empreintes obtenues comme constantes attendues dans le scénario, commit séparé `test(plan 19): empreintes de configuration JSON`.
- Le contexte de `Physics` couvre aussi la section `physics.damage` (`DamageSpecs` et ses types, plan 14) et `MassAndCollisionConfiguration`.
- Étape 2 : bascule. Mêmes options, notamment la casse, les commentaires, les virgules finales, les énumérations en chaîne et les convertisseurs personnalisés : les reporter sur le contexte, jamais les supprimer.
- Étape 3 : `WarningsAsErrors` dans chaque `.csproj` du contrat ; build Release sans avertissement IL2xxx/IL3xxx.
- Ne pas modifier les constantes du scénario « json : configuration » après l'étape 1, ni `fingerprints/solver.json` ; un écart = `Bloqué (échec : …)`. Pas de `--update-fingerprints`.
- Scénarios d'itération : `RG_ONLY=json : configuration|empreinte|replay` ; fin de prompt : headless complet.
- Critère de sortie : plus aucun appel `JsonSerializer` sans `JsonTypeInfo` hors Headless (grep), empreintes JSON et du solveur identiques, build Release sans avertissement AOT.
