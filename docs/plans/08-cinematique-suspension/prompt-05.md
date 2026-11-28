# Prompt 05 — Porsche et Mercedes : points d'ancrage

Modèle : Sonnet, thinking high (estimation sourcée et recalage, peu de code).

Contrats à lire : [contrat-cinematique.md](contrat-cinematique.md).

- Type de train avant et arrière de la 992 GT3 R et de la Mercedes-AMG GT3 Evo, à sourcer ; points d'ancrage estimés à partir des cotes publiques (voies, empattement, jantes, chasse et inclinaison de pivot actuelles), marqués « estimation » dans la `SPECIFICATIONS.md` de chaque voiture (section « Suspension et cinématique »). Ajouter le bloc `kinematics` aux deux `vehicle.json`.
- Recaler les raideurs au combiné de chaque voiture pour garder ses fréquences de caisse actuelles ; comparer aux mesures du Prompt 01 (refaites pour la Mercedes) et aux gardes de la fiche cible.
- Régénérer les empreintes du solveur des deux voitures, écart expliqué ; scénarios Mercedes équivalents à ceux de la Porsche.
- Essais Moza R12 V2 (les deux voitures) : vibreurs, freinage en courbe, compressions, transitions.
