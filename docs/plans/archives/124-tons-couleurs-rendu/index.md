# Chantier « tons et couleurs du rendu » — index

Orchestrateur : Haiku, thinking low

Objectif : sur sebring, daytona, long_beach et road_atlanta, dans Unreal et Godot, amener chaussée, béton, herbe, feuillage et ciel aux tons des photos de référence (luminance à 0,05, saturation à 0,08, teinte du végétal à 15°), albédos dans leurs plages physiques, frange abaissée.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 124-tons-couleurs-rendu

## Règles communes

- Physique et fichiers qu'elle lit intouchés ; Imola, voitures, nuit et pluie hors périmètre (pluie contrôlée en non-régression à la finalisation).
- Couleur : toute correction passe par une matrice calculée par le cœur et publiée ; aucun littéral de couleur ni poids de luminance dans un client.
- Photos de référence hors dépôt (`../RacingGame-ressources/references/<circuit>/rendu/`), jamais copiées dans le dépôt.
- Un seul moteur lancé à la fois ; `./tools/unreal/prepare.ps1` sans `-Force` ; rien de `captures/` n'est commité.
- Validation : contrôles ciblés de chaque prompt (`AGENTS.md`) ; mesures selon [contrat-mesure.md](contrat-mesure.md).

## Contrats figés

- [contrat-frontiere.md](contrat-frontiere.md) : causes et réparations des trois contrôles de frontière en échec.
- [contrat-outil.md](contrat-outil.md) : outil `tools/look/render_compare.py`, définitions, format de `render_reference.json`, commandes, cas de test.
- [contrat-mesure.md](contrat-mesure.md) : photos, captures, étiquettes, seuils, règle de calage, échecs préexistants admis.
- [contrat-couleur.md](contrat-couleur.md) : clés d'auteur, formule de la matrice, types publiés, points d'application.

## Acquis

