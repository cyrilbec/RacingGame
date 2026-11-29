# Prompt 02 — Tests des gouttes (squelette et scénarios)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-impacts.md](contrat-impacts.md), [contrat-forces.md](contrat-forces.md), [contrat-coalescence.md](contrat-coalescence.md).

- Objectif : écrire les scénarios headless des gouttes avec leurs valeurs attendues, et le squelette compilable qu'ils appellent. Les scénarios échouent tant que le code manque : c'est voulu.
- Squelette (`src/RacingGame.Physics/Presentation/`) : `WindscreenGlass.cs` (`WindscreenGlass`, `WindscreenBladeGeometry`, `WindscreenDropSpecs`, `Capacity` par défaut = valeur des « Acquis » du prompt 01) ; `WindscreenDropPhysics.cs` (constantes ; chaque fonction pure lève `NotImplementedException`) ; `WindscreenDrops.cs` (constructeur, tableaux, `Reset`, `Add`, lectures, compteurs, RNG, sous-pas et ordre du contrat api, retrait et compactage ; étapes impacts, forces, balai, coalescence : méthodes privées vides) ; `WindscreenFilm.cs` (grille, `Fill`, `Set`, `Volume`, pas du film vide) ; `WindscreenAirflow.cs` (`Sample` rend `Vector2.Zero`). `WindscreenWater` : nouveau constructeur et `Drops` (contrat api), ancien constructeur intact.
- Fichiers de départ : `WindscreenWater.cs` (constructeur l. 71-94, `Reset` l. 96-109, fin du `Step` l. 247) ; modèle de scénario `src/RacingGame.Physics.Headless/WindscreenScenarios.cs` (`Require` l. 15, test d'allocation l. 154) ; enregistrement `Program.cs` l. 487-489.
- Scénarios : `src/RacingGame.Physics.Headless/WindscreenDropScenarios.cs`, un `Run` par libellé : `impacts`, `adhérence et gravité`, `traînée et écoulement`, `inertie et vibrations`, `coalescence`, `budget` (préfixe `pare-brise simulé : `). Chaque cas de référence des contrats devient une assertion avec la valeur et la tolérance écrites ; message d'échec en français avec valeur lue et attendue.
- Ne pas modifier `WindscreenScenarios.cs` ni ses seuils.
- Scénarios d'itération : `RG_ONLY=pare-brise` ; fin de prompt : headless complet.
- Critère de sortie : compilation sans avertissement ; anciens scénarios `pare-brise` verts ; `budget` vert ; les cinq autres `pare-brise simulé` en échec (attendu), aucun autre échec.
