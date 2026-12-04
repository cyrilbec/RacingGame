# Prompt 20 — Launcher : page Retour de force

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-controles.md](contrat-controles.md), [contrat-options.md](contrat-options.md).

- Objectif et périmètre : page Retour de force : groupe `ffb` par le lecteur générique, état du volant (`FeedbackStatus`), sortie et actionneur (`FeedbackOutputs`, `SelectFeedbackOutput`), test d'effet (`StartFeedbackTest`, `StopFeedbackTest`, arrêté en quittant la page). Les options suivent le profil actif de la page Commandes (`Revision`).
  - Résultat attendu : ce que réglaient `ControlsScreen.Feedback.cs` et la partie réglages de `ForceFeedbackPanel` se règle ici, avec les bornes du catalogue.
- Fichiers de départ : `src/RacingGame.Launcher/` (prompts 17 à 19), `src/RacingGame.Host/Controls/HostControls.cs`, `src/RacingGame.Client/ControlsUi/ControlsScreen.Feedback.cs`, `Gameplay/ForceFeedbackPanel.cs` (libellés et disposition seulement).
- 500 lignes par fichier ; aucun jeton interdit.
- Scénarios d'itération : `RG_ONLY=contrôles|options : catalogue|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Porte d'essai (règle commune), launcher complet, Moza R12, **avant** la suppression de l'écran Godot au prompt 21 :
  - Partie : Porsche 911 GT3 Cup, Imola, pluie, 40 L, 2 adversaires, Lancer ; launcher grisé pendant la partie ; Maj+Échap → launcher de nouveau modifiable.
  - Commandes : Moza R12 listé, axes visibles ; frein recapturé sur le pédalier ; embrayage recalibré ; un bouton affecté à « Réglage FFB + » puis réaffecté à une action déjà liée (conflit, « Remplacer ») ; profil dupliqué ; assistant mené au bout.
  - Retour de force : gain et traitement changés, test d'effet senti, valeurs retrouvées après redémarrage du launcher ; partie relancée : volant et FFB actifs dans Godot sans action, profil dupliqué chargé ; de retour dans le launcher, le volant y est de nouveau listé.
  - Comparer avec l'écran Godot (F1) : rien ne manque.
- Critère de sortie : essai confirmé par l'utilisateur ; manques éventuels corrigés ici ou listés.
