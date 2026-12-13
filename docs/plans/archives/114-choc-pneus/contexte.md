# Contexte — choc réaliste contre les pneus de bord de piste

Jamais lu par un prompt. Fiche d'origine : [../etudes/cadrage-choc-pneus-bord-de-piste.md](../etudes/cadrage-choc-pneus-bord-de-piste.md).

## Fiche de cadrage

- Symptôme : au choc contre une pile de pneus, arrêt trop brutal, rebond trop sec, pneus immobiles. Impression en jeu, non mesurée.
- Réussi si : scénario `ChocPneus` (frontal 28 m/s, Porsche 992, 2 000 Hz) dans les plages de [contrat-scenario-choc.md](contrat-scenario-choc.md) ; option coupée identique au bit ; banc 2 000 Hz sans `AVERT` sur les 4 circuits. Essai en jeu : Sebring, frontal ~100 km/h contre une pile de pneus : décélération progressive, pas de rebond sec.
- Priorité : fidélité physique, puis ressenti, puis CPU.
- Hors périmètre : pneus mobiles (option B, après ce plan), choc latéral en glisse, dégâts carrosserie, sons, rendu de la compression, FFB matériel, clients (aucun changement de contrat de frontière).

## Constats (exploration du 2026-12-11)

- Modèle actuel (`TireBarrierDefinition`, `PhysicsSession.TireBarriers.cs`) : courbe force-compression par morceaux, amortissement 45 000 N·s/m en compression, 10 000 en retour, retour libre `c·exp(-dt/0,25 s)`, course 1,07 m, aucune branche de déchargement distincte.
- Cause probable du choc brutal : à 28 m/s, l'amortisseur seul donne ~1,26 MN (~90 g sur 1 400 kg) dès le contact. Cause du rebond : déchargement sur la courbe de charge, qui rend l'énergie stockée.
- Capacité : la courbe Sebring stocke ~50 kJ sur 1,07 m, contre ~540 kJ d'énergie cinétique à 28 m/s ; le reste part dans la butée rigide. Dissiper 50 % sur 1,07 m demande ~250 kN de force moyenne (~18 g) : tenable sous 50 g de pic avec une courbe plus raide.
- Sebring n'a qu'une barrière liée (`sebring-tires-5418`, segment 242, lien manuel du lot). Les segments candidats existent déjà dans `detect()` du générateur ; le lien est manuel. `obstacles.json` n'identifie pas les pneus.
- Le banc 2 000 Hz ne vise pas de circuit ; le plan 113 lui ajoute `--stage`.
- 2026-12-12, hors plan : le contrat natif est passé à l'API 26 (`rg_trackside_binding` à 88 octets, avec `visual_origin_offset_m`, `local_offset_m`, `half_size_m` et `reserved_tail`). Unreal suit les mobiles de famille 2 (`ARacingTracksideMotion`), pas les barrières de pneus (famille 1), toujours statiques dans Unreal. La règle « aucun changement de contrat » de ce plan s'applique à partir de cette version. Détail : contexte du plan 113, « Travail hors plan ».

## Référence du domaine et sources

- Barrière de pneus : ressort non linéaire progressif avec hystérésis (déchargement bien plus raide que la charge), énergie restituée faible. Modèle retenu : déchargement linéaire dont l'énergie restituée vaut une fraction η de l'énergie de charge (passif par construction).
- FIA, essais de barrières à 80 km/h (chariot de 780 kg) ; norme FIA 8861-2000 (inserts) : ≥ 4 kJ absorbés par échantillon sous 35 kN. https://www.fia.com/news/auto-18-barrier-breakthrough
- École Centrale de Nantes : un rebond égal à ~20 % de l'énergie initiale est jugé excessif. https://hal.archives-ouvertes.fr/hal-01007029/file/GLPOCP.pdf
- FIA, accident de Sochi 2015 : pic de ~40 g à 153 km/h contre une barrière TecPro. https://www.motorsport.com/f1/news/sainz-sochi-crash-fia-reveals-dramatic-new-findings/652424/

## Décisions

- Option A de la fiche : recalibrer le modèle compressible, lui ajouter l'hystérésis, l'étendre aux piles de pneus des 4 circuits. Écartées : B (pneus mobiles, coût Daytona et déterminisme ; suite possible), C (corps empilés, coût CPU sur ~3 800 pneus).
- Option du launcher distincte de celle du plan 113 : `simulation.tireBarriers`. Coupée : toutes les piles de pneus redeviennent les boîtes rigides de `obstacles.json`, Sebring compris (décision utilisateur, 2026-12-11). `simulation.tracksidePhysics` coupée l'emporte.
- Plan exécuté après la fusion du plan 113 dans `main` (décision utilisateur) : il réutilise son transport d'option, son mode `--families` et son banc `--stage`.
- Plages « modérées » (décision utilisateur) : pic ≤ 50 g, rebond ≤ 0,3, ≥ 50 % de l'énergie retirée avant la butée, > 10 g pendant ≥ 50 ms.
- L'hystérésis est activée par un champ de profil optionnel (`unloadEnergyFraction`) : sans lui, chemin actuel au bit près ; `TireBarrierScenarios.cs` reste valable sans retouche.
- Véhicule du scénario : Porsche 992 du banc (`RealtimeBench`).

## Pré-mortem

- Plages intenables avec une course de 1,07 m : prompt 03 `Bloqué` avec les mesures, pas d'élargissement des plages ; décision ensuite (course prise jusqu'à l'obstacle arrière, écrasement de la voiture).
- Ressenti « mou » ou voiture collée : rebond borné en bas par la physique seule ; essai en jeu à plusieurs vitesses (finalisation).
- Coût des centaines de segments à 2 000 Hz (boucle sur toutes les barrières et `OwnsTireSupport` quadratique) : banc par circuit (prompt 07), élagage conditionnel (prompt 08).
- Sortie changée option coupée : scénario au bit (prompt 04).
- Segments mal détectés (pneus non couverts, faux positifs) : rapport de rejets par raison (prompt 05), comptes dans les Acquis, essai en jeu sur Sebring.
