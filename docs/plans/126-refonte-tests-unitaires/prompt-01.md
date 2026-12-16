# Prompt 01 — Inventaire et classement des contrôles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-classement.md](contrat-classement.md).

- **Objectif** : classer chaque site d'enregistrement de contrôle de l'ancienne suite (unitaire, architecture, reste), sans rien modifier au code.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Registres/SuiteContext.cs` (`SuiteContext.Run`), les 21 `Registres/*Checks.cs` du même dossier et `src/RacingGame.Physics.Headless/Registres/CircuitChecks.cs`, `src/RacingGame.Physics.Headless/Program.cs` (appels `Register`), `src/RacingGame.Physics.Headless/Runner/CheckRegistry.cs` (`CheckRegistry.Run`). Le sous-agent ne cherche rien d'autre que les classes appelées par les sites.
- **Étapes** :
  1. Build Release de `src/RacingGame.Physics.Headless`, puis `RG_LIST=1` (sans `--bench`) : sortie dans `controles-avant.txt`, dossier du plan, une ligne par libellé, sans autre ligne.
  2. Écrire `inventaire.py` (Python 3, lancé avec `python -I`) qui lit les registres et produit `inventaire.tsv` au format du contrat, y compris les colonnes `labels` (rapprochées de `controles-avant.txt` par le préfixe littéral du modèle) et `harness`.
  3. Classer par les marqueurs du contrat, puis lire chaque cas douteux (marqueur absent mais boucle longue, classe mixte) et trancher dans `note`. Pour les sites d'architecture, choisir la cible (`compilation:<code>`, `analyseur:<RGnnnn>` ou `test:<raison>`) : par défaut `test`, avec la raison écrite.
  4. Répartir les sites unitaires de Physics en lots A et B. Écrire `inventaire.md` : décomptes par catégorie et par cible, nombre de sites et de libellés par lot, règles d'architecture avec leur cible, liste des sites `reste` par raison, cas tranchés. Si le total des sites unitaires hors Physics dépasse 70, le dire en tête (le prompt 09 en tient compte).
- **Ne pas modifier** : aucun fichier hors du dossier du plan. Les décomptes viennent du script, pas de l'estimation de la fiche (244 unitaires, 80 d'architecture).
- **Contrôles** : la somme des `labels` égale le nombre de lignes de `controles-avant.txt` ; `python -I tools/check_plans.py`.
- **Critère de sortie** : commit `docs(plan 126): inventaire des contrôles`. Compte rendu : décomptes par catégorie et par cible, taille des lots, écarts de somme.