- Prompt 01 : constantes `FlagWaveGustSpeed` (1,93) et `FlagWaveLiftPhaseRad` (1,2) publiées avec leurs miroirs `RG_*`, lues par les deux clients.
- Prompt 01 : `PresentationConstants` compte 40 constantes, toutes lues par les deux clients ; ligne périmée `31.32` retirée de `doublons-formules.txt`.
- Prompt 02 : `render_compare.py` fournit stats|sheet|zones|targets|compare|albedo ; options globales avant la commande (`--config`, `--photos` pour targets/zones, `--captures <dossier>`, `--state` = `sec` par défaut).
- Prompt 02 : cibles écrites avec 6 décimales (4 décimales faussaient l'écart attendu de +0,10168) ; `targets --write` écrit même avec des MANQUE.
- Prompt 05 : `ColorTone.Matrix`/`Linear` publient `SurfaceLayer.Color` et `VegetationLook.Grass`/`Foliage` (contrat et JSON natif, clé omise si null) ; `TintScale` publié en facteur linéaire (`tintScale^2,2`). Godot lit la diagonale M00/M11/M22 ; Unreal pose `layer["color"][0]` sans puissance 2,2 : le prompt 07 doit appliquer la matrice complète.
- Prompt 10 : contrôles ciblés passés (`test_render_compare.py` 8/8, `check_plans` 0 erreur, `check_docs` 6 erreurs préexistantes admises) ; suite complète et captures finales non lancées ; essais en jeu à faire par l'utilisateur.
- Prompt 09 (partiel, accepté par l'utilisateur) : herbe et feuillage posés par `vegetation.grass` / `vegetation.foliage` sur les quatre circuits (passe c ; Long Beach feuillage gain 0,78). Albédo : herbe dans la plage partout ; feuillage Sebring 0,038 et Road Atlanta 0,046 dans la plage ; Long Beach feuillage 0,0249 hors plage [0,03 ; 0,2], accepté. Saturation de l'herbe à la borne 1,5 : écart Long Beach −0,52, Daytona Unreal −0,12, Road Atlanta ±0,10 à 0,12, non atteignable. Feuillage Unreal Sebring (luma 0,067) et Road Atlanta (0,159) ne monte pas avec gain 1,5 : écart consigné. Béton Sebring 0,181 hors plage, préexistant. `gpu_ms` Sebring 10,61 ms. Godot : `WASAPI: init_output_device error` (pas de périphérique audio), code 1 aux captures, non admis par le contrat, à valider.
- Prompt 08 (partiel, accepté par l'utilisateur) : correctif client, `ac_ml_*` répondent au calque RoadTone (Godot : `ApplyMultilayerTone` ; Unreal : `layer_road_tone` sur M_RgMultilayer), scénario « frontière : matrices de couleur sur les matériaux multicouches » (échoue avant, réussit après). Asphalte calé dans sa plage d'albédo : Sebring 0,138, Daytona 0,175, Road Atlanta 0,175 ; écarts de luminance restants (Daytona −0,109 / −0,061 ; Road Atlanta −0,177 / −0,146). Béton non calé : Sebring −0,095 Unreal / −0,37 Godot ; Road Atlanta −0,43 / −0,46 ; accepté. Saturation Unreal Road Atlanta +0,093, hors seuil (lumière chaude). Essai en jeu à faire.
- Prompt 07 : paramètres `RoadMatrix0-2` (remplace `RoadAlbedo`), `GrassMatrix0-2` (M_RgGroundSimple, M_RgGrass), `FoliageMatrix0-2` (M_RgFoliage), identité par défaut ; `HANDLERS` : `VegetationLook.Grass` et `.Foliage` ; frange `0 ; 0,2 ; 0,5`. `RacingGame.Render.Optics` : attendu mis à jour (le test recopiait les anciennes intensités).
- Prompt 07 : moyennes de vues à 0,005 près sur sebring, daytona, long_beach ; road_atlanta vue `depart` +0,025 (0,454 contre 0,429), cause probable cadrage sans voiture, à arbitrer. `gpu_ms` Sebring Haut 10,56 ms (référence 10,44, seuil 11,44). Captures non commitées : `captures/rendu-unreal/p124-unreal-*`.
- Prompt 06 (partiel, accepté par l'utilisateur) : uniformes `color_tone` (mat3) et `grass_tone` posés via `StageMaterials.ToneBasis` ; Long Beach calé (`skyLuminance` 0,5 ; ciel 0,546, p50 0,484). Sebring, Daytona et Road Atlanta restent aux valeurs neutres de `look.render.godot` : écart connu (ciel Sebring −0,217, médiane −0,051 ; Daytona p2/p98/ciel hors seuil ; Road Atlanta ciel +0,091 après trois passes, levier de ciel manquant).
- Prompt 05 : `VerifyColorMatrices` passe ; attendus `FrontiereMateriauxAttendus` aux valeurs publiées (color 0,5789 ; tintScale 0,6121 / 0,7931). `test.ps1` Unreal : 7 échecs préexistants (CameraAnchors, Wipers, Rubber, TireShape, Water, Cockpit, SimulatedControls), à ne pas imputer au plan.
- Prompt 04 : vues témoins par circuit (sebring aerien/ciel/beton-virage ; daytona tour02/tour09/tour11 ; long_beach tribunes/fontaine/tour10 ; road_atlanta tour05/tour08/tour06) ; `targets --write` écrit. Albédo : preuve sec/couvert écart 0,0000 ; le ciel sort noir en albédo.
- Prompt 04 : plus grand écart état 0 (hors teinte) : sebring feuillage sat +0,26 / béton luma -0,37 ; daytona ciel luma -0,43 / herbe sat -0,32 ; long_beach herbe sat -0,53 / -0,54 ; road_atlanta ciel sat -0,44 / -0,63. Aucun des 8 verdicts n'est OK. Albédo hors plage : sebring asphalte 0,027, béton 0,181, feuillage 0,018 ; daytona asphalte 0,251 ; road_atlanta asphalte 0,204, herbe 0,431 ; long_beach conforme.
- Prompt 04 : `gpu_ms` moyen Sebring Haut sous Unreal 10,44 ms, seuil +1,0 ms = 11,44 ms. Godot : journal `WASAPI: init_output_device error` (pas de périphérique audio), code 1 aux 4 captures ; PNG produits.
- Prompt 03 : zones posées (sebring 4/10, daytona 4/8, long_beach 7/16, road_atlanta 4/10). Daytona feuillage : aucune zone, `targets` reste en MANQUE (choix de l'utilisateur : sans feuillage Daytona pour l'instant). Test `test_json_manque_daytona_feuillage` à réécrire quand les photos seront là.

## Prompts

- [Prompt 01 — Frontière : trois contrôles réparés](prompt-01.md) — Fait
- [Prompt 02 — Outil de comparaison capture / photo](prompt-02.md) — Fait
- [Prompt 03 — Cibles : zones des photos et cibles par circuit](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Témoins : vues, état initial des deux clients et albédo](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Cœur et contrat : matrices de couleur publiées](prompt-05.md) — Fait — dépend de 01
- [Prompt 06 — Godot : matrices de couleur et calage de la lumière](prompt-06.md) — Fait — dépend de 04, 05 — partiel, écart accepté par l'utilisateur
- [Prompt 07 — Unreal : matrices de couleur et frange](prompt-07.md) — Fait — dépend de 04, 05 — essai en jeu
- [Prompt 08 — Calage des revêtements : chaussée et béton](prompt-08.md) — Fait — dépend de 06, 07 — essai en jeu — partiel, béton et écarts acceptés par l'utilisateur
- [Prompt 09 — Calage de la végétation : herbe et feuillage](prompt-09.md) — Fait — dépend de 08 — essai en jeu — partiel, écarts acceptés par l'utilisateur
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09 — contrôles ciblés passés ; suite complète et essais en jeu non lancés
