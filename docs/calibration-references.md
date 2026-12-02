# Références de calibrage

Source unique des bandes : `src/RacingGame.Physics.Headless/targets/*.json` (un fichier par voiture : identifiant, mesure, groupe, bande, unité, confiance, source, note éventuelle ; schéma `targets.schema.json`). Ce fichier ne recopie plus les bandes : il résume ce que les fichiers contiennent et garde les références et la constante d'eau. Contrat d'origine : `docs/plans/archives/20-calibrage-physique/contrat-references.md`. Confiance `sourced` ou `validated` : cible bloquante ; `estimate` : bande estimée, signalée sans bloquer. Aucune URL n'est inventée : les sources sont citées par titre et organisme.

## Synthèse par voiture

Nombre de cibles par groupe (`dry` sec, `wet` mouillé, `qss` temps théorique, `straight` ligne droite, `limit` banc de limite, `track` circuit, `ffb` retour de force).

| Voiture | Cibles | `sourced` | `validated` | `estimate` | Groupes |
|---|---|---|---|---|---|
| Porsche 911 GT3 R (992) (`2024_porsche_992_gt3_r`) | 59 | 7 | 4 | 48 | dry 11, ffb 3, limit 12, qss 3, straight 6, track 10, wet 14 |
| Mercedes-AMG GT3 (`mercedes_amg_gt3`) | 58 | 6 | 0 | 52 | dry 10, ffb 3, limit 12, qss 3, straight 6, track 10, wet 14 |
| Porsche 911 GT3 Cup (992) (`porsche_992_gt3_cup`) | 60 | 6 | 0 | 54 | dry 11, ffb 3, limit 12, qss 4, straight 6, track 10, wet 14 |

## Cibles bloquantes (`sourced` et `validated`)

### Porsche 911 GT3 R (992)

| Id | Mesure | Bande | Confiance |
|---|---|---|---|
| P1 | QSS Imola, sec, slick | 99-103 s | sourced |
| W8 | pluie H2 ratio frein 220/80 km/h | 0,8-1,1  | sourced |
| W9 | pluie H3 ratio frein 220/80 km/h | 0,7-0,96  | sourced |
| W10 | pluie H4 ratio frein 220/80 km/h | 0,4-1,2  | sourced |
| W11 | slick H3 ratio frein 150/80 km/h | 0-0,82  | sourced |
| W15 | pluie sur sec / slick sur sec, lat | 0,75-0,9  | sourced |
| E6 | masse en ordre de course (pilote compris) | 1212-1288 kg | sourced |
| L1 | dérive au pic | 5-9 ° | validated |
| L5 | sensibilité à la charge mu(1,5 Fz0)/mu(Fz0) | 0,9-0,97  | validated |
| L6 | glissement au pic en traction | 0,07-0,14  | validated |
| L11 | dérive arrière max, freinage en virage | 0-8 ° | validated |

### Mercedes-AMG GT3

| Id | Mesure | Bande | Confiance |
|---|---|---|---|
| W8 | pluie H2 ratio frein 220/80 km/h | 0,8-1,1  | sourced |
| W9 | pluie H3 ratio frein 220/80 km/h | 0,7-0,96  | sourced |
| W10 | pluie H4 ratio frein 220/80 km/h | 0,4-1,2  | sourced |
| W11 | slick H3 ratio frein 150/80 km/h | 0-0,82  | sourced |
| W15 | pluie sur sec / slick sur sec, lat | 0,75-0,9  | sourced |
| E6 | masse en ordre de course (pilote compris) | 1246-1323 kg | sourced |

### Porsche 911 GT3 Cup (992)

| Id | Mesure | Bande | Confiance |
|---|---|---|---|
| W8 | pluie H2 ratio frein 220/80 km/h | 0,8-1,1  | sourced |
| W9 | pluie H3 ratio frein 220/80 km/h | 0,7-0,96  | sourced |
| W10 | pluie H4 ratio frein 220/80 km/h | 0,4-1,2  | sourced |
| W11 | slick H3 ratio frein 150/80 km/h | 0-0,82  | sourced |
| W15 | pluie sur sec / slick sur sec, lat | 0,75-0,9  | sourced |
| E6 | masse en ordre de course (pilote compris) | 1222-1298 kg | sourced |

