# Prompt 04 — Frottements et pompage du moteur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-moteur.md](contrat-moteur.md).

- Objectif : implémenter la section « Frottements et pompage » : `T_f`, `T_p`, `T_i` et le couple net, en remplacement de `normalDrag` et `dragCompensation` quand `friction` est présent. Le ralenti, le limiteur, la coupure au passage et le calage gardent leurs lois.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/PowertrainModel.cs` (`UpdateEngineCombustion` ~101–150, `drag` ~121–124, `availableNetTorque` ~137–143, `CompleteEngineStep` ~245).
- Bloc absent : chemin historique inchangé, sans branche coûteuse ; 0 allocation par pas.
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=moteur : frottements|calage|carburant|empreinte`.
- Critère de sortie : M1 à M4 verts, empreintes identiques.
