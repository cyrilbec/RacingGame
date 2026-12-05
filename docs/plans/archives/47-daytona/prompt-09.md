# Prompt 09 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-contact-pente.md](contrat-contact-pente.md).

- Objectif : relire `git diff main...HEAD` pour les erreurs de signe, d'unité et de portée ; corriger les erreurs sûres, signaler les autres. Aucune fonctionnalité nouvelle.
- Points imposés : sans la clé, chemin de `TrySampleTireContact` identique au bit à `main` ; Imola et Sebring sans la clé ; aucune allocation ajoutée dans le pas ; effet du drapeau aux jonctions plat/relevé et sur les vibreurs (normale interpolée du centre) ; autres requêtes de sol touchées par un dévers de 31° et non couvertes (les lister, sans les modifier) ; aucun GLB ni texture suivi par git.
- Fichiers de départ : le diff seul, plus les symboles qu'il touche. Ne pas relire `content/stages/daytona/*.json` en entier.
- Scénarios intouchables : `TireContactSlopeScenarios.cs` et leurs seuils.
- Scénarios d'itération : `RG_ONLY=dévers|json` si une correction touche le code.
- Critère de sortie : constats classés « corrigé » ou « signalé ».
