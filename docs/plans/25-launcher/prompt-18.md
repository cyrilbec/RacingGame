# Prompt 18 — Launcher : profil Unreal et parties simultanées

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : choix du moteur dans `MainWindow` (« Godot », « Unreal ») ; un catalogue par dossier de moteur (`HostPaths.UserDataDirectory(engine)`), rouvert au changement de moteur ; profil Unreal par défaut (contrat-session.md, « Défauts de développement », recherche de `<UE>` dans le launcher, aucun appel au script PowerShell) ; état et « Lancer » propres à chaque moteur ; moteur choisi mémorisé dans `launcher-settings.json`.
  - Aucune règle dans les modèles de vue : le changement de moteur ne fait que changer de catalogue.
  - Résultat attendu : partie Godot lancée depuis le launcher ; basculer sur Unreal : lignes actives, Mercedes-AMG GT3, Imola, qualité Bas, Lancer → Unreal démarre sur ces choix pendant que Godot tourne ; revenir sur Godot : lignes grisées tant que sa partie dure.
  - Comportements touchés : `MainViewModel` et `launcher-settings.json` du prompt 11 (format déjà prévu pour deux profils).
- Fichiers de départ : `src/RacingGame.Launcher/` (prompts 10-11), `tools/unreal/find-unreal.ps1` (règles de recherche à reproduire en C#), `src/RacingGame.Host/Session/` (`HostPaths`, `EngineLaunch`).
- 500 lignes par fichier ; aucun jeton interdit (« frontière : launcher »).
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Critère de sortie : build vert ; essai en jeu ci-dessus (Unreal absent : profil vide, « Lancer » inactif, signalé), résultat dans le compte rendu.
