# Prompt 04 — Préréglages de repère moteur

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-repere.md](contrat-repere.md).

- Objectif et périmètre : créer `EngineAxes` et `EngineCoordinates` dans `src/RacingGame.Frontend/EngineCoordinates.cs` selon les formules du contrat. Faire déléguer `CoordinateConverter` (client) au préréglage Godot.
- Fichiers de départ : `src/RacingGame.Client/CoordinateConverter.cs` (31 lignes, `ToGodotRotation` ~17) ; `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`HandSwap` ~42, `VerifyCoordinateConversions` ~153).
- Tests d'abord : écrire `src/RacingGame.Physics.Headless/EngineCoordinatesScenarios.cs`, scénario « frontend : repères », avec tous les cas de référence du contrat. Pour la comparaison au bit Godot, l'ancien calcul est recopié dans le scénario (fonction locale `LegacyGodotRotation`). Enregistrer dans `Program.cs` comme les voisins.
- `ArchitectureScenarios` : autoriser `EngineCoordinates.cs` dans la vérification `HandSwap`, sans l'affaiblir pour le reste du client.
- Ne pas modifier les valeurs attendues du contrat ; un cas faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=frontend : repères|architecture` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert pour les trois axes, `CoordinateConverter` sans formule propre (conversion de types seulement), empreinte inchangée.
