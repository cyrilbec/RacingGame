# Prompt 06 — Launcher : moteur Unreal

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : section « Launcher » du contrat.
  - `EngineLaunch.FindUnrealEditor()` dans `Host` : règle du contrat ; lecture de dossiers et de variables seulement, aucun processus lancé.
  - Launcher : « Unreal » dans le choix du moteur ; réglages par défaut du contrat ; exécutable introuvable → champs vides et « Lancer » inactif (règle existante de `contrat-launcher.md` du plan 25) ; changement de moteur : séquence existante (`Flush`, `Dispose`, ouverture du dossier de l'autre moteur). Aucune règle dans le launcher : il appelle `FindUnrealEditor` et `EngineSession`.
  - Les pages n'ont rien de propre à Unreal : mêmes options, même pause (plan 43), même lecture seule pendant une partie.
  - Résultat attendu : dans le launcher, choisir « Unreal », régler la partie, « Lancer » : `UnrealEditor.exe … -game -session="…" -link="…"` démarre ; Échap y ouvre le launcher.
  - Comportements touchés : choix du moteur, réglages enregistrés du launcher (`launcher-settings.json` : entrée Unreal ajoutée, entrée Godot intacte).
- Fichiers de départ : `src/RacingGame.Host/Session/EngineLaunch.cs`, `EngineSession.cs`, `src/RacingGame.Launcher/` (choix du moteur, réglages du launcher : grep `EngineLaunchSettings`), `tools/unreal/find-unreal.ps1` (règle à reproduire), `src/RacingGame.Physics.Headless/OptionsScenarios.cs` (`moteur Unreal`).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=options : moteur|options : lancement|frontière|architecture` ; fin de prompt : mêmes scénarios, build du launcher, launcher lancé une fois et partie Unreal démarrée (commandes dans le compte rendu ; Unreal absent : signalé).
- Critère de sortie : `options : moteur Unreal` vert ; « frontière : launcher » vert.
