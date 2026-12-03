# Prompt 01 — Scénarios du panache et squelette

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-panache.md](contrat-panache.md).

- Objectif : écrire les scénarios headless du panache avec les valeurs du contrat, et un squelette de `SprayPlume` qui compile (méthodes `throw new NotImplementedException()`). Les scénarios échouent jusqu'au prompt 02.
- Fichiers à créer : `src/RacingGame.Host/Presentation/SprayPlume.cs` (types et signatures exactes du contrat, constantes `Default*`, `SprayPlumeSettings` complet avec ses valeurs par défaut) ; `src/RacingGame.Physics.Headless/SprayPlumeScenarios.cs` (`internal static class`, `Require` local comme `TireEmissionScenarios.cs`).
- Enregistrement : `src/RacingGame.Physics.Headless/Program.cs`, après la ligne `Run("émissions : coût à 4 000 Hz …` (~506), avec `Run(...)` comme ses voisines.
- Scénarios (noms exacts) :
  - « gerbe : répartition » : les quatre lignes du tableau des cas de référence, écart relatif 1e-4 (absolu 1e-6 pour les zéros) ; somme des trois composantes = `ṁ` à 1e-5 près sur une grille `ṁ ∈ {1, 20}`, `h ∈ {0, 0,0005, 0,003}`, `V ∈ {0, 10, 30, 80}`.
  - « gerbe : bouffées et concentration » : le cas « Bouffée » du contrat (toutes les valeurs listées) ; puis 70 `Step(0,1)` d'une voiture mouillée à 55 m/s : `PuffCount ≤ 64` et aucune bouffée d'âge > 6 s.
  - « gerbe : pare-brise » : `WindscreenIntake` du cas de référence ; 0 quand `excludedCar` est la voiture émettrice.
  - « gerbe : déterminisme et zéro allocation » : deux `SprayPlume` nourris des mêmes entrées (200 pas de 1/60 s, 3 voitures) → bouffées identiques au bit ; `GC.GetAllocatedBytesForCurrentThread()` inchangé sur 200 `Step` après un premier pas de chauffe.
- Ne pas implémenter les formules dans `SprayPlume.cs` (prompt 02).
- Itération : `RG_ONLY="gerbe :"` → les quatre scénarios compilent et échouent par `NotImplementedException`.
- Critère de sortie : compilation sans avertissement nouveau ; les quatre « gerbe : » échouent, tout le reste du headless complet est vert (le compte rendu le dit explicitement).
