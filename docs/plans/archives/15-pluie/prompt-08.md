# Prompt 08 — Pare-brise : eau et frottement des balais

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pare-brise.md](contrat-pare-brise.md).

**But.** Modèle pur de l'eau sur le pare-brise, effacée par les balais, et frottement des balais qui dépend de la vitre.

**Fichiers.** Nouveaux : `src/RacingGame.Physics/Presentation/WindscreenWater.cs`, `src/RacingGame.Physics.Headless/WindscreenScenarios.cs`. Modifiés : `Presentation/WiperSystem.cs` (`WiperFrictionSpecs`, humidité par balai), `Configuration/VehicleWipersConfiguration.cs` et `vehicle.schema.json` (champs mouillés facultatifs), l'appelant de `WiperSystem.Step` (grep). Existants à garder verts : `WiperScenarios`, `WiperSystemScenarios`, `WiperAudioScenarios`.

**Travail.**
1. `WindscreenWater` selon le contrat. Un secteur est effacé quand l'angle du balai le traverse entre deux pas (pas seulement quand il s'y trouve).
2. Au-delà de `BlowOffSpeedMps`, la couverture hors zone balayée diminue et `FlowDirectionGlass` pointe vers le haut ; sous cette vitesse, les gouttes descendent.
3. `WiperSystem` : frottement interpolé selon `WetnessUnderBlade` ; humidité 0 par défaut.

**Scénarios (`WindscreenScenarios.cs`).**
- Sans pluie : couverture nulle et constante ; sous 20 mm/h à l'arrêt, couverture hors zone balayée > 0,8 après 60 s.
- Balais en vitesse rapide sous 20 mm/h : couverture moyenne de la zone balayée < 0,3 ; balais arrêtés : > 0,8.
- Couple moteur moyen d'un cycle : vitre mouillée au moins 30 % sous la vitre sèche ; humidité 0 → couple identique au bit près à l'actuel.
- Balai sur vitre qui sèche : l'humidité sous le balai repasse sous 0,2 en moins de `DryingSeconds` · 2.
- 0 octet alloué par `Step`.

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : `src/RacingGame.Audio/README.md` section essuie-glaces (vitre mouillée), README physique (`Presentation/`).

**Hors périmètre.** Rendu (prompt 09), son de la pluie (prompt 10).
