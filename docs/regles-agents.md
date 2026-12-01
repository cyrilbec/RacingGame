# Règles agents : détails par type de tâche

Lu à la demande depuis `AGENTS.md`. Lire uniquement la section utile.

## Scénarios et seuils

- Ajouter ou compléter un scénario quand un comportement nouveau ou corrigé échappe aux assertions existantes.
- `RacingGame.Physics.Headless` couvre règles de conduite, physique, chrono, profils, traitement du retour de force. Physique : pas fixe, entrées reproductibles, tolérances liées au comportement attendu.
- Interactions Godot : scripts `tools/verify_*.gd`.
- Mode chantier (`RunTuned`, `ECART`, marqueur) : voir `src/RacingGame.Physics.Headless/README.md`, section « Mode chantier ».
- Conserver assertions et seuils existants. Changement volontaire d'un comportement vérifié : expliquer et ajuster le scénario.
- Diagnostiquer tout nouvel échec avant de déclarer la validation réussie.

## Documentation

- Mettre à jour la doc dans le même changement que la fonctionnalité : `README.md`, `docs/*.md`, README des dossiers touchés, `controls.md` et `SPECIFICATIONS.md` du véhicule.
- Décrire comportement, nouveaux paramètres (rôle, unité, défaut), scénarios ou scripts ajoutés.
- Modifier par sections ciblées.

## Sorties de diagnostic

- Écrire traces et rendus dans `artifacts/<nom-de-tâche>/`. Ne jamais les relire en entier ; rapporter les chiffres clés.

## Outils réutilisables

- Scripts dans `tools/`, indexés par `tools/README.md`. Vérifier l'existant avant d'écrire un script ponctuel (importeur Assetto Corsa dans `tools/assetto_corsa/`, toolkit GLB).
- Un script réutilisable se range dans `tools/` et s'ajoute à l'index.
