# Prompt 04 — Train roulant, direction, crevaisons

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-specs.md](contrat-specs.md), [contrat-etat.md](contrat-etat.md).

- **Objectif** : un choc de roue fausse ou casse la géométrie, la voiture tire d'un côté, le volant se décentre au retour de force, un pneu peut fuir ou éclater.
- **Modèle**
  - Impulsions des zones de coin (`frontLeft` → roue 0, etc. ; `left` / `right` réparties sur les deux roues du côté selon le bras de levier X) et charge normale des pneus.
  - Résultats : `ToeOffsetRad`, `CamberOffsetRad`, `BrokenWheelMask` (rupture → `brokenToeRad` / `brokenCamberRad`), `RackOffsetRad` (roues avant, borné), `TireLeakBarPerSecond`.
- **Application en `Full`** au pas suivant
  - Décalages ajoutés au pincement et au carrossage calculés dans `VehicleSimulator.Steering.cs`. L'arrière a lui aussi ses décalages : vérifier le chemin du carrossage statique arrière.
  - `RackOffsetRad` ajouté à l'angle des roues avant, pas à l'angle du volant.
  - Fuite : la pression du pneu diminue jusqu'à la pression atmosphérique. Vérifier d'abord comment la pression est calculée (thermique ou état) et l'énoncer avant de modifier.
- **Effets attendus sans code spécifique** : dérive à volant droit, couple au volant asymétrique, angles publiés (`WheelSteeringAnglesRad`, `WheelCamberAnglesRad`) qui montrent la roue faussée.
- **Scénarios** (« Dégâts »)
  - Coin avant gauche contre un mur à 40 km/h, puis ligne droite volant fixe : lacet non nul du bon côté et couple au volant moyen non nul.
  - Rupture au-delà du seuil.
  - Vibreurs : aucun décalage (reprise du tour du prompt 03).
  - Fuite lente : la pression baisse au taux attendu.
  - `VisualOnly` : trajectoire inchangée.
  - « Empreinte dégâts » régénérée et justifiée dans le commit.
- **Doc** : section « Train roulant et pneus » de `docs/degats.md`, et `docs/force-feedback.md` (volant décentré).
- **Essais matériels restants** à lister : sensation au Moza R12 après un choc.
