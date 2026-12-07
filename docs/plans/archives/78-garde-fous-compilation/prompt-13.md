# Prompt 13 — Parité contrat ↔ API C et en-têtes (G3, G4)

Modèle : Sonnet, thinking high (correspondance de deux surfaces, en-tête généré)

Contrats à lire : [contrat-gardes.md](contrat-gardes.md).

- Objectif : attribut `NativeExportAttribute(string entryPoint)` dans le contrat ; posé sur chaque membre d'interface qui a son export ; règles `RG1003` et `RG1004` dans `RacingGame.Analyzers`, actives sur `RacingGame.Host.Native` ; cible MSBuild `RgCheckFrameViewHeader` (`RG0004`) qui régénère `rg_frame_view.h` en mémoire (générateur `NativeHeaderWriter` sorti de Physics.Headless vers un outil appelable au build) et échoue si le fichier suivi diffère.
- Fichiers de départ : `src/RacingGame.Host.Native/Exports*.cs` (34 `EntryPoint`), `include/rg_host.h`, `src/RacingGame.Physics.Headless/NativeHeaderWriter.cs` (l.38, l.184, l.195), `NativeHostScenarios.cs` (l.176-182), interfaces de `src/RacingGame.Host.Contract`.
- Membres sans export : dettes `RG1003` étiquetées `[plan 79-hote-calcule-client-applique]` (présentation, menus, réglages) ; aucun membre sans export ni dette.
- Inscrire dans le compte rendu le nombre de lignes de dettes (maximum pour G7).
- Scénarios d'itération : `RG_ONLY=garde-fous|en-tête|contrat d'hôte` ; build de la solution.
- Critère de sortie : cas `RG1003`, `RG1004`, `RG0004` verts.
