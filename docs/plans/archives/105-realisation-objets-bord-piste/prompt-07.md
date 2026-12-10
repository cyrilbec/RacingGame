# Prompt 07 — Finalisation et validation complète

Modèle : Haiku, thinking low

- Précondition : prompt 06 Fait. Aucun nouveau comportement ni nouveau périmètre.
- Mettre à jour la documentation pour décrire le comportement livré, les manifestes, unités, valeurs par défaut, circuits activés et limites mesurées.
- Lancer la suite headless complète depuis la racine : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles`, puis `./tools/verify-quick.ps1` complet ; `-ImportAssets` seulement si des ressources restent à importer. Consigner exactement les échecs.
- Comparer les échecs au commit de base sans corriger ceux qui sont préexistants. Corriger une régression dans ce prompt ; au plus deux tentatives ciblées, puis signaler le blocage.
- Exécuter `python -I tools/check_plans.py`, `python -I tools/check_docs.py`, `git diff --check`. Archiver le plan selon `docs/plans/README.md` seulement si les validations passent ; si elles échouent, laisser le plan ouvert et expliquer pourquoi.
- Préparer l'essai Godot à Sebring : mur rigide témoin, pneus en choc frontal et oblique, deux impacts encadrant le seuil du panneau, puis redémarrage. Fournir véhicule, zones, vitesses cibles et résultat attendu pour chaque manœuvre. Recueillir le retour utilisateur sur les objets manquants ou mal identifiés, puis corriger et régénérer le manifeste.
- Critère de sortie : validations complètes documentées, plan archivé seulement si autorisé par leurs résultats, essais matériels/en jeu restants listés.
