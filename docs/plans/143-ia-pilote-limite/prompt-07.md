# Prompt 07 — Pluie et banc à 31 IA

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parts.md](contrat-parts.md) (§ 1, 4, 6 et 7), [contrat-scenarios.md](contrat-scenarios.md) (conditions communes, L8, L9, B1).

- Objectif et périmètre : l'eau agit sur μ et sur le plafond de vitesse ; `WetValidated` décide du pilote sous la pluie ; l'outil `--ai-limit` fait son relais de pluie ; le banc mesure 31 IA à la limite.
- Poussée hybride sous adhérence réduite : dans `LimitProfile.Propagate`, `boost` s'ajoute après le plafond `grip × D`. À `grip < 1`, plafonner la somme : `min(gaz + boost, grip × D)`. Rien ne change à `grip = 1`. Adapter en conséquence la partie « boost » de `Throttle_is_held_by_power_at_speed_and_boost_adds` : le gain se voit à haute vitesse, pas au plafond d'adhérence.
- Pneus qui restent froids : `μ_f` tend vers 1 en `D_f` mètres, ce qui est faux pour une voiture qui se stabilise sous sa fenêtre (IndyCar à Sebring, 20 °C, parts 0,8 / 0,6). Mesurer pour les 4 voitures la température stabilisée (moins de 1 °C par tour) et l'adhérence qu'elle laisse, à ce rythme et au niveau 100. `μ_f` tend alors vers ce palier, par voiture, au lieu de 1. `PneusFroids` devient : chaque pneu atteint sa fenêtre ou son palier avant `D_f`, et `μ_f` ne dépasse jamais l'adhérence thermique mesurée de plus de 0,01. Aucun manifeste modifié.
- Hybride sans réglage importé : `AiLimitGenerator` et le cran 2 de `AiLineSource.ResolveLimit` partent de 245 kJ par tour pour une voiture à hybride, 0 pour les autres. Le garder si le relais est valide et plus rapide, sinon 0.
- Fichiers de départ : `src/RacingGame.AI/WetGripField.cs` (`WetGripField.Refresh`, `WetGripField.Grip`, `WetGripField.SpeedCap`), `src/RacingGame.AI/AiDriver.cs` (`BindTrackState`, `BindsWetGrip`), `src/RacingGame.AI/AiDriver.Limit.cs`, `src/RacingGame.AI/Limit/LimitControl.cs`, `src/RacingGame.Race.Server/AiRoster.cs` (`AiRoster.Factory`), `src/RacingGame.Harness/IaRythmeScenarios.cs` (`WetStint`), `src/RacingGame.Harness/AiLimitGenerator.cs`, `src/RacingGame.Harness/AdversairesScenarios.cs` (`CircuitLoad`), `tests/RacingGame.Bench/Mesures/ParcGrilleMixte.cs` (`ComposePack`), `tests/RacingGame.Bench/Mesures/RealtimeBench.cs`, `tests/RacingGame.Bench/Ports/RealtimeAdversaireTests.cs`.
- Pluie :
  - tests `unit` d'abord, dans `tests/RacingGame.AI.Tests/Limite/LimitWetTests.cs` : `μ_e` sur 150 m, y compris au passage du nœud zéro ; plafond propagé vers l'arrière, cas écrit à la main ; piste sèche liée : commandes identiques au bit ;
  - L8 sur les deux couples. En cas d'échec après réglage des seules constantes du § 7 (150 m et part de freinage de 0,5), livrer `WetValidated` faux et vérifier que `AiRoster` rend le pilote historique. Ce n'est pas un blocage ; le compte rendu donne la raison ;
  - L9.
- Banc :
  - disposition « limite » de `CircuitLoad` à 1 000 et 2 000 Hz : pilotes de `AiRoster` sur les deux couples livrés, 0 octet ;
  - même grille dans `RealtimeBench`, sur le sec et sous la pluie ;
  - relever µs par lot contre la disposition « course » actuelle. Machine au repos, un fichier à la fois ; confirmer tout `AVERT` par un second passage.
- Le pilote change sous la pluie seulement : augmenter `Pilot`, mettre à jour le test de garde, puis relancer `--ai-limit --import` pour les deux couples.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only LimitWet` ; `-Palier reference -Only IaLimite` ; `-Palier reference -Only LimitLong` ; `-Palier bench -Only RealtimeAdversaire` ; `-Palier bench -Only RealtimeBench`.
- Critère de sortie : L8 et L9 passent, avec l'un ou l'autre pilote ; B1 à 0 octet et sans `AVERT`.
