# Prompt 02 — Champ de dents : profil, lecture et chargement

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-profil.md](contrat-profil.md).

- Objectif : `KerbTeethField`, ses types et `ITrackKerbTeeth` dans `src/RacingGame.Physics/Track/KerbTeeth.cs` ; `ImportedTrack` porte le champ (paramètre facultatif de `Read`) ; `StagePackage.Load` lit `kerbs.json` s'il existe (absent : aucun champ ; invalide : `InvalidDataException` nommant le fichier). Le solveur n'est pas modifié.
- Fichiers de départ : `src/RacingGame.Physics/Track/ImportedTrack.cs` (constructeur, `Read` ~28-66), `ITireContactPolicy.cs`, `src/RacingGame.Session/StagePackage.cs` (`Load` ~60-100, traitement d'une carte de gomme absente), `src/RacingGame.Session/SessionJsonContext.cs` (~13), `src/RacingGame.Physics.Headless/Program.cs` (enregistrement `Run(...)` ~250-290).
- Scénarios : nouveau `KerbTeethScenarios.cs`, libellé « dents : profil » : les huit cas du contrat, bornes refusées, 0 octet alloué sur 10 000 requêtes, bande courbe (continuité à un coude : écart de hauteur < 0,5 mm pour 1 cm de déplacement).
- Scénarios d'itération : `RG_ONLY=dents :|json|architecture`.
- Critère de sortie : scénarios verts ; valeur de référence fausse : `Bloqué (échec : …)`, ne pas ajuster la tolérance.
