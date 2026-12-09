# Prompt 02 — Calcul du mouvement

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-mouvement.md](contrat-mouvement.md).

- Objectif : écrire `CameraMotion` selon le contrat.
- Fichiers de départ : `src/RacingGame.Frontend/Camera/CameraMotion.cs`, `src/RacingGame.Host/Presentation/DriverBodyDynamics.cs` (`Step` l.58 : même style de sous-pas et de butée).
- Ne pas modifier `CameraMotionScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=mouvement caméra`.
- Critère de sortie : « mouvement caméra : calcul » passe.
