# Prompt 04 — Mesure de départ

Modèle : Haiku, thinking low

Contrats à lire : [contrat-references.md](contrat-references.md).

- Objectif et périmètre : relever l'état de départ des deux voitures face aux bandes, sans rien modifier dans `src/`.
- Commandes, depuis la racine : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --calibrate-real 2024_porsche_992_gt3_r`, puis la même avec `mercedes_amg_gt3`. Garder seulement les lignes `REF` (`Select-String '^REF'`).
- Fichier à écrire : `docs/plans/20-calibrage-physique/mesures-depart.md` : un tableau par voiture (Id, valeur, bande, OK/HORS) copié des lignes `REF`, puis la liste des Id `HORS` avec l'écart en % du bord de bande le plus proche.
- Scénarios d'itération : aucun ; pas de validation (aucune modification de code).
- Critère de sortie : les deux tableaux sont complets (aucune ligne manquante par rapport au contrat) ; Acquis : liste des Id `HORS` par voiture.
