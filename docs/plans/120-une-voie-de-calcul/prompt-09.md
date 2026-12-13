# Prompt 09 — Revue et bancs

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-voie-unique.md](contrat-voie-unique.md), [contrat-donnees.md](contrat-donnees.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : relire `git diff main...HEAD` (hors `docs/plans/`) et mesurer le coût final.
- Revue, points à vérifier :
  - aucune expression conservée n'a changé d'ordre ni de type flottant ;
  - aucun champ de `VehicleSimulator` n'est devenu sans lecteur ni sans écrivain ;
  - `SaveState` et `LoadState` restent symétriques ;
  - signe de la poussée de carrossage : vers l'intérieur de la voiture pour un carrossage négatif ;
  - unités des clés migrées (rad, 1/rad, 1/rad²) ;
  - messages d'erreur conformes aux contrats ;
  - aucun contrôle supprimé sans ligne dans l'inventaire.
  Une erreur se corrige ici si elle est locale. Sinon, ou si la correction toucherait un scénario ou un seuil : `Bloqué (revue : …)`.
- Bancs, machine au repos, un contrôle à la fois :
  - `RG_ONLY="coût du pas par voiture"` avec `--bench`, comparé au tableau du prompt 01. Seuil d'arrêt : +3 % sur la moyenne ou le 99e centile pour une voiture, confirmé par une seconde mesure ; alors `Bloqué (coût : <voiture>, avant → après)`.
  - `RG_ONLY="Fréquences temps réel par défaut|Fréquence physique 2 000 Hz|peloton de 31 adversaires"` avec `--bench` : tout `AVERT` est signalé, puis confirmé au repos par une seconde mesure.
- Ne modifier ni `fingerprints/*.json` ni les scénarios.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau|carrossage|modèle obligatoire|données du pneu"` après toute correction.
- Critère de sortie : revue sans erreur restante ; tableau des coûts « avant → après » par voiture et par fréquence dans le compte rendu (à reporter en Acquis) ; aucun `AVERT` confirmé.
