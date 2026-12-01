# Chantier « FFB remplaçable » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-30)

- **Symptôme** : le traitement FFB ne se remplace pas. `ForceFeedbackProcessor` est une classe `sealed` créée en dur (`new`) par `ForceFeedbackRuntime` (`Controls.DirectInput`, ~l.188). Le runtime, générique à 90 %, vit dans le projet DirectInput et crée lui-même `DirectInputWheelService`. Les autres moteurs (solveur, audio) ont un point d'extension, pas le FFB.
- **Besoin** : propreté de l'architecture (choix de l'utilisateur), sans usage prévu à court terme.
- **Réussi si (mesure)** : (1) un processeur factice, enregistré dans un catalogue, est appelé par le runtime à la place du processeur physique (scénarios headless) ; (2) `ForceFeedbackRuntime` ne référence plus `RacingGame.Controls.DirectInput` (il est dans `RacingGame.Controls`) ; (3) scénarios FFB existants inchangés et verts (pureté, traitement, cadence, runtime) ; (4) empreinte du solveur inchangée.
- **Réussi si (essai en jeu)** : Porsche, circuit par défaut, Moza R12 V2 : F8 affiche le choix du traitement (« Physique »), le ressenti est identique à `main`, l'essai du menu fonctionne.
- **Priorité** : comportement identique avant la durée du chantier.
- **Hors périmètre** : `RacingGame.Host.Platform`, la référence `Host → Controls.DirectInput`, `HostControls` (plan 23) ; le solveur ; les cadences ; un second traitement de production.

## Faits établis (2026-11-30, trois Explore Haiku et lectures ciblées)

- Runtime : générique sauf `SelectOutput` (~l.252, branche matériel), les messages `OutputIssue` et le type `DirectInputWheelService` en paramètre de `Tick`, `Preview`, `FinishTest`. Le thread simulé utilise `WindowsWheelPlatform.CadenceTimer` (P/Invoke, interdit hors `Session`, `Audio.Fmod`, `Controls.DirectInput`) : il passe tel quel dans `Session`.
- Membres du matériel lus par le runtime : `SelectOutput(DeviceIdentity?, int?, long, bool)`, `ReleaseOutput`, `OutputIssue`, plus `IForceFeedbackOutput`. Le service est aussi le backend d'entrée (`ControlsService` ~l.394, `InputStatus` ~l.105).
- `ControlsService` (Host, ~l.91) construit le runtime ; le panneau F8 écrit par `ControlsHost.SetFeedbackSettings` → `ControlsService.SetFeedbackSettings` (~l.331), sauvegarde différée (`FlushGain`).
- `ProfileFfb` (`Controls/ControlProfile.cs` ~l.21) : `Mode`, `Settings`, `LowForceTest`, `Gain`, `Device`, `ActuatorCode`. JSON `controls-profiles.json`, migration `ProfileStore.MigrateForceFeedback` (~l.61).
- Le processeur est instancié directement par une dizaine de scénarios headless : ils restent valides, la classe ne change pas de nom.
- Le plan 22 (non commencé) réserve un plan 23 pour `HostControls` et `Host.Platform` ; `frontiere-acces.txt` n'existe pas encore.

## Options

| Option | Décision |
|---|---|
| A. Interface et fabrique seules, runtime laissé dans DirectInput | Écartée : l'orchestration reste liée au matériel, le remplacement d'une base ou d'un traitement passe encore par DirectInput |
| B. Interface, catalogue, runtime déplacé dans `Controls` avec matériel injecté, choix dans F8 | **Retenue** (5 prompts + finalisation) |
| C. B plus injection du backend natif dans l'hôte | Reportée au plan 23 : recoupe `Host.Platform` et le plan 22 (`GameHost`, `ControlsService`) |

## Décisions

- 2026-11-30 : catalogue de production à une entrée (« physique ») : tout autre traitement de série (effets, compression) violerait « physique pure ». F8 affiche donc une liste d'une entrée ; le mécanisme sert aux essais et aux intégrateurs.
- 2026-11-30 : les réglages restent `ForceFeedbackSettings` communs ; un traitement déclare seulement s'il utilise les curseurs de mélange (`UsesMixSettings`), F8 les masque sinon.
- 2026-11-30 : `CadenceTimer` déplacé dans `Session` (code identique) pour garder le code natif dans les projets autorisés.
- 2026-11-30 : `ControlsService` garde la création du matériel DirectInput (`native ? DirectInputWheelService.Create : null`) jusqu'au plan 23.

## Pré-mortem

- Régression de propriété des threads (worker DirectInput) : scénarios runtime inchangés, revue (prompt 05), essai Moza.
- Anciens profils illisibles : scénario JSON sans clé `processor` et avec un identifiant inconnu.
- Conflit avec le plan 22 s'il est exécuté avant : règle commune sur les accès du client.
