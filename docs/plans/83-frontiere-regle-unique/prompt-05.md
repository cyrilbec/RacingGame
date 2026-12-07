# Prompt 05 — Inventaire des constantes de règle recopiées

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-constantes.md](contrat-constantes.md).

- Objectif : remplir la table du contrat, exhaustive ; aucune modification de code.
- Méthode : lister les portages par grep des commentaires Unreal citant un original Godot (`\b[A-Z]\w+\.(cs|gdshader)\b` dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/*.{cpp,h}` et `tools/unreal/*.py`, ~67 lignes) ; pour chaque paire, comparer les littéraux numériques des deux fichiers ; ajouter les littéraux Unreal égaux à une constante de `SceneConstants`, `HostBufferLimits` ou un `RG_*` de `rg_host.h`.
- Points déjà relevés (à confirmer, valeurs et lignes) : fenêtre du graphe FFB 2,5 s (`ForceFeedbackGraph.cs:9` ↔ `RacingHud.cpp:591`) ; âge maximal d'un échantillon FFB 0,25 s (`FfbTelemetryHud.cs:15` ↔ `RacingHud.cpp:591`) ; durée de notice 1,5 s (`MinimalHud.cs` ↔ non retrouvée côté Unreal) ; gain d'attitude 2 (`SuspensionHubView.cs:19` ↔ `RacingHud.cpp:188`) ; pages d'écran de bord AMG 3 et générique 5 ; capacités 1200 (FFB, `RacingHud.cpp:589`), 4096 gouttes, film d'eau 256.
- Pour chaque ligne : tri (règle, rendu, déjà au contrat) selon la règle du contrat, nom de contrat proposé pour les « règle ». Valeur différente entre les clients : ligne gardée, colonne Tri = « écart : <valeurs> », sans décider.
- Ne pas lister : couleurs, pixels, résolutions de cibles de rendu, exclus du contrat ; une ligne de synthèse en fin de table compte ce qui est écarté par catégorie.
- Itération : aucune. Fin : `python -I tools/check_plans.py`.
- Critère de sortie : table remplie ; chaque « règle » et « déjà au contrat » a ses deux emplacements (fichier:ligne).
