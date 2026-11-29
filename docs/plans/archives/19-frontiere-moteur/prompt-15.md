# Prompt 15 — Revue du diff

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-repere.md](contrat-repere.md), [contrat-gamehost.md](contrat-gamehost.md).

- Objectif et périmètre : relire `git diff main...HEAD` (hors `docs/plans/`) et corriger les erreurs. Signaler dans le compte rendu ce qui demande une décision.
- Points à vérifier :
  - **Repères** : signes et ordre des composantes des trois préréglages ; aucune conversion en dehors d'`EngineCoordinates` et de `CoordinateConverter`.
  - **Déterminisme** : `fingerprints/solver.json` inchangé (`git diff main...HEAD -- '**/fingerprints/**'` vide). Ordre de composition de `GameHost.Start` identique à la séquence de l'inventaire. Aucun `float`/`double` changé dans un calcul déplacé.
  - **Threads** : un seul écrivain par état partagé ; pas de nouveau verrou ; API Godot sur le thread principal seulement ; `Tick` et `SendAction` jamais appelés depuis un autre thread.
  - **Allocations** : `Tick`, `Fill`, `CameraRig.Update` sans fermeture, LINQ ni boxing.
  - **Données** : valeurs par défaut des réglages définies une seule fois ; migration `.cfg` avec les mêmes clés que l'ancien code (`git show main:<fichier>`).
  - **JSON** : options identiques avant et après pour chaque contexte (casse, commentaires, énumérations, convertisseurs).
  - **Fichiers** : 500 lignes au plus, aucun code mort laissé par les déplacements (anciens fichiers client vidés supprimés, `.uid` compris).
- Scénarios intouchables : ne modifier aucun fichier `*Scenarios.cs` ni seuil ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : ceux des fichiers corrigés ; fin de prompt : headless complet.
- Critère de sortie : liste des points vérifiés avec résultat, corrections commitées.
