# Prompt 03 — Scénarios des particules (tests d'abord)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md), [contrat-placement.md](contrat-placement.md).

- Objectif : écrire les scénarios « particules : » et le squelette compilable de `ParticlePublisher` (méthodes vides) et de `ParticleLooks` (`All` vide) ; les scénarios échouent jusqu'au prompt 04 (attendu).
- Fichiers de départ : modèle `src/RacingGame.Physics.Headless/FrontierePresentationScenarios.cs` (`Checks` l.24, `RunEmissions` l.594, `Emissions` l.606 : fabrication d'une `FrameView`, `EffectsPublisher`, `Publish`) ; enregistrement dans `Program.cs` après l.437 ; nouveau `ParticuleScenarios.cs` ; `src/RacingGame.Host/HostBuffers.cs` (constructeur l.7).
- Scénarios (`Run("particules : …", ParticuleScenarios.X)`) :
  1. `Pneus` — « particules : pneus (genres, nombres, enveloppes) » : vue Godot, roues au sol avec compteurs choisis (sable, bitume, herbe, gravier, comme `Emissions`), deux publications ; nombre de chaque genre et roue = `fx.Spawns` (Clod → Turf sur herbe), ordre d'écriture du contrat ; chaque position dans la boîte de son genre autour du contact (bornes déduites de contrat-placement, marge 1e-4 m ; bouffées : ±0,04 m) ; vitesses finies ; grains : élévation de `Throw` entre 4° et 42° avant bruit (vérifier sur `Sheet` : 8°-38°, sans bruit) ; `Flags` herbe et boue ; `Scale` des mottes dans `SizeMeters × [0,6 ; 2,2]`, 1 ailleurs.
  2. `Reperes` — « particules : repères Godot et Unreal » : même entrée convertie dans les deux repères (hub, `EjectionVelocity`) ; positions Unreal = `EngineCoordinates(Unreal).Position(ToIso Godot)` à 1e-3 cm près, vitesses idem ; mêmes genres et graines.
  3. `Etat` — « particules : déterminisme, capacité, reset, sans allocation » : deux éditeurs, même suite d'entrées → tampons égaux au bit ; `Reset` puis même entrée → mêmes graines qu'au départ ; bit 7 absent → tampon vide ; capacité : `HostBuffers` à capacité réduite (paramètre de constructeur facultatif, défaut `ParticleSpawnCapacity`) → `ParticleSpawnsDropped` > 0, rien au-delà ; `GC.GetAllocatedBytesForCurrentThread` constant sur 100 publications.
  4. `Apparences` — « particules : apparences (table de l'hôte) » : `ParticleLooks.All.Length == ParticleKinds.Count`, `Kind == index`, valeurs de `contrat-apparences.md` vérifiées pour Smoke, Grain, Clod, SprayBow (toutes les colonnes) et durée de vie > 0 partout (la copie par `IGameSession.ParticleLooks` est vérifiée par « natif : particules », prompt 04).
- Ne pas modifier `FrontierePresentationScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=particules :|frontière : équivalence émissions` ; les quatre « particules : » échouent (attendu, à écrire dans le compte rendu), « équivalence émissions » passe.
- Critère de sortie : build vert, quatre scénarios enregistrés qui échouent pour une raison de contenu (pas d'exception de type), aucun autre scénario touché.
