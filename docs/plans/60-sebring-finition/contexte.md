# Chantier « sebring-finition » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-05)

- Besoin : terminer entièrement le circuit de Sebring, avec la qualité graphique maximale, en s'inspirant du plan 58 (le « plan 18 » cité par l'utilisateur a été compris comme le 58, sans objection). Long Beach suit au plan 61.
- Réussi si : (mesure) en 3440×1440 sur RTX 5060 Ti, préréglage Haut, chaque vue mesurée ≤ 16,7 ms de GPU ; dents sur les vibreurs de tout le tour et bosses de joints sur le béton, prouvées par scénarios ; (essai) 992 GT3 R, tour complet : rien ne reste visiblement « mod brut » en bord de piste, béton senti au volant, voiture stable.
- Priorité : qualité visuelle d'abord, sous le budget GPU en Haut ; en Ultra, maximum sans limite.
- Hors périmètre : client Unreal (il ne recevra que les changements du GLB à son prochain import) ; ciel, nuages, heure et météo (plan ciel/météo à part ; seule l'exposition est traitée ici) ; autres circuits (inchangés visuellement et en physique) ; audio.
- Essais : un point visuel à mi-plan (prompt 16) et un essai final.

## Faits établis (2026-12-05)

- GLB : 5,71 M triangles, 814 maillages, 171 matériaux. Piles de pneus restantes 1,45 M ; CARS_1 621 k, PICKUPTRUCK_1 201 k, TRAILER_VAN1 197 k, RV_VANS_1 154 k, TRUCK_TRAILERBACK_1 132 k, WHEELS_1 120 k, CHAIRSANDMISC_1 111 k, crew 106 k.
- Plan 58 : lot 980-1220 seul (117 m de dents, 7 012 instances, 195 MultiMesh ; environ 124 k triangles de pneus d'origine remplacés). Estimation : environ 92 % des pneus restent d'origine ; à l'échelle du tour, plusieurs dizaines de milliers d'instances, dont le LOD2 (40 triangles) dépasse le pneu d'origine (environ 15 à 22 triangles) : un niveau par pile est nécessaire avant d'élargir.
- GPU (plan 58, Haut sec) : lot-vibreur 12,96, lot-pneus 20,58, lot-glissière 13,05 ms.
- `SurfaceFamilies`, `Sdfgi`, `FoliageWind` : Ultra seulement (`RenderQualitySettings.Has`). Les familles de matériaux sont donc invisibles dans le préréglage de l'utilisateur (Haut).
- Captures du 2026-12-05 : véhicules du paddock en blocs sombres, herbe en éclats plats, pont et bâtiments sans relief, public absent, horizon pauvre, surexposition autour du soleil. Cause des véhicules sombres inconnue.
- Béton : `ac_ml_7` (TrackConcrete_SOUTH_B), `ac_ml_11` (SEBRING_CONC3X3_1), `ac_ml_19` (CONC3X3DARKEDGE), `ac_ml_28` (CRACKEDSLABS). Aucun joint dans la physique ; les joints de `kerb_profile.py` sont visuels.
- `VehicleSimulator.Tires.cs` (544 lignes) dépasse déjà la limite du contrôle « architecture » (500) ; échec accepté au plan 58.
- `build_kerbs.py` (`KERB_MATERIAL`, `TEETH_V`), `place_objects.py` (`IMAGE_FAMILIES`) et `kerb_teeth_mesh.py` (`TEETH_V_PLAIN`) codent Sebring en dur.

## Options

| Sujet | Retenu | Écarté |
|---|---|---|
| Joints béton, physique | profil analytique moyenné sur l'empreinte (dalle décalée puis relâchée), comme les dents | triangles dans `terrain.bin` (cinq points : repliement) ; cames de Schmeitz (change tout le circuit) ; rainure seule (3 mm sur 1 cm, moyennée à environ 0,2 mm : non sentie) |
| Pneus au loin | une colonne par pile au-delà de 60 m | LOD2 par pneu partout (plus lourd que le mod) |
| Véhicules du paddock | corriger les matériaux d'abord ; remplacer seulement ce qui reste mauvais | refaire tous les véhicules en procédural (621 k triangles d'origine : le procédural ferait probablement moins bien) |
| Habillage (joints, traces) | rubans côté client lus dans `ribbons.json` | triangles ajoutés au GLB (pas de nouveau matériau dans `glb_edit`) |
| Nouveautés client | pilotées par un fichier ou une clé du circuit | changement global (les autres circuits bougeraient sans contrôle) |

## Pré-mortem

- Budget GPU dépassé : référence et gains avant tout ajout (02, 03), contrôle à chaque prompt visuel, preuve au 25.
- Joints non sentis ou excessifs : scénarios chiffrés (08, 10), amplitude réglable, essai.
- Joints décalés par rapport à l'image : relevé sur la texture elle-même (09).
- Objets procéduraux moins beaux que le mod : planches jugées, règle « sinon garder l'original », point de mi-plan.
- Public peu crédible : porte qualité au prompt 20.
- Autres circuits modifiés : clés facultatives, captures Imola au 25.

## Décisions

- 2026-12-05 : recommandations validées par l'utilisateur (Godot seul ; 60 images/s au moins en Haut ; dents et joints en physique ; ciel à part ; point visuel à mi-plan ; photos cherchées par Claude et utilisées seulement comme modèle).
- Ni suite headless complète ni `verify-quick`, même en finalisation (consigne utilisateur).
- Amplitude des joints (Δ 4 mm, relâchement 2 m) : hypothèse réglable, les cotes réelles sont inconnues.

- 2026-12-05 : ajout de l'hôtel de l'épingle (demande de l'utilisateur), prompts 28 et 29 avant le point de mi-plan : le prompt 14 n'en aurait changé que les matériaux, et le bâtiment (environ 5 600 triangles pour 62 × 108 × 19 m) a besoin de géométrie. Fidélité à l'hôtel réel ; remplacement par un objet de bibliothèque (`glb_edit` n'ajoute pas de matériau) ; original gardé si le nouveau n'est pas meilleur.

## Après le merge

- Dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage sebring -Store`, puis `sync-assets.ps1 -Collect` pour les GLB de bibliothèque et de végétation.
