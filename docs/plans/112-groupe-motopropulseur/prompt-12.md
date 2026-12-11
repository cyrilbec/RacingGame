# Prompt 12 — Revoir la physique du groupe motopropulseur

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-moteur.md](contrat-moteur.md), [contrat-hybride.md](contrat-hybride.md), [contrat-freins.md](contrat-freins.md).

- Relire `git diff main...HEAD`. Vérifier :
  - signes, unités (bar et Pa, tr/min et rad/s, kJ et J, °C et K) ;
  - double comptage du frein moteur ;
  - conservation de l’énergie hybride ;
  - quota et énergie en `double`, Reset et sauvegarde ;
  - chemins historiques au bit près, 0 allocation par pas, lecture des sorties sans retour sur le solveur.
- Corriger ou signaler les erreurs. Ne pas modifier les scénarios du Prompt 01 ni leurs seuils.
- Scénarios d’itération : ceux des chemins modifiés.
- Critère de sortie : revue close ou écarts bloquants tracés.
