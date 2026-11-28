# Contexte

- Existant : `RealtimeLoopMetrics` (`AchievedHz`, `AchievedBatchHz`, retards, publication→envoi) via `ControlsHost.LoopMetrics`, déjà affiché en texte dans `ForceFeedbackPanel` (~l.245). Le HUD le réutilise pour physique et lots, sans le dupliquer.
- Manquent : fréquence d'envoi FFB réelle (`ForceFeedbackRuntime.Tick`), sondage des entrées (worker de `DirectInputWheelService`), rendu (`_Process`), mise à jour FMOD Studio (`AudioRuntime.Update`), callback DSP FMOD.
- `MinimalHud` (CanvasLayer) accueille l'affichage ; `docs/ARCHITECTURE.md` « Threads » liste les composants.
- Conflit possible avec le plan 10 : `ForceFeedbackRate`, noms de threads, statut « FFB envoyé … Hz ». Merger après lui.
- Décision : un seul `RateCounter` générique (compteur de ticks + fenêtre de 1 s) plutôt qu'un cas par composant.
