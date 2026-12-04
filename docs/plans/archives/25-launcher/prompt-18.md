# Prompt 18 — Launcher : page Partie et lancement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : `MainWindow` (section « Fenêtre » du contrat) : choix du moteur (Godot seul), état de la partie, page Partie par le lecteur générique (table « Lecteur » de contrat-options.md, sur `IOptionCatalog`), réglages du launcher, bouton « Lancer » sur `EngineSession`, minuterie d'interface (`HostUserData.Update`, `EngineSession.Update`), pages grisées en lecture seule.
  - Le lecteur générique est un contrôle réutilisable : il reçoit un `IOptionCatalog` et une liste de groupes (les pages Commandes et Retour de force s'en servent aux prompts 19 et 20).
  - Aucune règle ni séquence dans les modèles de vue : bornes, visibilité, unités et mentions viennent du catalogue ; le lancement est `EngineSession.Launch`.
  - Résultat attendu : Porsche 911 GT3 Cup, Imola, pluie, 40 L, 2 adversaires Mercedes-AMG GT3, Lancer → Godot démarre la spéciale sans menu, le launcher passe en lecture seule ; Maj+Échap dans le jeu → le launcher repasse en écriture et relit les réglages (ABS changé en jeu visible dans la page).
- Fichiers de départ : `src/RacingGame.Launcher/` (prompt 17), `src/RacingGame.Host/Options/IOptionCatalog.cs`, `Session/HostUserData.cs`, `Session/EngineSession.cs`, `Session/EngineLaunch.cs`, `Session/HostPaths.cs`.
- 500 lignes par fichier ; aucun jeton interdit (« frontière : launcher »).
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`, launcher lancé une fois et partie démarrée (commandes dans le compte rendu).
- Critère de sortie : build vert ; partie Godot démarrée depuis le launcher par le sous-agent (journal du jeu : spéciale chargée) ; essai complet à la porte du prompt 20.
