# Prompt 03 — Lecture des axes rapides par le pilote

Modèle : Sonnet, thinking high (threads, 0 allocation, rejeu)

Contrats à lire : [contrat-axes.md](contrat-axes.md).

- **Objectif et périmètre** : section « Lecture » du contrat dans `ConfiguredDriver` : `AttachFastAxes`, `FastAxisMaxAgeSeconds`, substitution des axes analogiques. Le worker n'est pas touché ici.
- **Fichiers de départ** :
  - `src/RacingGame.Session/Driving/ConfiguredDriver.cs` : champs l.17-33 ; `Capture` l.72-~110 (verrou, génération) ; `GetCommand` l.130-~250, dont le contrôle `_controls.Enabled` l.146 et la lecture `_controls.Throttle` et `_controls.Brake` l.155-156 ; chercher dans la même méthode les lectures de `Steering` et `Clutch`.
  - `src/RacingGame.Physics.Headless/PilotLoopScenarios.cs` (prompts 01 et 02).
- **Nouveaux scénarios**, dans `PilotLoopScenarios.cs` :
  - `boucle pilote : retard des axes rapides`, en `RunIsolated` (à ajouter à `$expectedIsolated` de `tools/verify.ps1`) : le montage du prompt 01, plus un thread producteur qui publie `FastAxes` à 1 kHz avec l'axe `0,05 · s(t)` et la génération capturée. p99 ≤ 3 ms, maximum ≤ 5 ms, y compris avec le thread image bloqué 100 ms.
  - `axes rapides : priorités` :
    - `DigitalSteering` vrai : la valeur capturée l'emporte ;
    - génération différente ou âge > 20 ms : valeur capturée ;
    - `Valid` sans `Brake` : frein capturé ;
    - aucun canal attaché : sortie identique au bit à celle sans le prompt (comparer 2 000 commandes) ;
    - 0 octet par `GetCommand`.
- Ne pas modifier le scénario du prompt 01 ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** : `RG_ONLY=boucle pilote|axes rapides|Replay|DrivingScenarios` ; fin de prompt : headless complet.
- **Critère de sortie** : scénarios verts, empreintes du solveur inchangées.
