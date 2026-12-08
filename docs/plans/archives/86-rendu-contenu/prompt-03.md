# Prompt 03 — Ressources Poly Haven

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-polyhaven.md](contrat-polyhaven.md), [contrat-sondes.md](contrat-sondes.md).

- Préalable : S6 positive ; sinon `Bloqué (information manquante : Poly Haven injoignable)`.
- Objectif : `tools/unreal/fetch-polyhaven.ps1` (`-Select`, défaut, `-Check`), manifeste `tools/unreal/polyhaven.json` et `tools/unreal/polyhaven-credits.md` produits par `-Select` puis versionnés ; fichiers téléchargés dans le magasin ; import Unreal des textures et modèles : `tools/unreal/rg_polyhaven_import.py`, appelé par `tools/unreal/import_content.py` `main()` (~753-800) avant les matériaux du circuit.
- Requêtes HTTP : agent générique, aucun identifiant ni en-tête personnel. Noms des cartes : ceux de S6.
- `tools/unreal/prepare.ps1` : appelle `fetch-polyhaven.ps1` (défaut) avant l'import ; `-Check` de `prepare.ps1` signale une ressource Poly Haven absente.
- Index des outils (`tools/README.md` ou l'index existant) : une ligne pour le script.
- Scénarios d'itération : aucun scénario headless ; `fetch-polyhaven.ps1 -Check` (code 0 après téléchargement), puis `tools/unreal/import-content.ps1 -Stage imola_2024 -Vehicle porsche_992_gt3_cup` (journal `RG_IMPORT` : ressources Poly Haven importées, aucune erreur).
- Critère de sortie : manifeste de 8 entrées (5 textures, 3 modèles), empreintes vérifiées, import sans erreur.
