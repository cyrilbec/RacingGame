# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : documentation, mesure finale, validation complète, archivage. Pas de nouvelle fonctionnalité.
- Documentation :
  - `docs/ARCHITECTURE.md` :
    - « Points d'extension », puce « Autre solveur » : `IVehicleStepSource` est facultatif, avec pas léger et empreinte des roues ;
    - « Flux d'une commande » : une `PublishedStep` par lot ;
    - « Couplages à surveiller » : parallélisme par grappes, journal `_wheel`, `ReadsSharedTrackState`.
  - `src/RacingGame.Session/README.md` : section courte « Adversaires en parallèle » (grappes, travailleurs, repli série).
  - Si les prompts 05 à 07 sont sans objet, ne documenter que le pas léger.
- Mesure : trois lancements isolés de `charge à 31` (et de `charge sur circuit` s'il existe) ; médianes.
- Validation : `./tools/verify-quick.ps1` complet. Une correction de code délicate est confiée à un sous-agent `sonnet` (`AGENTS.md`).
- Archivage et essai en jeu : `docs/plans/README.md`, « Checklist de fin de plan ». Essai à demander à l'utilisateur :
  - Porsche 992 GT3 Cup, spéciale de référence, physique à 2 000 Hz ;
  - lancement avec `-- --opponents` et 31 identifiants ;
  - panneau F8 : `calcul` moyen sous 0,5 ms et `lots abandonnés` à 0 pendant deux tours, départ compris ;
  - adversaires fluides, sans à-coup.
- Acquis proposés : médianes finales comparées à la référence ; résultat de la validation complète.
- Critère de sortie : validation complète réussie, plan archivé, essai en jeu demandé.
