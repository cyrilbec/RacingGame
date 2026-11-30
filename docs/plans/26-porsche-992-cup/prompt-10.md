# Prompt 10 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-repere.md](contrat-repere.md), [contrat-rayon.md](contrat-rayon.md), [contrat-physique.md](contrat-physique.md).

- Objectif : relire `git diff fb0f344...HEAD` (base de la branche) et corriger les erreurs de signe, d'unité, de repère et d'essieu.
- Points à vérifier : chaque site de `WheelRadius(front)` a le bon essieu (index de roue) ; sites « essieu moteur » inchangés ; `FrameView`/`SessionInfo` sans accès direct du client à `Physics` ; conversions AC (x vers la gauche, z vers l'avant ; points de suspension avec x vers l'intérieur, signe de y pour les roues droites) ; degrés/radians (`STEER_LOCK`, carrossage, angles d'aileron) ; facteur de couple ; signe de CL ; freins par roue ; ressorts et amortisseurs ramenés par MR².
- Contrôle de cohérence de la Cup, à écrire dans le compte rendu : valeurs **réel** du contrat physique bien appliquées (cylindrée, réduction, masse, empattement), aucune aide chargée, masse totale, répartition avant (attendue 0,404 ± 0,01), vitesse maxi en 6e au rupteur (8 750 tr/min, rayon 0,355 : 8 750 / (1,071 × 3,7375) tr/min de roue → ≈ 293 km/h), angle de braquage maxi.
- Ne pas modifier les scénarios ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : ceux des fichiers corrigés ; fin de prompt : headless complet.
- Critère de sortie : corrections commitées ou « aucune » ; liste des points vérifiés.
