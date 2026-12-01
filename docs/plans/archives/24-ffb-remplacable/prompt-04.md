# Prompt 04 — Choix du traitement dans F8

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-processeur.md](contrat-processeur.md).

- Objectif et périmètre : dans le panneau F8, une liste « Traitement » au-dessus des curseurs de mélange, alimentée par `ControlsService.FeedbackProcessors`, sélection courante = `Processor` du profil actif (résolu : identifiant inconnu affiché comme « Physique »). Changer d'entrée appelle `SetFeedbackProcessor`. Les curseurs de mélange (`AddMix`) sont masqués quand l'entrée a `UsesMixSettings == false`. Avec une seule entrée, la liste reste visible et désactivée.
- Fichiers de départ : `src/RacingGame.Client/Gameplay/ForceFeedbackPanel.cs` (`_Ready` ~l.36-104, `AddMix` ~l.163, listes de fréquence comme modèle d'`OptionButton`) ; `src/RacingGame.Client/Controls/ControlsHost.cs` (`SetFeedbackSettings` ~l.109 : ajouter `SetFeedbackProcessor(string)` et `FeedbackProcessors` sur le même modèle).
- Frontière client : n'exposer au client que des types primitifs (`string`, `bool`, tuples) par `ControlsHost`. Si `src/RacingGame.Client/frontiere-acces.txt` existe (plan 22 avancé), n'y ajouter aucune ligne : les nouveaux accès passent par `ControlsHost` seul.
- Ne pas modifier les scénarios existants ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=processeur injecté|architecture` ; build du client (`dotnet build src/RacingGame.Client -c Release`, code de retour seul) ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : client compilé, scénarios verts. Essai en jeu (F8 : liste « Traitement », curseurs visibles) listé dans le compte rendu comme vérification restante.
