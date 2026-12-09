# Prompt 04 — Adversaires pilotés en jeu et force globale

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-course-rapide.md](contrat-course-rapide.md), [contrat-donnees-ia.md](contrat-donnees-ia.md).

- Objectif : en jeu, chaque adversaire roule avec les données précalculées de sa voiture sur le circuit (ligne, coefficients, `k(s)`, persona graine `DriverSeed(seed, index + 1)`), à sa force ; requête v2 ; option `session.aiStrength`. Plus aucun `ParkedDriver` en production quand les données existent.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Compose.cs` (`AiOpponentFactory` ~248, `OpponentPace` ~262, `OpponentRequests` ~233), `src/RacingGame.Host/HostOptions.cs` (~28-36 ; `OpponentCapability` retiré, les scénarios qui l'utilisent passent aux données), `src/RacingGame.Host/Session/SessionRequest.cs`, `src/RacingGame.Host/HostOptionsMapping.cs` (~12-38), `src/RacingGame.Host/Options/OptionCatalog.Session.cs` (~80-111). Graine de la pratique : `Conditions` seed existant ou 1.
- Scénarios : adapter « frontière : adversaires IA » (`FrontiereClientScenarios.VerifyAiOpponents`) et « adversaires : grille IA » aux données ; ajouter « requête : migration v1 » (fichier v1 lu → forces = `AiStrength`) et « options : force de l'IA » (bornes 80..100, défaut 90, dans la requête).
- Scénarios d'itération : `RG_ONLY=adversaires|frontière : adversaires|requête|options`.
- Critère de sortie : scénarios verts ; banc `adversaires : coût` sans `FAIL`. Essai en jeu (utilisateur, plus tard) : pratique Sebring, 5 adversaires Mercedes à 80 et 100 %, couvertures du launcher actives puis coupées (les adversaires prennent les pneus de la session, `SessionComposer`, plan 98).
