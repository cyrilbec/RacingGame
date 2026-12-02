# Prompt 04 — Références GT3 R

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-cibles.md](contrat-cibles.md).

- Objectif et périmètre : remplacer les estimations par des données réelles sourcées pour la Porsche 911 GT3 R (992) et les grandeurs communes (pneu slick, Imola). Recherche web obligatoire. Données et documentation seulement : ni code, ni manifeste.
- Outil de recherche web indisponible : `Bloqué (information manquante : recherche web indisponible)`. Ne rien inventer, ni valeur ni URL.
- Fichiers de départ : `src/RacingGame.Physics.Headless/targets/2024_porsche_992_gt3_r.json` ; `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md` (titres par grep, puis « Sources » et « Valeurs : réel contre mod ») ; `docs/calibration-references.md` (bandes actuelles).
- À chercher, avec au moins deux sources indépendantes quand elles existent :
  1. Voiture : masse d'homologation et masses BoP 2024 (SRO, FIA WEC LMGT3), puissance et couple sous BoP, régime maxi, rapports de boîte et de pont, empattement, voies, répartition des masses, capacité du réservoir, dimensions et pressions des pneus, disques et étriers, répartition de freinage, valeurs d'appui et de traînée publiées.
  2. Performances : 0-100, 0-200, 100-200 km/h, vitesse de pointe (Monza, Imola), décélération et accélération latérale maximales relevées en télémétrie, distance 200-0.
  3. Imola : longueur officielle, dénivelé, record et pole LMGT3 (WEC 2024) et GT3 (GTWC), vitesses de pointe et vitesses mini par virage issues de télémétrie embarquée publiée (Tamburello, Villeneuve, Tosa, Piratella, Acque Minerali, Variante Alta, Rivazza 1 et 2), secteurs.
  4. Pneu slick GT : dérive et glissement au pic, forme après le pic, sensibilité à la charge, charges maximales, fenêtre de température et de pression (manufacturier, Milliken, Pacejka, essais publiés).
  5. Direction : couple à la colonne ou effort à la crémaillère d'une GT3 (assistance comprise), démultiplication.
- À écrire :
  - le fichier de cibles : bornes et confiance de chaque cible trouvée (`sourced` ou `derived`, calcul dans `note`) ; cibles nouvelles des groupes `straight`, `track`, `ffb`, `limit` (L1-L12 en `estimate` aux bandes initiales ci-dessous, sauf source trouvée) ; ce qui reste introuvable demeure `estimate` ;
  - `SPECIFICATIONS.md` : section « Sources » (titre, organisme, date, URL consultée) et colonne « réel » du tableau, sans toucher à la colonne du manifeste.
- Bandes initiales L1-L12 : L1 5-9 ; L2 0,88-0,98 ; L3 0,35-0,65 ; L4 0,05-0,45 ; L5 0,90-0,97 ; L6 0,07-0,14 ; L7 0,85-0,97 ; L8 0,75-0,95 ; L9 0,40-0,90 ; L10 10-60 ; L11 0-8 ; L12 0-15.
- Scénarios d'itération : `RG_ONLY="cibles"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : 0 `FAIL` (les `ECART` sont attendus et comptés) ; chaque cible `sourced` cite une source consultée pendant ce prompt.
- Acquis proposés : cibles par confiance, `ECARTS`.
