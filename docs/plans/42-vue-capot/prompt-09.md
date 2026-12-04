# Prompt 09 — Revue du diff

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-support-capot.md](contrat-support-capot.md), [contrat-camera-capot.md](contrat-camera-capot.md).

- Préalable : lire `docs/plans/42-vue-capot/constats-rendu.md`. Si un défaut de rendu y est marqué `défaut` sans prompt correspondant dans l'index, s'arrêter : `Bloqué (plan à compléter par /write-plan 42 : défauts de rendu non planifiés)`.
- Lire `git diff main...HEAD`. Vérifier :
  - les signes et les unités du support (contrat : repère ISO, pitch > 0 nez en bas, roll > 0 côté droit en bas) ;
  - que le support ne nourrit jamais le solveur ;
  - aucune allocation dans `Step`, la publication et l'échantillonnage ;
  - le repère de `AngularVelocityRadPerSec` ;
  - la remise à zéro à chaque tentative ;
  - la moyenne d'image au changement de tentative ;
  - la règle de frontière (le client ne calcule rien) ;
  - l'absence d'effet de bord sur la caméra arrière (`RearTilt`).
- Corriger les erreurs de signe et d'unité, ou les signaler. Ne pas modifier les scénarios du plan ni leurs seuils.
- Pas de test pendant le développement : ne lancer ni build, ni RG_ONLY, ni verify-quick, ni Godot. Le code est écrit par lecture du contrat ; l'utilisateur teste en fin de plan (prompt 10).
- Critère de sortie : compte rendu des points vérifiés, corrections faites ou signalées.
