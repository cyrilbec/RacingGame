# Chantier « pluie-simulee » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-29)

- **Symptôme** : l'eau du pare-brise est un rendu analytique (`WindscreenRain.gdshader`, couches de gouttes procédurales décalées par `DropOffsetGlass`, couverture par secteur) : pas de goutte persistante, pas de coalescence, pas de sillage, pas de bourrelet de balai réel.
- **Réussi si** : scénarios headless `pare-brise simulé : …` verts (valeurs des contrats), 0 allocation par pas, temps CPU ≤ 1,5 ms par image (4 sous-pas, 4 096 gouttes ; cible non fixée par l'utilisateur, choisie pour tenir 60 i/s sur le thread principal), surcoût GPU ≤ 1 ms (`verify_rain_render.gd`) ; en jeu (Porsche, vue intérieure, pluie forte) : gouttes qui s'accrochent puis glissent, remontent au-delà de ~70 km/h, partent vers le bas au freinage, vers l'extérieur en virage, fusionnent, laissent des traces ; balai qui pousse un bourrelet et le dépose en fin de course, stries résiduelles.
- **Priorité** : performance, puis fidélité physique. Budget 1 ms GPU.
- **Hors périmètre** : source du spray (voitures devant : pas d'adversaires ; l'entrée `sprayKgPerM2PerS` reste à 0 côté client, le modèle est testé en headless) ; frottement des balais sur vitre mouillée côté solveur (`WetnessUnderBlade` reste fourni par le modèle par secteurs) ; vitres latérales, lunette arrière ; buée intérieure.

## Faits établis (2026-11-29)

- `WindscreenWater` (`src/RacingGame.Physics/Presentation/WindscreenWater.cs`, 304 lignes) : modèle par secteurs, pur, sans allocation ; ses scénarios (`WindscreenScenarios.Verify`, `VerifyDrops`, `VerifyBlades`, `Program.cs` l. 487-489) lisent toute son API publique : elle est conservée telle quelle.
- `WindscreenRain.cs` appelle la surcharge de `Step` **sans** force spécifique (l. 141) alors qu'il la reçoit : les gouttes ignorent freinage et virage en jeu. Le branchement (prompt 05) passe la force spécifique.
- L'eau du pare-brise avance à l'heure de présentation (`IVehicleVisualExtension.Present`, pas borné à [0 ; 0,1] s), sur le thread principal : elle ne touche ni la boucle physique à 2 000 Hz ni le FFB.
- Repère vitre de `WindscreenWater` : X droite (= −Y caisse), Y vers le haut de la pente ; projection d'un vecteur caisse `(-v.Y, -v.X cosθ + v.Z sinθ)` ; normale extérieure `n = (sinθ, 0, cosθ)`.
- Rendu Forward+ (pas de `rendering_method` dans `project.godot`) ; aucun compute shader dans le dépôt. `verify_rain_render.gd` mesure déjà le temps GPU (`gpu_ms`, l. 143-154).
- Ordres de grandeur (pluie 10 mm/h, vitre 1,4 × 0,8 m, θ = 0,5 rad) : 2 655 impacts/s à l'arrêt, 14 909 à 30 m/s. Rayon de contact critique sous gravité seule ≈ 3,59 mm (D ≈ 4,5 mm). Décrochage aérodynamique d'une goutte a = 1,6 mm vers 19 m/s.

## Options

| Option | Verdict |
|---|---|
| A. Améliorer le rendu analytique | écartée : pas d'état persistant, contraire à la demande |
| B. Tout sur GPU (gouttes en compute, état en texture) | écartée : non testable en headless, `WindscreenWater` ne serait plus la source de vérité, pas de scénario possible |
| C. Hybride : gouttes lagrangiennes et film eulérien en C# pur (`Physics/Presentation`), rendu GPU par rastérisation d'une carte de hauteur | **retenue** |

Rastérisation plutôt que compute : après coalescence, deux gouttes ne se recouvrent jamais, donc une passe de quads (`MultiMesh` dans un `SubViewport`, mélange désactivé) écrit la carte de hauteur sans atomique, sans appel au thread de rendu ni `RenderingDevice`. Le compute reste le repli si la mesure du prompt 01 dépasse le budget.

## Modèle physique (sources)

- Distribution de Marshall-Palmer (1948), Λ = 4,1 I^−0,21 mm⁻¹, renormalisée pour que le débit volumique à l'arrêt égale exactement I cos θ (bornes 0,5-5 mm, 16 classes).
- Vitesse terminale : Atlas, Srivastava, Sekhon (1973), w = 9,65 − 10,3 e^(−0,6 D).
- Impact : Bai & Gosman (1995), seuil d'éclatement We_c = A La^−0,18 (A = 5 264 vitre sèche lisse, 1 320 mouillée), fraction déposée moyenne 0,5 au-delà.
- Rétention : Furmidge (1962), F = σ·2a·(cos θ_R − cos θ_A) ; hystérésis statique/dynamique (rapport 0,6).
- Glissement : frottement visqueux de ligne de contact `k μ a v` (Kim, Lee, Kang 2002, ordre de grandeur), intégration semi-implicite.
- Vibrations normales : abaissement du seuil d'accrochage (Noblin, Buguin, Brochard-Wyart 2004).
- Film mince : vitesse moyenne `h τ/(2μ) + ρ g_t h²/(3μ)`, amont décentré.
- Balai : bourrelet par classes radiales, transport centrifuge ω² r, dépôt au retournement, film résiduel strié (profil de lèvre).

Simplifications assumées : chute verticale dans le repère caisse (caisse supposée à plat), vitre plane (rectangle englobant le maillage), gouttes de vitesse tangentielle nulle à l'impact, éjectas d'éclatement perdus, pool plein → impact versé au film, rayon de contact plafonné à 8 mm (excédent au film).

## Pré-mortem

- GPU au-delà du budget → prompt 01 mesure d'abord et fixe capacité et résolution.
- CPU au-delà de 1,5 ms à 4 096 gouttes → scénario « budget » dès le prompt 02, garde à chaque prompt.
- Gouttes invisibles ou mal placées (repère vitre faux) → branchement tôt (prompt 05) et essai en jeu.
- Valeurs de contrat fausses → scénarios intouchables : un seuil faux bloque le prompt, la revue (12) tranche.
- Eau qui ne disparaît jamais (pool saturé) → bilan de volume (scénario « film et sillages »).

## Décisions

- 2026-11-29 : `WindscreenWater` conserve son API et ses scénarios ; le nouveau modèle `WindscreenDrops` lui est attaché par un nouveau constructeur (`Drops`), l'ancien constructeur garde le comportement au bit près.
- 2026-11-29 : rayon intérieur du balai = 0,25 × `RadiusMeters` (longueur de raclette absente du manifeste).
- 2026-11-29 : dernier prompt sans validation (demande de l'utilisateur) ; la validation complète avec Godot se fait au prompt 12 (Revue).
