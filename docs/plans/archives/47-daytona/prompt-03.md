# Prompt 03 — Plomberie et scénarios du dévers

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contact-pente.md](contrat-contact-pente.md).

- Objectif : poser l'interface, le champ de `StagePackage`, la mémorisation dans le simulateur et la sonde ; écrire les scénarios des cas A à E. **Ne pas écrire l'algorithme** : B et C2 échouent à la fin de ce prompt.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (`TrySampleTireContact` ~167-225) ; `Track/ImportedTrack.cs` (~16-27) ; `src/RacingGame.Session/StagePackage.cs` (~19, ~79) ; headless : `DynamicsScenarios.cs` (`InclineTrack` ~191, privé : le recopier avec `ITireContactPolicy`), `Program.cs` (appels `Run` ~199-283, `LoadSpecs` / `VehicleManifest`).
- Nouveau fichier `TireContactSlopeScenarios.cs` ; libellés des contrôles préfixés « dévers : ». Ajouter une ligne à `tools/rg-only-map.txt` : fichiers `VehicleSimulator.Tires.cs` et nouveau scénario → fragment `dévers` (sans retirer les fragments existants de la règle qui les couvre).
- Empreintes : le nouveau champ change celles de tous les circuits. Recaler **seulement** les clés `stage:*` de `JsonContextScenarios.cs` avec les valeurs affichées, et le noter dans le commentaire du fichier. Les clés `vehicle:*` et `surfaces` restent intactes.
- Scénarios d'itération : `RG_ONLY=dévers|json`.
- Critère de sortie : compilation ; A, C1, D, E et « json » verts ; B et C2 en échec avec les hauteurs du cas A et C1 (mesure du défaut). Écart sur A ou C1 de plus de 1e-4 : `Bloqué (échec : valeur mesurée)`. « Acquis » : hauteurs mesurées.
