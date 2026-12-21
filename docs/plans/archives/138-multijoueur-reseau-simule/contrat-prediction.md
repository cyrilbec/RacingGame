# Contrat — prédiction des voitures distantes et réseau simulé en jeu

Repère monde ISO 8855 (z vers le haut, lacet autour de z), unités SI. Aucune allocation après la construction.

## 1. Commandes publiées par les IA

`AiWorld.PostStates` remplit `CarControls` de chaque IA avec la dernière commande de son pilote : `Throttle01 = Throttle`, `Brake01 = Brake`, `Clutch01 = Clutch`, `SteerRoadWheelRad` = moyenne des braquages des deux roues avant (`Appearance.WheelSteerRad.X` et `.Y`). Le joueur remplit `SteerRoadWheelRad` de la même façon dans `PostPlayerState`. La physique n'en dépend pas.

## 2. Prédicteur (`src/RacingGame.Session/Race/RemoteCarPredictor.cs`)

Par voiture distante. Entrées : la suite des échantillons reçus `(step_k, VehicleState_k, CarAppearance_k, CarControls_k)`, au centre de masse comme `RemoteCarBody.SetSample`. Sortie : `Predict(step, out position, out orientation, out velocity, out angularVelocity)`.

Grandeurs dérivées à chaque échantillon k (`Δt_k = (step_k − step_{k−1})·dt`, ignorées si `Δt_k ≤ 0` ou `> 0,25 s`) :
- vitesse au sol `s_k = |v_k,xy|`, cap `ψ_k = atan2(v_k.y, v_k.x)` si `s_k > 1 m/s`, sinon le lacet de l'orientation ;
- accélération longitudinale `a_k = (s_k − s_{k−1})/Δt_k`, filtrée `ā = 0,5·ā + 0,5·a_k` ;
- lacet `ω_k = angularVelocity_k.z`.

Modèles, horizon `τ = (step − step_k)·dt`, intégration par sous-pas de 5 ms au plus (sans allocation) :
- **M0 (vitesse constante)** : le comportement actuel de `RemoteCarBody.PredictTo`.
- **M1 (virage et accélération constants)** : `s(t) = max(0, s_k + ā·t)`, `ψ(t) = ψ_k + ω_k·t`, `ẋ = s·cos ψ`, `ẏ = s·sin ψ`, `z(t) = z_k + v_k.z·t` ; orientation = orientation_k tournée de `ω_k·t` autour de z ; vitesse prédite `(s cos ψ, s sin ψ, v_k.z)`.
- **M2 (M1 + lacet commandé par le braquage)** : `δ = CarControls_k.SteerRoadWheelRad`. Gain appris `g` (1/m) : si `|s_k·δ| > 0,5`, `g ← g + (ω_k/(s_k·δ) − g)·min(1, Δt_k / 2 s)` ; `g` borné à [0 ; 2/2,5] ; valeur initiale `1/2,5`. Lacet visé `ω* = g·s(t)·δ`, `ω(t) = ω* + (ω_k − ω*)·e^{−t/0,15 s}` ; le reste comme M1.

**Choix du modèle** (prompt 04, une fois, par le scénario du § 4) : celui de M1 et M2 qui a le plus petit écart maximal ; à 2 cm près, M1. Le modèle retenu est une constante (`RemoteCarPredictor.Model`) ; M0 reste pour la comparaison.

## 3. Correction lissée et affichage

