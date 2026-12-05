# Prompt 02 — Temps virtuel : boucle, FFB, pilote

Modèle : Sonnet, thinking high (fils temps réel, invariant 0 allocation, aucune assertion perdue)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-temps-virtuel.md](contrat-temps-virtuel.md), [contrat-audit.md](contrat-audit.md), [contrat-lanceur.md](contrat-lanceur.md).

- Objectif : les contrôles bloquants de la section « Prompt 02 » de `contrat-audit.md` ne dépendent plus de l'horloge murale ni de la charge : même verdict et même sortie à chaque passe.
- Fichiers de départ : ceux du tableau (symboles et lignes donnés) ; modèles : `RealtimeLoopScenarios.cs` (`CatchUpAfterLongStall`, `MetricsReadsKeepCompletedWindow`), `VirtualClock.cs`, `FfbMeter.cs` l. 34. Enregistrements : `Program.cs` l. ~355-356, ~662-665, ~706-718.
- `RealtimeAllocationScenarios` : les trois contrôles d'allocation repassent de `Bench(...)` à `Run(...)` en temps virtuel ; `WorstCaseLateness` reste `Bench`. Si une mesure d'allocation varie d'une passe à l'autre (code recompilé en cours de mesure), le noter dans le compte rendu avec les chiffres : le prompt 06 tranche.
- Interdits : élargir un seuil, retirer une assertion, toucher au solveur ou à `fingerprints/`. Un seuil en temps réel devient le même seuil en temps virtuel, ou va au banc (contrôle bloquant de la logique gardé).
- Scénarios d'itération : `RG_ONLY="défaut de simulation|runtime DirectInput|Fréquence FFB|FFB : processeur|vibrations des roues|axes rapides|zéro allocation"` ; puis 3 passes de ces contrôles avec des `RG_RESULTS` distincts, dont une `RG_ORDER=shuffle` et une sous charge (un `powershell -NoProfile -Command "while(1){}"` par processeur logique, tués après la passe) : verdicts et empreintes identiques.
- Critère de sortie : contrôles verts, empreintes stables sur les 3 passes, plus aucun `Thread.Sleep`, `DateTime.UtcNow` ni `Stopwatch.GetTimestamp` décisif dans ces fichiers hors corps de banc.
