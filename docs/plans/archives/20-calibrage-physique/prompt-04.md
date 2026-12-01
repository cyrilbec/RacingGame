# Prompt 04 — Mesure de départ et faisabilité mouillée

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md).

- Objectif et périmètre : relever l'état de départ des trois voitures face aux bandes, et dire avant tout calage si la constante d'eau peut donner la progressivité demandée (W16). Rien n'est modifié dans `src/`.
- Mesure de départ, depuis la racine, pour chacun des trois dossiers du contrat : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --calibrate-real <véhicule>`. Garder seulement les lignes `REF` et `DUREE` (`Select-String '^REF|^DUREE'`).
- Balayage de faisabilité, GT3 R seulement : la même commande avec `--group wet --wetness-ref-mm <x>` pour x = 0.15, 0.5, 1, 2. Garder les lignes `REF W2`, `W4`, `W6`, `W7`, `W8`, `W9`, `W10`, `W16`.
- Fichier à écrire : `docs/plans/20-calibrage-physique/mesures-depart.md` :
  - un tableau par voiture (Id, valeur, bande, état) copié des lignes `REF`, puis la liste des Id `HORS` et `HORS(est)` avec l'écart en % du bord de bande le plus proche ;
  - un tableau « Balayage » : une ligne par x, une colonne par bande gardée (valeur et état) ;
  - une ligne « Faisabilité W16 : oui, x = … » (plus petit x dont W16 est `OK`) ou « Faisabilité W16 : non » (aucun x).
- Aucun jugement au-delà de cette lecture : pas de calage, pas de recommandation de modèle.
- Scénarios d'itération : aucun ; pas de validation (aucune modification de code).
- Critère de sortie : les trois tableaux et le balayage sont complets (aucune ligne manquante par rapport au contrat) ; Acquis : Id hors par voiture, ligne « Faisabilité W16 » recopiée, durée totale par voiture.
