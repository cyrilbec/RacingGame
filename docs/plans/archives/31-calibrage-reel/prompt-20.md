# Prompt 20 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-tests.md](contrat-tests.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : relire tout le diff de la branche (`git diff main...HEAD`, par fichier, en filtrant : `--stat` d'abord, puis les fichiers de code et de données ; ni `.glb`, ni artefacts). Corriger les erreurs trouvées ou les signaler. Aucune fonctionnalité, aucun recalage.
- Points de contrôle :
  1. **Solveur** (journal, « Changements du solveur ») : pour chaque loi ajoutée, signe et unité de chaque terme (ISO 8855, SI), continuité, comportement aux limites (vitesse nulle, charge nulle, glissement nul), absence de division sans garde ; 0 allocation dans `Step`, ni interface, ni virtuel, ni LINQ ; clé de manifeste facultative dont l'absence redonne l'ancien comportement ; `SolverRevision.Current` incrémenté ; contrôle invariant présent.
  2. **Physique pure** : aucun terme sans loi physique citée, aucun cas particulier par voiture dans le code (`grep` des identifiants de voiture dans `src/RacingGame.Physics`), aucun coefficient de grip dépendant de la vitesse hors loi de frottement documentée.
  3. **Manifestes** : chaque valeur modifiée figure au journal avec sa source et dans le `SPECIFICATIONS.md` ; aucune valeur hors plage réelle ; cohérence des unités (couples de frein par roue, masses en kg, angles en rad dans le manifeste).
  4. **Cibles** : chaque cible `sourced` a une source consultable ; aucune bande élargie entre `main` et `HEAD` sans source nouvelle (comparer les bornes aux valeurs migrées du prompt 03 par `git log -p` sur `targets/`).
  5. **Contrôles** : aucun contrôle classé invariant au prompt 02 n'a été modifié, reclassé ou supprimé depuis (comparer la liste des libellés `Run(` au commit du prompt 02 et à `HEAD`) ; chaque suppression du prompt 19 a sa raison dans `tri-controles.md` ; marqueur absent.
  6. **Fréquences** : 1000 Hz de physique, cadence du retour de force et tolérances de cadence inchangées.
  7. **Frontière client** : aucun accès nouveau du client hors de `RacingGame.Host`.
- Une erreur de signe, d'unité ou de règle : la corriger, avec un contrôle headless qui échoue avant et réussit après. Un doute de modélisation : le signaler dans le compte rendu, sans retoucher.
- Ne pas modifier les seuils, les cibles ni les manifestes, sauf erreur d'unité manifeste (alors remesurer la voiture concernée et régénérer les empreintes).
- Scénarios d'itération : ceux des corrections faites ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : sept points traités, chacun avec « conforme » ou la liste des corrections ; headless complet 0 `FAIL`.
