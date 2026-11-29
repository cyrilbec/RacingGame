# Prompt 15 — Contrôles : calibration et retour de force

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : `HostControls` (calibration, panneau et graphe de retour de force, essai du menu) ; plus aucune référence à `RacingGame.ForceFeedback`, `RacingGame.Controls` ni `Controls.DirectInput` dans les écrans.
  - Tests d'abord : « frontière : équivalence entrées calibration et FFB » : un balayage de calibration scripté (relevés d'un périphérique simulé) et un réglage de gain, plafond, essai de couple produisent les mêmes valeurs dans `ControlsService` et `ForceFeedbackRuntime` que la séquence directe ; la télémétrie FFB publiée par la façade (`ForceFeedbackTelemetryView`, DTO jumeau) égale `ForceFeedbackTelemetry` champ à champ ; lecture sans allocation.
  - L'hôte transmet la télémétrie à chaque image dans un bloc relu par `HostControls.Feedback` (lecture, pas `FrameView` : donnée d'écran de réglage, pas de rendu) ; ne rien changer à la cadence du FFB (360 Hz par défaut) ni à ses threads.
  - Migrer `ControlsScreen.Feedback.cs` et les autres partiels de calibration, `ForceFeedbackPanel.cs`, `ForceFeedbackGraph.cs`, `ControlsHost.cs` (reste).
- Fichiers de départ : `src/RacingGame.Client/Gameplay/ForceFeedbackPanel.cs`, `src/RacingGame.Client/Gameplay/ForceFeedbackGraph.cs`, `src/RacingGame.Client/ControlsUi/ControlsScreen.Feedback.cs`, `src/RacingGame.Host/ControlsService.cs`, `src/RacingGame.ForceFeedback/ForceFeedbackTelemetry.cs`, `src/RacingGame.Host/HostControls*.cs` (prompt 14).
- Fréquences par défaut des moteurs temps réel inchangées ; un écart se corrige à la source, jamais par une tolérance.
- Cliquet : retirer les lignes `…|ForceFeedback` et `…|Controls` des fichiers migrés.
- Scénarios d'itération : `RG_ONLY=frontière|host|commandes|retour de force` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, empreinte inchangée, FFB à ses fréquences (scénarios existants de cadence verts), aucun verrou ajouté. — essai matériel à lister pour la finalisation (volant Moza R12 V2 : gain, plafond, essai du menu).
