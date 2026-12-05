# Règles agents : détails par type de tâche

Lu à la demande depuis `AGENTS.md`. Lire uniquement la section utile.

## Scénarios et seuils

- Ajouter ou compléter un scénario quand un comportement nouveau ou corrigé échappe aux assertions existantes.
- `RacingGame.Physics.Headless` couvre règles de conduite, physique, chrono, profils, traitement du retour de force. Physique : pas fixe, entrées reproductibles, tolérances liées au comportement attendu.
- Interactions Godot : scripts `tools/godot/verify_*.gd`.
- Trois classes de contrôles : invariant (`Run` : aucune mesure d'une voiture livrée comparée à un nombre littéral), réglage (`RunTuned` : mesure d'un manifeste, de `surfaces.json` ou d'Imola comparée à une valeur), empreinte (`solver.json`, régénérée par le prompt qui change le comportement). Un contrôle de réglage compare à une cible de `targets/<véhicule>.json` (confiance `estimate` non bloquante) ou à une valeur dérivée du manifeste, jamais à un littéral du réglage courant.
- Ouvrir un chantier de réglage : créer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` (une ligne, commité) ; `RunTuned` rapporte alors `ECART` sans échouer, `tools/verify.ps1` complet est refusé, `tools/verify-quick.ps1` liste les écarts dans `artifacts/verification/ecarts.txt`.
- Fermer le chantier : donner une issue à chaque `ECART` (atteint, rattaché à une cible, réexprimé, supprimé), régénérer les références, supprimer le marqueur ; `RunTuned` vaut alors `Run`. Détails : `src/RacingGame.Physics.Headless/README.md`, section « Mode chantier ».
- Conserver assertions et seuils existants. Changement volontaire d'un comportement vérifié : expliquer et ajuster le scénario.
- Diagnostiquer tout nouvel échec avant de déclarer la validation réussie.
- Un contrôle bloquant ne lit pas l'horloge murale, n'attend pas une durée et n'utilise ni aléa non semé ni culture implicite : temps virtuel (`VirtualClock`, `SteppingClock`), attente d'un état (`HeadlessEnvironment.Until`), graine explicite, `CultureInfo.InvariantCulture`. Le contrôle « architecture : déterminisme » le vérifie ; un fichier ou dossier temporaire se nomme par `HeadlessEnvironment.UniqueName`. Une exception ne s'ajoute qu'à sa liste d'adaptateurs (`DeterminismAdapters`), type par type, avec sa raison.
- Une valeur propre à la machine (durée, µs, cadence mesurée, nombre de fils) s'affiche sur une ligne commençant par `~` : elle n'entre pas dans l'empreinte du contrôle.
- Mesure de temps : `Bench(...)`, corps dans un type de banc déclaré dans `DeterminismAdapters` ; garder à côté un contrôle bloquant de la logique en temps virtuel.
- Doute sur un déterminisme : `./tools/headless-proof.ps1 -Quick` ; écarts : `./tools/compare-headless.ps1`.

## Documentation

- Mettre à jour la doc dans le même changement que la fonctionnalité : `README.md`, `docs/*.md`, README des dossiers touchés, `src/RacingGame.Launcher/README.md` et `SPECIFICATIONS.md` du véhicule.
- Décrire comportement, nouveaux paramètres (rôle, unité, défaut), scénarios ou scripts ajoutés.
- Modifier par sections ciblées.
- La doc décrit l'état actuel. L'historique (ce qui a été retiré, ce qui a changé, les numéros de plan ou de prompt) reste dans les commits et les plans. Pas de lien vers `docs/plans/archives/`.
- Pas de renvoi `fichier:ligne` : on cite le fichier et le symbole.
- Une section vise 800 mots au plus. Au-delà, on la découpe en `###` par sujet.
- Une ligne vise 150 mots au plus. Une cellule de tableau longue devient une liste sous un titre.
- Un fait a une seule source. Les autres documents renvoient par lien vers sa section.
- `python -I tools/check_docs.py` passe après toute modification de doc.

## Sorties de diagnostic

- Écrire traces et rendus dans `artifacts/<nom-de-tâche>/`. Ne jamais les relire en entier ; rapporter les chiffres clés.

## Outils réutilisables

- Scripts dans `tools/`, indexés par `tools/README.md`. Vérifier l'existant avant d'écrire un script ponctuel (importeur Assetto Corsa dans `tools/content/assetto_corsa/`, toolkit GLB).
- Un script réutilisable se range dans `tools/` et s'ajoute à l'index.
