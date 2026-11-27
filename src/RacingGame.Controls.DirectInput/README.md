# RacingGame.Controls.DirectInput

Ce projet regroupe l’adaptateur matériel DirectInput et le runtime FFB, sans dépendance à Godot. `DirectInputWheelService` énumère et lit les périphériques, et pilote leur actionneur FFB sur son worker propriétaire. `ForceFeedbackRuntime` traite les publications FFB et fournit aussi un worker simulé utilisable sans fenêtre ni périphérique.

Le projet cible .NET 10 et dépend de `RacingGame.Controls`, `RacingGame.ForceFeedback` et `RacingGame.Session`. Le service matériel, les appels natifs DirectInput 8, la fenêtre et la cadence réelle sont spécifiques à Windows; le mode `native: false` fonctionne en headless sur les plateformes .NET prises en charge.

Le scénario `DirectInputRuntimeScenarios.VerifySimulatedLifecycle` du projet `RacingGame.Physics.Headless` contrôle le worker simulé, la publication de son statut et son arrêt après `Dispose`. La détection d’une base, le signe et la cadence effective du retour de force doivent aussi être contrôlés sur le matériel Windows ciblé.
