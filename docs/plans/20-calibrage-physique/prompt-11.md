# Prompt 11 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Objectif et périmètre : relire `git diff main...HEAD` (code des bancs, manifestes, constantes d'eau) et corriger les erreurs de signe, d'unité ou de cadence, ou les signaler.
- Points à contrôler :
  - bancs à 1000 Hz ; δ = braquage volant / `SteeringRatio` ; K en °/g (rad → deg une seule fois) ; virage à gauche, lacet positif ; a_y en g avec `g = 9.80665` ;
  - T90 et dépassement mesurés depuis t0 (50 % du braquage) ; moyennes de régime établi sur la fenêtre du contrat ;
  - ratios mouillés : dénominateur slick sec, même vitesse ; décélérations prises dans la bonne fenêtre de vitesse ;
  - enveloppe sèche identique au bit avec et sans le paramètre d'eau ;
  - manifestes : valeurs dans des plages physiques, sources consignées dans `SPECIFICATIONS.md`, mêmes multiplicateurs mouillés pour les deux voitures ;
  - 0 allocation dans `Step` et aucun effet synthétique (règles de `docs/ARCHITECTURE.md`).
- Ne pas modifier `CalibrationTargets.cs`, `CalibrationTargetScenarios.cs` ni les seuils des scénarios ; un seuil faux = `Bloqué (échec : …)`. Une correction de banc qui déplace une mesure hors bande : la signaler, ne pas recaler.
- Scénarios d'itération : `RG_ONLY="banc réel|calibrage réel"` ; fin de prompt : headless complet.
- Critère de sortie : aucune erreur de signe ni d'unité restante ; Acquis : corrections faites ou « aucune ».
