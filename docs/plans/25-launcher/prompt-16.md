# Prompt 16 — Launcher : page Partie, lancement, deux moteurs

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : `MainWindow` (sections « Fenêtre » et « Lancer et pause » du contrat, sans la pause : prompt 19) : choix du moteur, page Partie (lecteur générique, table « Lecteur »), réglages du launcher (un profil par moteur), « Lancer » avec `LauncherLink` créé et `{link}` passé (messages lus, pause non traitée), affichage grisé tant que le jeu tient le verrou, `Reload` à la sortie du processus. Profil Unreal par défaut : recherche de `<UE>` en C# (règles de `tools/unreal/find-unreal.ps1`) ; introuvable → « Lancer » inactif.
  - Aucune règle dans les modèles de vue : bornes, visibilité, unités et mentions viennent du catalogue.
  - Défaut de développement : `EngineLaunch.FindRepositoryRoot(AppContext.BaseDirectory)`.
  - Résultat attendu : Porsche 911 GT3 Cup, Imola, pluie, 40 L, 2 adversaires Mercedes-AMG GT3, Lancer → Godot démarre la spéciale sans menu ; quitter (Maj+Échap) → le launcher repasse en écriture. Pendant la partie Godot, la page du moteur Unreal reste active.
- Fichiers de départ : `src/RacingGame.Launcher/` (prompt 15), `src/RacingGame.Host/Options/OptionCatalog.cs`, `src/RacingGame.Host/Session/`, `src/RacingGame.Host/Link/LauncherLink.cs`, `tools/unreal/find-unreal.ps1`.
- 500 lignes par fichier ; aucun jeton interdit (« frontière : launcher »).
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Critère de sortie : build vert ; essai en jeu ci-dessus, résultat dans le compte rendu.
