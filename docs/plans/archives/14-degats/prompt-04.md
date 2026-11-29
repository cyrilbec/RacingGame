# Prompt 04 — Train roulant, direction, crevaisons

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-specs.md](contrat-specs.md), [contrat-etat.md](contrat-etat.md).

- **Objectif** : un choc de roue fausse ou casse la géométrie, la voiture tire d'un côté, le volant se décentre au retour de force, un pneu peut fuir ou éclater.
- **Fichiers de départ** : sortie de `SuspensionKinematics` telle qu'intégrée par le plan 08 (pincement, carrossage, crémaillère) ; à défaut `Physics/VehicleSimulator.Steering.cs` (`GetInwardCamber`, pincement et carrossage ~l.82-87). Pression : `Physics/TireSpatialState.cs` ~l.129, recalculée à chaque pas depuis la température de carcasse (gaz parfait, bornée 0,5–5 bar).
- **Modèle**
  - Impulsions des zones de coin (`frontLeft` → roue 0, etc. ; `left` / `right` réparties sur les deux roues du côté selon le bras de levier X) et charge normale des pneus.
  - Résultats : `ToeOffsetRad`, `CamberOffsetRad`, `BrokenWheelMask` (rupture → `brokenToeRad` / `brokenCamberRad`), `RackOffsetRad` (roues avant, borné), `TireLeakBarPerSecond`.
- **Application en `Full`** au pas suivant
  - Décalages ajoutés au pincement et au carrossage en sortie de la cinématique (avant et arrière).
  - `RackOffsetRad` ajouté à l'angle des roues avant (ou converti en course de crémaillère si le plan 08 braque par la crémaillère), pas à l'angle du volant.
  - Fuite : la pression étant recalculée depuis la température, la fuite agit par un facteur de masse d'air par roue (état préalloué, `Reset`) appliqué à `NominalPressureBar` ; la pression tend vers la pression atmosphérique. Énoncer ce choix avant de modifier.
- **Effets attendus sans code spécifique** : dérive à volant droit, couple au volant asymétrique, angles publiés (`WheelSteeringAnglesRad`, `WheelCamberAnglesRad`) qui montrent la roue faussée.
- **Scénarios** (« Dégâts »)
  - Coin avant gauche contre un mur à 40 km/h, puis ligne droite volant fixe : lacet non nul du bon côté et couple au volant moyen non nul.
  - Rupture au-delà du seuil.
  - Vibreurs : aucun décalage (reprise du tour du prompt 03).
  - Fuite lente : la pression baisse au taux attendu.
  - `VisualOnly` : trajectoire inchangée.
  - « Empreinte dégâts » régénérée et justifiée dans le commit.
- **Scénarios d'itération** : `RG_ONLY=Dégâts|Empreinte du solveur|volant`.
- **Doc** : section « Train roulant et pneus » de `docs/degats.md`, et `docs/force-feedback.md` (volant décentré).
- **Essais matériels restants** à lister : sensation au Moza R12 après un choc.
