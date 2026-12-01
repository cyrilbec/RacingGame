# Chantier « FFB remplaçable » — index

Orchestrateur : Haiku, thinking low

Objectif : le traitement FFB devient un point d'extension (`IForceFeedbackProcessor`, catalogue, choix dans F8) et son orchestration quitte `Controls.DirectInput` (matériel injecté). Comportement identique au bit pour le traitement par défaut.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 24-ffb-remplacable

## Règles communes

- Traitement par défaut identique : `ForceFeedbackProcessor` ne change que par sa déclaration d'interface ; scénarios FFB et runtime existants intouchables (valeurs et seuils).
- Hors périmètre : `Host.Platform`, référence `Host → Controls.DirectInput`, `HostControls` (plan 23) ; solveur ; cadences.
- Threads : aucun verrou ajouté, aucune allocation nouvelle par traitement FFB ; le worker DirectInput reste propriétaire du périphérique.
- Validation : règle de `AGENTS.md` sans exception.

## Contrats figés

- [contrat-processeur.md](contrat-processeur.md) : interface, fabrique, catalogue, champ de profil, câblage du runtime et de l'hôte.
- [contrat-materiel.md](contrat-materiel.md) : `CadenceTimer` dans `Session`, `IForceFeedbackHardware`, runtime déplacé dans `Controls`.

## Acquis

- Prompt 01 : `IForceFeedbackProcessor`, `ForceFeedbackProcessorDescriptor`/`Factory` et `ForceFeedbackProcessorCatalog` (Physical « physique », Register, Resolve avec repli) ajoutés ; `ForceFeedbackProcessor` implémente l'interface sans changement de comportement.
- Prompt 01 : scénario « FFB : processeur remplaçable » vert ; 4 échecs headless préexistants (assets audio et empreintes véhicules absents du worktree), non corrigés.
- Prompt 02 : `CadenceTimer` dans `Session` ; `IForceFeedbackHardware`, `ForceFeedbackHardwareContext` et `ForceFeedbackHardwareFactory` dans `Controls`, avec `DirectInputWheelService.Create`.
- Prompt 02 : `ForceFeedbackRuntime` dans `RacingGame.Controls` (fabrique de matériel `null` ou non, `Hardware`, `HasHardware`), comportement identique.
- Prompt 03 : `ProfileFfb.Processor` (défaut « physique », identifiant inconnu conservé puis résolu en Physical) ; `ForceFeedbackRuntime` reçoit le catalogue et recrée le processeur quand le descripteur résolu change.
- Prompt 03 : `ControlsServiceOptions.Processors`, `HostOptions.ForceFeedbackProcessors`, `ControlsService.SetFeedbackProcessor` et `FeedbackProcessors` ajoutés ; scénario « processeur injecté » vert.
- Prompt 04 : liste « Traitement » dans F8 (`ForceFeedbackPanel`, alimentée par `ControlsHost.FeedbackProcessors`, `SetFeedbackProcessor`) ; curseurs de mélange masqués si le traitement ne les utilise pas ; identifiant inconnu affiché « Physique ».
- Prompt 04 : build client OK ; scénarios « processeur injecté » et « architecture » verts.
- Prompt 05 : revue du diff conforme aux contrats (défaut identique, threads, zéro allocation par `Tick`, `CadenceTimer`, JSON) ; retouches : BOM de `ControlProfile.cs`, commentaire de `ControlsService.cs`.
- Prompt 05 : scénarios processeur, runtime DirectInput, traitement, pureté et architecture verts ; mêmes 4 échecs headless préexistants.

## Prompts

- [Prompt 01 — Interface et catalogue de processeurs](prompt-01.md) — Fait
- [Prompt 02 — Runtime dans Controls, matériel injecté](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Catalogue dans le runtime et le profil](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Choix du traitement dans F8](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Revue du diff](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Finalisation](prompt-06.md) — Fait — dépend de 05 — essai en jeu non réalisé (demande de l’utilisateur)
