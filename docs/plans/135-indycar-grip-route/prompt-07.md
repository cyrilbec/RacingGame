# Prompt 07 — Phase 6 · Livraison Direct Drive

Modèle : Sonnet, thinking high (déterminisme et cadence)

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-essais.md](contrat-essais.md).

Relier src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs (Update), src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs (TrySend, StopForce) et tests/RacingGame.Bench/Mesures/FfbRateBench.cs (DefaultRealtimeRates, RealtimeFfbRate). Protéger les scénarios FfbPurity, FfbDelivery, IndyGripRoute et leurs seuils.

1. En horloge virtuelle injecter rampe, impulsion courte, inversion, trou de publication et perte de focus. Vérifier moyenne de deux sous-pas de 2 et 4 N·m égale à 3 N·m avant gains. Contrôler neutralisation et reprise, sans modifier les sécurités.
2. Sur banc, relever âge des commandes aux centiles 50, 95 et 99, maximum, intervalles, pas sautés, durées écrêtées, pertes et allocations. Séparer écrêtage continu et impulsions de vibreur. Corriger seulement un retard ou une perte reproduits. Aucun compresseur dynamique.
3. Vérifier sur base connectée signe et retour au neutre à faible effort avant les tours. Distinguer temps logiciel et mesure mécanique. En l’absence de base, signaler la limite et différer le verdict matériel.

Itération sur unit avec FfbProcessing, reference avec FfbDelivery et bench avec FfbRate. Exiger pureté, cadences par défaut et absence de régression de stabilité. Geler révision, profil et rapport pour 08.
