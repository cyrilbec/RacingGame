# Prompt 11 — Launcher : options et lancement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : la fenêtre du contrat (section « Fenêtre ») pour le moteur Godot seul : groupes, lecteur générique (table « Lecteurs »), réglages du launcher (format avec un profil par moteur, Unreal laissé vide), « Lancer », lecture seule pendant la partie, `Reload` à la sortie. Choix du moteur : prompt 18.
  - Aucune règle dans les modèles de vue : bornes, visibilité, unités et mentions viennent du catalogue.
  - Défaut de développement : `EngineLaunch.FindRepositoryRoot(AppContext.BaseDirectory)`.
  - Résultat attendu : Porsche 911 GT3 Cup, Imola, pluie, 40 L, 2 adversaires Mercedes-AMG GT3, Lancer → Godot démarre la spéciale sans menu, adversaires sur la grille ; Échap, ABS changé ; quitter ; le launcher repasse en écriture et affiche la nouvelle valeur.
- Fichiers de départ : `src/RacingGame.Launcher/` (prompt 10), `src/RacingGame.Host/Options/OptionCatalog.cs`, `src/RacingGame.Host/Session/`.
- 500 lignes par fichier ; aucun jeton interdit (« frontière : launcher »).
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Critère de sortie : build vert ; essai en jeu ci-dessus, résultat dans le compte rendu.
