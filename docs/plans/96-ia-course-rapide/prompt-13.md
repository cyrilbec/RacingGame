# Prompt 13 — Page « Course rapide » du launcher

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-course-rapide.md](contrat-course-rapide.md).

- Objectif : `QuickRacePage` conforme au contrat, insérée après « Partie » ; préremplie depuis `LastQuickRace` (sinon Sebring s'il existe, 5 tours, voiture de la page « Partie », 0 adversaire) ; forces initialisées à la force globale (`session.aiStrength`).
- Fichiers de départ : `src/RacingGame.Launcher/MainWindow.axaml.cs` (`PageList` ~33, `BuildPages` ~88-93, `BindOptions` ~103-105, `ShowPage` ~109-120, `Leave`/pause ~112-142), `src/RacingGame.Launcher/FeedbackPage.cs` (modèle de page sur mesure), `src/RacingGame.Launcher/ControlsUi.cs` (aides de mise en page), `src/RacingGame.Launcher/LauncherModel.cs`. Le launcher ne référence que le contrat (« frontière : launcher »).
- Aléatoire : `System.Random` du launcher (pas de déterminisme exigé ici).
- Scénarios : « frontière : launcher », « architecture » ; s'il existe un essai d'interface du launcher sans fenêtre (`grep -rn "Launcher" src/RacingGame.Physics.Headless/*Launcher*`), y ajouter « launcher : course rapide » (remplir, aléatoire bornée, tout à la force globale, lancement refusé sans adversaire).
- Scénarios d'itération : `RG_ONLY=launcher|architecture`.
- Critère de sortie : build et scénarios verts. Essai en jeu à lister : page, lancement d'une course Mercedes/Sebring.
