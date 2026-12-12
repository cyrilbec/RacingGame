# Prompt 02 — Politique d'évolution et README de l'hôte

Modèle : Haiku, thinking low

Contrats à lire : [contrat-politique.md](contrat-politique.md).

- Objectif et périmètre : ajouter la sous-section « Évolution du contrat » à `docs/ARCHITECTURE.md` (sous « Frontière client ») selon le contrat ; corriger `src/RacingGame.Host/README.md` : section « Historique des versions d'API C et de FrameView » complétée jusqu'aux valeurs actuelles (lues dans `FrameView.CurrentVersion` et `RG_API_VERSION`, une ligne par version manquante avec « plan inconnu » si l'historique git ne le donne pas en une commande `git log -S`), phrase d'en-tête qui renvoie aux deux constantes ; étape 2 de « Ajouter un champ à FrameView » sans valeur recopiée. Lien de la nouvelle section vers ce README.
- Fichiers de départ : `docs/ARCHITECTURE.md` (titre `### Frontière client`), `src/RacingGame.Host/README.md` (titres cités), `src/RacingGame.Host.Contract/FrameView.cs` (`CurrentVersion`), `src/RacingGame.Host.Native/include/rg_host.h` (`RG_API_VERSION`).
- Aucun code modifié.
- Scénarios d'itération : `python -I tools/check_docs.py`.
- Critère de sortie : `check_docs.py` sans erreur ; Acquis : titre exact de la nouvelle section.
