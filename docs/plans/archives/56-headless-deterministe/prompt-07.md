# Prompt 07 — Garde « architecture : déterminisme »

Modèle : Sonnet, thinking medium (analyse d'IL, liste d'adaptateurs justifiée)

Contrats à lire : [contrat-garde.md](contrat-garde.md), [contrat-objectifs.md](contrat-objectifs.md).

- Objectif : un contrôle bloquant refuse horloge, attente, aléa non semé et culture implicite hors des bancs et adaptateurs déclarés, comme le décrit `contrat-garde.md`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`Verify` l. ~66, `VerifyNativeCalls` l. ~124, `Bodies`, `ReferencedTypes`, `Resolve` l. ~293-350) ; `Program.cs` (enregistrement de `architecture`, chercher `ArchitectureScenarios.Verify`).
- Première exécution : chaque violation trouvée est soit corrigée (injection, `CultureInfo.InvariantCulture`, graine explicite, type `…Bench`), soit déclarée avec sa raison s'il s'agit d'un adaptateur de production réel. Correction de production : forme d'injection seulement, comportement réel inchangé. Lister dans le compte rendu les entrées ajoutées à `DeterminismAdapters`.
- `ArchitectureScenarios.cs` est exempt de la limite de 500 lignes (projet headless) mais reste lisible : au-delà de ~600 lignes, placer la garde dans `ArchitectureScenarios.Determinism.cs` (classe `partial`).
- Scénarios d'itération : `RG_ONLY="architecture"` ; l'essai du contrat (appel ajouté, échec, retrait).
- Critère de sortie : contrôle vert, essai d'échec fait et retiré, échecs préexistants d'`architecture` (taille des fichiers `VehicleSimulator.Tires.cs` 522 lignes, `VehiclePackageDefinition.cs` 501) signalés sans être corrigés.
