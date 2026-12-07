# Prompt 03 — Publication native et client de référence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-echecs.md](contrat-echecs.md).

- Objectif : lignes 6, 7 et 8 du contrat.
- Fichiers de départ : `tools/native/publish-host.ps1` (l.30, l.49-52), `src/RacingGame.Composition.Native/RacingGame.Composition.Native.csproj`, scénarios natifs `src/RacingGame.Physics.Headless/NativeHostScenarios*.cs`, `tools/reference_client/besoins.json`.
- Diagnostiquer d'abord : lancer la publication seule et lire l'erreur ; chercher le `Where-Object` fautif (`Grep "Where-Object" tools src/RacingGame.Physics.Headless`). Pour « kind 4 », lire ce que le scénario envoie et ce que l'export rend.
- Corriger le code ou le script ; ne pas changer une attente de scénario (`Bloqué (échec : …)` si elle paraît fausse).
- Scénarios d'itération : `RG_ONLY=liaison C|API seule|besoins couverts|natif|client de référence`.
- Critère de sortie : ces contrôles verts ; la DLL publiée garde ses 34 exports.
