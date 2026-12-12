# Sources du groupe motopropulseur (plan 112, prompt 02)

Table du `contrat-calibrage-gmp.md`, par paramètre et par véhicule. Colonnes : valeur actuelle du manifeste (`content/vehicles/<id>/vehicle.json`) ; valeur cible sourcée ; source ; incertitude ; statut. « est. » = estimation sans source publique, avec plage et justification. Valeurs relevées le 2026-12-12. Les valeurs sourcées sont reportées dans les `SPECIFICATIONS.md` au prompt de calibrage correspondant (aucun fichier de véhicule modifié ici).

Sources communes (références) :
- S1 Heywood, *Internal Combustion Engine Fundamentals*, McGraw-Hill, 2e éd. 2018, chap. 13 (frottements, pompage). Livre, sans lien public.
- S2 Chen et Flynn, « Development of a single cylinder compression ignition research engine », SAE 650733, 1965 (forme p_fmep = A + C·p_max + D·v_piston).
- S3 IndyCar, [Hybrid Power Unit Overview](https://indycar.com/Fan-Info/INDYCAR-101/Car-Technology), consulté en 2026.
- S4 IndyCar, [Hybrid Era To Debut July 5-7 at Mid-Ohio](https://www.indycar.com/news/2024/05/05-14-hybrid-debut), 14 mai 2024.
- S5 IndyCar, [2026 IndyCar Rulebook](https://epaddock.indycar.com/docs/default-source/rules-regulations-and-policies/2026-indycar-rulebook.pdf), § 14.13 freins PFC (déjà citée par la fiche IndyCar). Contenu non relu ici : à vérifier au prompt 10 (pression de suralimentation, quotas).
- S6 Fox Sports, [IndyCar push-to-pass rule 2024](https://www.foxsports.com/stories/motor/indycar-push-to-pass-rule-2024-controversy) ; IndyCar, [Expands Push to Pass Opportunities](https://www.indycar.com/news/2026/05/05-05-p2p), mai 2026 (usage libre sur routes et rues ; temps par poussée et total inchangés).
- S7 Racer, [What is Push to Pass?](https://racer.com/racerpedia/series-guides/indycar/what-is-push-to-pass) : allocation de 150 à 200 s par course routière.
- S8 Porsche Newsroom, [911 GT3 R génération 992](https://newsroom.porsche.com/en/2022/motorsports/porsche-911-gt3-r-generation-992-customer-racing-car-premiere-29201.html), 2022 (déjà citée par la fiche GT3 R).
- S9 Haupt Racing Team, [Mercedes-AMG GT3](https://hauptracingteam.de/en/mercedes-amg-gt3.html) et Mercedes-AMG Customer Racing (déjà citées par la fiche AMG).
- S10 Porsche / stuttcars.com (fiche Cup 992, citée par `SPECIFICATIONS.md` de la Cup).
- S11 Carbon-carbone : Lim, [Effect of humidity and temperature on friction performance of carbon-carbon](https://opensiuc.lib.siu.edu/theses/2457), SIU ; [Temperature mode of the C/C multi-disc brake](https://www.ncbi.nlm.nih.gov/pmc/articles/PMC7215327/), Materials 2020 : μ ≈ 0,1 à froid, 0,5 à 0,7 de 200-300 °C à ~1000 °C.
- S12 Fonte : brevet US 5046590 (disque mixte C/C et fonte : chute de μ, parfois de moitié, au-delà de 350-450 °C de surface). Chaleur massique de la fonte grise 450 à 500 J/kg·K : valeur de manuel, **non vérifiée en ligne** (à confirmer à la fiche matériau avant B3).

## Moteur (G1 à G3)

| Paramètre | Véhicule | Valeur actuelle | Valeur cible / sourcée | Unité | Source | Incertitude / statut |
| --- | --- | --- | --- | --- | --- | --- |
| `torqueCurve` | GT3 R | pic 490 à 7 300 ; 419 à 9 250 | ≈ 416 kW, 9 250 tr/min max | N·m | S8 | pic estimé ; ± 5 % sur la forme ; est. (courbe) |
| `torqueCurve` | AMG GT3 | pic 650 à 4 800 ; 490 à 7 600 | 650 N·m à 4 800, 405 kW à 7 300 | N·m | S9 (BoP) | ± 3 % au pic ; forme est. |
| `torqueCurve` | Cup | pic 470 à 6 250 ; 8 750 max | 470 N·m à 6 150, 375 kW à 8 400 | N·m | S10 | ± 2 % au pic ; écart de 100 tr/min du pic : signalé, négligeable |
| `torqueCurve` | IndyCar | pic 499,9 à 9 000 ; 411,5 à 12 000 | ≈ 520 kW (697 hp) à 11 500 sans assistance ; enveloppe publiée de la série | N·m | S3, fiche IndyCar | forme est. ; écart : fiche annonce 767 bhp / 549 Nm côté mod, non retenu |
| Cylindrée | GT3 R | 4,194 | 4,194 | L | S8 | exacte |
| Cylindrée | AMG GT3 | 6,208 | 6,208 (M159 V8) | L | S9 | exacte |
| Cylindrée | Cup | 3,996 | 3,996 | L | S10 | exacte |
| Cylindrée | IndyCar | 2,2 | 2,2 (V6 biturbo) | L | S3 | exacte |
| Course (et alésage) | GT3 R | absente | 6 cyl. à plat ; course ≈ 81 mm (alésage ≈ 102 mm, carré à sous-carré) | mm | catalogue Porsche 4,0 L Cup, extrapolé | ± 3 mm ; est. |
| Course | AMG GT3 | absente | M159 : alésage 102,2 mm, course 94,6 mm | mm | S9 / données constructeur M159 | ± 1 mm ; **non revérifié en ligne** |
| Course | Cup | absente | 4,0 L : alésage 102 mm, course 81,5 mm | mm | S10 | ± 1 mm ; est. de lecture |
| Course | IndyCar | absente | alésage max 95 mm, course ≈ 51,9 mm (2,2 L, 6 cyl.) | mm | S5 (alésage), calcul | ± 2 mm ; est. |
| A, C, D, PMEP | GT3 R, Cup | `engineBrakeNm` 22 au ralenti, 122 au rupteur (modèle linéaire) | forme Chen-Flynn : A 0,4 bar, C 0,005, D 0,09 bar/(m/s) ; PMEP de papillon fermé 0,5 à 0,7 bar | bar | S1, S2 | A ± 0,15 ; C ± 0,002 ; D ± 0,03 ; est. (aspiré, cadre route) |
| A, C, D, PMEP | AMG GT3 | 28 / 140 N·m | mêmes ordres, D ≈ 0,085 (course 94,6 mm) | bar | S1, S2 | idem ; est. |
| A, C, D, PMEP | IndyCar | absente | A 0,6 bar, C 0,006, D 0,10 ; PMEP plus fort sous boost (pompage > 1 bar à 1,5 bar) | bar | S1, S2 | A ± 0,2 ; D ± 0,04 ; est. (turbo, régime 12 000) |
| Inertie moteur | GT3 R | 0,27 | 0,22 à 0,30 | kg·m² | littérature par architecture | est. ; plat 6 cyl. + volant |
| Inertie moteur | AMG GT3 | 0,24 | 0,20 à 0,30 | kg·m² | idem | est. ; V8 |
| Inertie moteur | Cup | 0,112 | 0,10 à 0,16 | kg·m² | idem | est. ; écart avec la GT3 R (0,27) à examiner : même 6 cyl. plat |
| Inertie moteur | IndyCar | absente | 0,05 à 0,10 | kg·m² | idem | est. ; V6 monoplace, volant léger |

## Suralimentation, push-to-pass, hybride (G4, H) — IndyCar seulement

Les trois GT3 et la Cup sont atmosphériques et sans hybride : paramètres non applicables.

| Paramètre | Valeur actuelle | Valeur cible / sourcée | Unité | Source | Incertitude / statut |
| --- | --- | --- | --- | --- | --- |
| `p_ref` (pression absolue de plénum) | `maximumBoostAbsoluteBar` 1,5 | 1,5 en mode Road de base | bar | S5 / fiche IndyCar ; **non retrouvée par la recherche en ligne** | ± 0,05 ; sourcée par la fiche, à rouvrir au rulebook au prompt 10 |
| Δp push-to-pass | absente | hausse de ≈ 60 hp ; pression exacte non publiée | bar | S3, S6 | Δp est. 0,05 à 0,12 bar (60 hp sur ≈ 520 kW à pression ≈ constante de rendement) |
| Quota | absente | 150 à 200 s par course routière ; 200 s max sur la plupart des routes, 150 s à St. Pete (2024-25) | s | S6, S7 | variable par épreuve ; valeur de base du parc : 200 s, plage 150-200 |
| Durée par poussée | absente | 20 s (15 s à St. Pete) | s | S6 | inchangée en 2026 (S6) |
| Délai | absente | pas de délai de recharge publié ; usage libre depuis mai 2026 | s | S6 | 0 s retenu ; est. |
| `availableBoostCurve` | début 2 600, plein 6 000 tr/min | idem | tr/min | littérature, presse | est. (± 500 tr/min) |
| Temps de montée / retombée | 0,3 / 0,18 s | 0,3 à 0,6 s (biturbo, petit turbo) | s | presse technique | est. |
| Hybride : puissance MGU | absente | 60 kW environ en déploiement ; avancées pré-lancement à 150 bhp, courses : « 120 hp avec push-to-pass combiné » | kW | S3, S4 | ± 20 % ; chiffres divergents entre sources |
| Hybride : énergie | absente | supercondensateur dans le carter de boîte ; quantité par tour fixée par la longueur de piste | kJ | S3, S4 | non publiée ; est. 500 kJ à 1 MJ utile par tour |
| Hybride : rendements, récupération | absente | rendement MGU 0,90 à 0,95 ; récupération au freinage jusqu'à ≈ 100 kW | — | S4 ; reste est. | est. |

## Transmission (G5, G6)

| Paramètre | Véhicule | Valeur actuelle | Valeur cible / sourcée | Source | Incertitude / statut |
| --- | --- | --- | --- | --- | --- |
| Rapports, pont | GT3 R | 3,167 à 1,03 ; pont 4,0 | rapports non publiés, produit rapport total est. | S8 (six rapports) | est. (± 3 %) |
| idem | AMG GT3 | 2,857 à 1,0 ; pont 3,4 | six rapports ; valeurs est. | S9 | est. |
| idem | Cup | 3,154 à 1,071 ; pont 3,7375 (1,533 × 2,438) | idem | S10 (confirmés Porsche/stuttcars) | sourcée, ± 0,5 % |
| idem | IndyCar | 2,8 à 1,21 ; pont 4,0 | six rapports Xtrac P1011 ; rapports est. ; 6e = réglage de simulation | S5, fiche IndyCar | est. |
| Rendement | GT3 R | 0,96 | 0,92 à 0,95 (séquentielle à crabots) | littérature | **écart** : 0,96 dépasse la plage ; est. |
| idem | AMG GT3 | 0,94 | 0,92 à 0,95 | littérature | dans la plage ; est. |
| idem | Cup | 0,94 | 0,92 à 0,95 | littérature | dans la plage ; est. |
| idem | IndyCar | 0,92 | 0,90 à 0,94 | littérature | dans la plage ; est. |

## Freins (B1 à B3) et assistance de direction (D1)

Couple max = 2·μ_nom·p_ligne·A_pistons·r_eff. Géométrie non publiée sauf diamètres : toute valeur d'étrier est estimée à moins d'un catalogue précis (Brembo, AP Racing, Alcon) à fournir au prompt 10 ou 11.

| Paramètre | Véhicule | Valeur actuelle (AV / AR) | Valeur cible / sourcée | Unité | Source | Incertitude / statut |
| --- | --- | --- | --- | --- | --- | --- |
| Couple de frein max | GT3 R | 2 900 / 1 550 | à rederiver du catalogue | N·m | disques et étriers non publiés | est. ± 15 % ; calibré en direct sur le parc |
| idem | AMG GT3 | 3 300 / 1 900 | idem ; disques acier AV 390, AR 355 mm | N·m | 24h Series (disques) | est. ± 15 % |
| idem | Cup | 2 318 / 1 482 | idem ; disques ventilés 380 × 32 mm, étriers 6 et 4 pistons | N·m | S10 | est. ± 15 % ; couples calés sur D3 à D5 |
| idem | IndyCar | 2 500 / 1 800 | idem ; PFC | N·m | S5 § 14.13 | est. ± 20 % |
| μ_nom | GT3, Cup | absente | 0,45 à 0,50 (plaquette organique de course) | — | fabricants de plaquettes (non cités en ligne) | est. |
| μ_nom | IndyCar | absente | 0,40 à 0,50 (matériau PFC non confirmé ; carbone-carbone non établi, probable disque acier) | — | S5 | est. ; **à trancher** : si C/C, μ(T) de S11 s'applique |
| μ(T) | GT3, Cup (fonte/acier) | absente | plateau ≈ 0,45 de 150 à 450 °C, perte jusqu'à −50 % au-delà de 450-500 °C | — | S12 | ± 0,05 ; chute de moitié selon S12 : borne haute |
| μ(T) | IndyCar (si C/C) | absente | 0,1 à froid, 0,5 à 0,7 de 200-300 °C à 1000 °C | — | S11 | ± 0,1 |
| m, c, A, h0, k, ε, f | toutes | absente | m disque 7 à 10 kg (AV GT3), c 450 à 500 J/kg·K (fonte), ε 0,6 à 0,9, h0 12 à 30 W/m²·K, f part de chaleur vers disque ≈ 0,9 | — | S12 (c) ; catalogue et corrélation de convection à citer | est. ; dimensions connues : Cup 380 × 32 mm, AMG 390/355 mm |
| Assistance `A(T_bt)` | GT3 R, AMG, Cup | non portée (direction `steering.system`, voir manifestes) | assistée (GT3) | N·m | estimation par catégorie | est. ; plage 30 à 70 % d'assistance au couple d'arrêt |
| idem | IndyCar | non portée | sans assistance | — | catégorie | est. |

## Écarts relevés entre manifestes et sources

- GT3 R : rendement de transmission 0,96, hors plage 0,92 à 0,95 ; inertie moteur 0,27 contre 0,112 pour la Cup à architecture voisine, à examiner à G3.
- Cup : pic de couple à 6 250 tr/min pour 6 150 publié (écart de lecture, sans effet notable).
- IndyCar : courbe de couple réduite à ≈ 520 kW, pas à la fiche mod (767 bhp / 549 N·m), voulu ; pression de 1,5 bar sourcée par la fiche mais non retrouvée par la recherche en ligne ; matériau des disques (acier ou C/C) à confirmer dans le règlement.
- Tous : aucune course ni alésage dans les manifestes (nécessaire à D de Chen-Flynn) ; couples de frein tous estimés.
- Absence de source retrouvée en ligne (au 2026-12-12) : géométrie des étriers, quantité d'énergie hybride, pression de push-to-pass, délai de recharge.
