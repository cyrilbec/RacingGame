# Contrat — mesure de charge

Lu par les prompts 01, 04, 07 et 09. Le prompt 01 crée le scénario ; les prompts suivants le relancent sans le modifier.

- Libellé (fragment `RG_ONLY` : `charge à 31`) : `adversaires : charge à 31 adversaires (1 000 et 2 000 Hz, % du budget, sans seuil)`, enregistré dans `src/RacingGame.Physics.Headless/Program.cs` juste après la ligne `adversaires : coût par voiture` (~l.594).
- Méthode `AdversairesScenarios.Load(VehicleSpecs specs)` dans `src/RacingGame.Physics.Headless/AdversairesScenarios.cs`, modèle `Cost` (~l.171-193) : même manœuvre `acceleration-en-virage-antipatinage`, joueur et 31 adversaires `ManeuverDriver`, solveurs `Solver(specs, opponent)`, poses `Pose(specs, 0f, Spacing * i)`.
- Pour chaque fréquence `f` de {1000, 2000} : session construite avec `rate: new SimulationRate(f)` (ajouter un paramètre `SimulationRate rate` facultatif à `Build`, défaut `Rate`), 400 lots d'échauffement, puis 2 000 lots mesurés par `session.AdvanceBatch(out _)`. Un lot couvre 1 ms simulée à ces deux fréquences.
- Sortie, une ligne par fréquence : `    CHARGE {f} Hz : {µs:F1} µs par lot, {pourcent:F1} % du budget, {octets} octet(s) sur 2000 lots`. Pourcentage = µs par lot / 1 000 × 100.
- Contrôles : `octets == 0` (`Require`). Aucun seuil de temps (règle du dépôt depuis `aed6153` : les durées sont informatives).
- Relevé : médiane de trois lancements isolés (`RG_ONLY=charge à 31`), machine sans autre charge. Les « Acquis » donnent `CHARGE 1000 Hz` et `CHARGE 2000 Hz` en % du budget.
- `charge à 31` roule sur `FlatTrack`, sans gomme ni eau : il mesure le solveur. Une fois le parallélisme en place, chaque voiture y forme sa propre grappe ; c'est le cas le plus favorable.
- Variante circuit, créée au prompt 07 :
  - libellé `adversaires : charge sur circuit (31 adversaires, gomme et eau, 2 000 Hz, réparti et en peloton, sans seuil)`, fragment `charge sur circuit` ;
  - session de la spéciale de référence, gomme et eau partagées, composée comme le scénario `AiGrid` ;
  - adversaires répartis tous les 150 m de station, puis en peloton (deux files, 8 m entre rangs) ;
  - deux lignes `CIRCUIT réparti` et `CIRCUIT peloton` au format de `CHARGE`, plus `ParallelOpponentSteps` et `SerialOpponentSteps`.
