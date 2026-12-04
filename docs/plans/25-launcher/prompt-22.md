# Prompt 22 — Revue du diff

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md), [contrat-controles.md](contrat-controles.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : revue bornée, sans lire le diff entier d'un coup. D'abord `git diff --stat -M main...HEAD`, puis, dossier par dossier, `git diff -M main...HEAD -- src/RacingGame.Host`, `src/RacingGame.Launcher`, `src/RacingGame.Host.Native`, `src/RacingGame.Controls`, `src/RacingGame.Client/Controls`, `src/RacingGame.Client/RacingGameRoot*.cs`, `src/RacingGame.Client/Gameplay` (les suppressions de `ControlsUi/` et du menu ne sont pas relues).
- Corriger :
  - règle d'affichage, borne, séquence ou logique de commande hors de `Host` (launcher ou client) ; constante recopiée au lieu d'être référencée ;
  - décision sur une touche ou un geste de souris dans le client ; jeton interdit dans le client ou le launcher ;
  - écriture de réglages possible sans le verrou (launcher pendant une partie) ; verrou non rendu sur un chemin d'erreur (`Create` raté, `Dispose`, exception au démarrage) ;
  - second appelant de `RealtimePhysicsLoop.SetPaused` ; raison de pause jamais baissée ; Échap remis aux liaisons ; couple non nul en pause ou pendant le décompte ;
  - périphérique du launcher tenu pendant qu'un jeu tourne ; sauvegarde différée perdue (`Flush` oublié avant lecture seule ou `Dispose`) ;
  - allocation par `Tick`, par `Update` ou par événement d'entrée ; fichier de plus de 500 lignes ; type du cœur dans une signature publique de `Host`.
- Ne pas modifier les valeurs ni les seuils des scénarios ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options|pause|contrôles|natif|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client et de la solution.
- Critère de sortie : corrections commitées ou écarts listés dans le compte rendu.
