# Contrat — mesures 4 et 5

Lu par le prompt 01. Source : fiche de cadrage, « Mesures préalables » 4 et 5, et « Compléments », points 2 et 3.

## Mesure 4 : coût du rollback

- **Banc** `RollbackCoutBench` dans `tests/RacingGame.Bench/Mesures/`, sur le modèle de `ReplayHybrideTailleBench` (composition, `Stopwatch`, lignes `~`), avec un `[Fact]` dans `tests/RacingGame.Bench/Ports/` enveloppé de `Banc.Run`. Aucun seuil bloquant : c'est une mesure.
- **Session** : Sebring, GT3 R (`TestVehicles.ReferenceId`), sec, sans adversaire, 1 000 Hz, pilote IA du joueur (`DriverOverride`, comme `ParcGrilleMixte`). Échauffement de 2 000 pas.
- **Mesures**, chacune sur 20 répétitions, médiane et maximum en µs :
  1. `VehicleSimulator.SaveState` et `LoadState` du solveur du joueur seul, dans un tampon préalloué de `StateSizeBytes` octets ; afficher aussi `StateSizeBytes` ;
  2. `PhysicsSession.SaveState` et `LoadState` complets, même méthode ;
  3. re-simulation de D = 50, 100 et 150 pas : `PhysicsSession.LoadState` puis D appels à `Advance`, temps total ; c = temps total / D, en µs par pas.
- **Allocation** : 0 octet sur les boucles 1 et 3 (`GC.GetAllocatedBytesForCurrentThread`), exigé par `Require` (contrôle bloquant).
- **Dérivées**, affichées et consignées, avec les budgets du plan 1 (lot de 1 000 µs ; CircuitLoad réparti 584,5 µs à 1 000 Hz et 696,1 µs à 2 000 Hz) :
  - temps libre du lot : f₁₀₀₀ = 1 000 − 584,5 = 415,5 µs ; f₂₀₀₀ = 1 000 − 696,1 = 303,9 µs ;
  - profondeur du rollback immédiat : Dimm = floor(f / c), pour chaque fréquence ;
  - rollback étalé : k(D) = ceil(c × D / (1 000 − c)) lots, pour D = 100 et 150.
  - Exemple de calcul : c = 20 µs, f = 415,5 → Dimm = 20 ; k(100) = ceil(2 000 / 980) = 3.
- **Consignation** : un paragraphe « Mesure 4 » ajouté sous « Mesures préalables » de la fiche de cadrage, avec les chiffres, la date et `SESSIONNAME`. Machine au repos et session `Console` exigées ; sinon le dire.

## Mesure 5 : déterminisme entre machines

- **Commande** `--determinism-report <fichier>` dans `RacingGame.DevTools`, à côté des commandes existantes (`--ai-lap`, `--car-laps`). Elle écrit un fichier texte UTF-8 de lignes `clé=valeur`, triées par clé :
  - `env.os`, `env.arch`, `env.dotnet`, `env.avx2`, `env.fma`, `env.vector` (`RuntimeInformation`, `System.Runtime.Intrinsics.X86.Avx2.IsSupported`, `Fma.IsSupported`, `Vector.IsHardwareAccelerated`), et les variables d'environnement `DOTNET_*` présentes ;
  - `solver.fingerprint` : l'empreinte calculée par le chemin de `SolverFingerprintScenarios` (même nombre de pas que `fingerprints/solver-m1.json`) ;
  - `ai-lap.sha256` : un tour d'IA du GT3 R à Sebring à 1 000 Hz, SHA-256 des octets de `PhysicsSession.SaveState` concaténés tous les 100 pas ;
  - `contact-race.sha256` : la course de référence `b-sebring-adversaires-gt3r` (`SessionCourses`), SHA-256 de tous ses échantillons tels que les enregistre `tools/references.ps1` ;
  - `optimal.<id>` : les temps figés recalculés par `TourOptimalScenarios`, si le calcul tient en moins de 2 min ; sinon la clé est omise et la raison écrite dans `optimal.skipped`.
- **Comparaison** : deux rapports sont identiques si leurs clés hors `env.*` sont égales ; `docs/determinisme.md` (créé s'il manque, sinon une section ajoutée) décrit la commande et la comparaison (`Compare-Object` ou `diff`).
- **Consignation** : rapport Windows x64 de cette machine, joint en `docs/mesures/determinisme-windows-x64.txt`, et un paragraphe « Mesure 5 » dans la fiche de cadrage : « Windows mesuré ; Linux x64 à faire par l'utilisateur avant le plan 4 », avec la commande à lancer sous Linux.
- **Règle RG2009** : la lecture de l'environnement est un adaptateur de DevTools ; l'inscrire dans `src/determinisme-adaptateurs.txt` si le build le réclame, avec sa raison.

## Non-régressions

- Ni le solveur, ni la session, ni le serveur ne changent dans ce prompt : `./tools/test.ps1 -Palier reference -Only Determinisme` passe sans changement d'empreinte.
