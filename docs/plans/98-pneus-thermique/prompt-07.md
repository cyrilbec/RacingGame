# Prompt 07 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-thermique.md](contrat-thermique.md), [contrat-depart.md](contrat-depart.md).

- Objectif : relire `git diff main...HEAD` contre les contrats.
- Points à vérifier : signes des échanges (chaque flux va du chaud vers le froid), unités (W, J/°C, bar relatif/absolu), températures lues avant le pas, conservation de l'énergie de glissement (somme des `w_c` = 1), chemin sans bloc intact, aucune allocation dans le pas, `Save`/`Load` complets, couvertures appliquées à chaque `Reset`, frontière client respectée, valeurs calibrées dans les bornes.
- Corriger les erreurs de signe ou d'unité ; signaler le reste. Ne modifier ni les scénarios ni leurs seuils.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1` sur ce qui est corrigé. Fin de prompt : headless complet si du code a changé.
- Critère de sortie : liste des constats (corrigés ou signalés) dans le compte rendu.