- Pose affichée = pose prédite au pas courant + décalage `(Δp, Δq)`.
- À chaque nouvel échantillon, pour que la pose affichée reste continue : `Δp ← affichée_avant − prédite_après` au pas courant ; `Δq ← q_affichée_avant · conj(q_prédite_après)` (la pose affichée avant contient déjà l'ancien décalage ; révision du 2026-12-20, la première rédaction le comptait deux fois).
- Décroissance par pas : facteur `λ = e^{−dt/0,15 s}` ; `Δp ← λ·Δp` ; `Δq ← slerp(identité, Δq, λ)`.
- `|Δp| > 3 m` après un échantillon : décalage remis à zéro (saut assumé, compté dans `Snaps`).
- **Contacts** : `RemoteCarBody.PredictTo` utilise la pose **prédite sans décalage** (plus les impulsions en vol, inchangé). **Affichage** : `RemoteCarSet.Fill` publie la pose **affichée** et la vitesse prédite.
- **Sans conditions réseau** (`NetworkConditions.None`), `RemoteCarSet` et `RemoteCarBody` gardent leur comportement actuel au bit près : le prédicteur n'est pas créé.

## 4. Scénario de prédiction (`src/RacingGame.Harness/PredictionScenarios.cs`, test `tests/RacingGame.Reference.Tests/Multijoueur/PredictionTests.cs`)

1. Trace : une session seule, Sebring, `2024_porsche_992_gt3_r`, pilotée par `AiDriver` (`OpponentPace` 0,8), 1 000 Hz, piste sèche, 150 s ; on garde `VehicleState`, `CarAppearance` et `CarControls` de chaque pas.
2. Rejeu : la trace passe par `SimulatedNetwork` (`Reference`) du serveur vers un client, `ManualClock` = pas·1 000 µs des deux côtés ; le client nourrit un `RemoteCarPredictor` et la correction lissée.
3. Mesure, de 5 s à 150 s : écart horizontal entre la position affichée au pas n et la vraie position au pas n ; maximum, 99ᵉ centile ; écart de lacet maximal (degrés) ; pour M0, M1 et M2.
4. Critère : écart maximal du modèle retenu < 0,5 m. Sinon `Bloqué (échec : prédiction <max> m pour M1, <max> m pour M2)` : l'utilisateur décide.

Cas unitaires (`tests/RacingGame.Session.Tests/RemoteCarPredictorTests.cs`) :
- M1, `s = 50`, `ā = 0`, `ω = 0`, cap 0 : à `τ = 0,1 s`, position `(5, 0)` à 1e-4 m.
- M1, `s = 50`, `ω = 0,5 rad/s` : à `τ = 0,2 s`, position `(R sin(0,1), R(1 − cos(0,1)))` avec `R = 100` m, à 1e-3 m.
- M1, `s = 10`, `ā = −20` : à `τ = 1 s`, `s = 0` et position `(2,5, 0)` (arrêt à 0,5 s), à 1e-3 m.
- Lissage : saut de 1 m à l'échantillon, 150 ms plus tard le décalage vaut `e^{−1}` m à 1e-3 près.

## 5. Réseau simulé en jeu (options du launcher)

- Options génériques de `OptionCatalog.Session` : `session.netLatencyMs` (entier, 0 à 300, défaut 0) et `session.netLossPercent` (entier, 0 à 10, défaut 0), avec leur aide dans `OptionHelp.cs`.
- Chaîne, comme `session.raceLaps` : `SessionRequest` → `HostOptionsMapping` → `HostOptions` → `GameHost.Compose` → `SessionCompositionRequest` → `RaceCompositionContext.Network` (`NetworkConditions`, défaut `None`).
- Conditions : `LatencyMs = netLatencyMs`, `JitterMs = netLatencyMs / 5`, `LossRate = netLossPercent / 100`, `StateRateHz = 60`, `Seed = Reference.Seed`. Les deux options à 0 : `None`.
- `LocalRaceComposer.Attach` : `None` → `InMemoryRaceLink` comme aujourd'hui ; sinon `SimulatedNetwork` avec un `ManualClock` commun, et un serveur enveloppé (`SimulatedLocalServer`, qui implémente les mêmes interfaces que `RaceServer` côté session) :
  - `AdvanceStep(step)` : `clock = µ(step)`, `Bypass = false`, `inner.AdvanceStep(step)`, puis `clock = µ(step + 1)` ;
  - `Reset` et `Republish` : `Bypass = true` le temps de l'appel et jusqu'au prochain `AdvanceStep` (la session lit les voitures sur la grille dès son `Reset`) ;
  - `µ(step) = step · 1e6 / Hz`.
- Test (`tests/RacingGame.Host.Tests`, à côté des tests de `session.raceLaps`) : les deux options vont du catalogue à `RaceCompositionContext.Network` ; à 0, `IsNone`.
