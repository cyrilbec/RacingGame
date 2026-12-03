# Prompt 18 — Launcher : page Retour de force

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-controles.md](contrat-controles.md), [contrat-options.md](contrat-options.md).

- Objectif et périmètre : page Retour de force : groupe `ffb` du catalogue (lecteur générique de la page Partie, réutilisé), état du volant (`FeedbackStatus`), test d'effet (`StartFeedbackTest`, `StopFeedbackTest`, arrêté en quittant la page ou en perdant le focus). Les options suivent le profil actif de la page Commandes.
  - Résultat attendu : ce que réglaient `ControlsScreen.Feedback.cs` et la partie réglages de `ForceFeedbackPanel` se règle ici, avec les mêmes bornes.
- Fichiers de départ : `src/RacingGame.Launcher/`, `src/RacingGame.Host/Controls/HostControls.cs`, `src/RacingGame.Client/ControlsUi/ControlsScreen.Feedback.cs`, `Gameplay/ForceFeedbackPanel.cs` (libellés et disposition seulement).
- 500 lignes par fichier ; aucun jeton interdit.
- Scénarios d'itération : `RG_ONLY=contrôles|options : catalogue|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Critère de sortie : essai en jeu : gain et processeur changés, test d'effet senti sur le Moza, valeurs retrouvées après redémarrage du launcher.