Les bandes restantes sont `estimate` : l'écart à une bande `estimate` est rapporté, jamais bloquant. Cibles contestées (L10, angle de volant à 2·α_pic) : voir la note de chaque fichier de cibles et le journal du plan 31 ; aucune source ne les confirme, bande inchangée. A1 à A4 (aides) : pas de cible (aucune source trouvée).

Prompt 17 (plan 31) : recherche web sur le rapport mouillé / sec d'un slick et d'un pneu pluie de compétition et sur l'aquaplanage (Horne et Dreher ; études sur slicks à 1-3 mm d'eau, par exemple Fichtinger et al., Obuda University) : résultats qualitatifs (le frottement chute avec la hauteur d'eau, vitesse d'aquaplanage en racine de la pression de gonflage), aucun rapport chiffré de compétition ; les bandes W estimées restent `estimate`, aucune modifiée.

Références citées sans URL vérifiée : Moore, The Friction of Pneumatic Tyres (1975) ; Persson et al., 2005 (frottement du caoutchouc sur surface mouillée) ; Horne et Dreher, NASA, 1963 (aquaplanage) ; Milliken, Race Car Vehicle Dynamics ; ISO 4138, ISO 7401.

## Constante d'eau `WetnessReferenceMeters` (H0)

Valeur finale : 0,28 mm (0,15 mm avant le plan 20, [0,15 ; 2] mm autorisé). Raison : le balayage de `docs/plans/archives/20-calibrage-physique/mesures-depart.md` (GT3 R, `--wetness-ref-mm`) donne W16 = 0,975 à 0,15 mm (w saturé dès 0,5 mm, perte H4 / H2 nulle) et 0,824 à 0,5 mm ; entre les deux, 0,28 mm garde W16 dans [0,70 ; 0,92] (0,91 après calage) et donne w(H1) = 0,30, nécessaire pour W1 (slick à 0,1 mm, ratio lat 0,872 ≤ 0,88 ; 0,92 à 0,5 mm) avec un rapport pluie / slick mouillé de 1,445 (« pneus pluie » : 1,4 ± 0,05). Ordre de grandeur : la macrotexture de l'asphalte de piste est de 0,3 à 1 mm, l'eau qui la remplit sans la submerger fixe la transition humide / mouillé (Moore 1975, non vérifié ici) ; w = 1 - exp(-h / H0) atteint 63 % à 0,28 mm, 97 % à 1 mm, 100 % à 2,5 mm. H0 est lue aussi par l'IA (`WetGripField`) et le shader de piste (`RubberOverlay`).

Plan 31 (prompt 17) : constante laissée à 0,28 mm. Les mesures W du groupe `wet` des trois voitures sont dans leur bande (W16 GT3 R 0,911 pour un plafond de 0,92) et aucune preuve conjointe W16 / W1 ne justifie de la déplacer. La pluie et le slick mouillé n'ont reçu aucune retouche de pneu ; l'écart de W1 de la Cup (0,955 contre 0,95, suite de la retouche du slick sec) a été traité à la fermeture (prompt 19, voir `docs/plans/archives/31-calibrage-reel/tri-controles.md` du plan) ; bande actuelle dans `targets/porsche_992_gt3_cup.json`.

## Écarts connus

- L10 (angle de volant à 2·α_pic, [10-60] °, `estimate`) : 134 / 147 / 156 ° (GT3 R / AMG / Cup), hors bande, contestée : aucune source de course trouvée, bande inchangée.
- L9 (couple à a_y max / couple maximal, `estimate`) : GT3 R 0,932 contre [0,40-0,90]. AMG et Cup dans la bande.
- F1 (couple de colonne à 1 g, `estimate`) : GT3 R 37,8 et AMG 39,6 N·m contre [5-25] ; Cup dans la bande. Aucune assistance de direction dans le manifeste ni le solveur.
- Tour lancé du pilote à 46-55 % du QSS : écart du pilote (pneus froids, survirage au freinage), pas de la voiture.
- T10 (vitesse mini Variante Bassa) : non mesurable avec le profil actuel (pas de minimum de vitesse à Bassa).

Valeurs du journal du plan 31 (`docs/plans/archives/31-calibrage-reel/contrat-journal.md`), prises avant la validation complète : à confirmer sur la validation finale.
