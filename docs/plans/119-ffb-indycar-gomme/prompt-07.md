# Prompt 07 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-masse-bande.md](contrat-masse-bande.md).

- Objectif et périmètre : relire `git diff main...HEAD` (solveur, câblage, parseur, rapport, données) et corriger les erreurs de signe, d'unité ou de branche (adhérence, glissement, `fz ≤ 0`, borne de déflexion), ou les signaler.
- Points à vérifier : égalité au bit quand `beltMassKg` est absent ; vitesse de ceinture remise à zéro, écrite et relue avec la déflexion ; aucune allocation dans le pas ; amortissement dérivé selon le contrat, sans paramètre saisi ; sources présentes pour chaque valeur de manifeste changée.
- Fichiers de départ : la sortie de `git diff main...HEAD --stat`, puis les fichiers listés.
- Ne pas modifier `BeltMassScenarios.cs`, `FfbTextureReport.cs` ni leurs seuils.
- Scénarios d'itération : `RG_ONLY="masse de bande|Empreinte|texture FFB"` ; fin de prompt : headless complet si un fichier de `src/` a changé.
- Critère de sortie : défauts corrigés ou listés ; suite verte.
- Acquis à proposer : défauts trouvés et corrigés, ou « aucun ».
