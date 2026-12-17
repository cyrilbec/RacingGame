# Prompt 03 — Résolution des liaisons sans allocation

Modèle : Sonnet, thinking high (égalité au bit et zéro allocation dans le chemin par image)

Contrats à lire : [contrat-conception.md](contrat-conception.md) (sections A et B).

- Objectif : `BindingResolver.Resolve` réutilisable sans allocation, même résultat que l'existant au bit.
- Fichiers de départ : `src/RacingGame.Controls/BindingResolver.cs` (`BindingResolver.Resolve`, `ResolvedControls`, `ResolvedDigital`, `ResolvedAction`), `src/RacingGame.Controls/ControlDevices.cs` (`DeviceMatcher.Resolve`, `DeviceSample.TryRead`), `src/RacingGame.Controls/FastAxisMap.cs` (même règle « dernière ligne gagne »), `tests/RacingGame.Controls.Tests/` (`AllocationsPilotageTests`).
- Étapes :
  1. Basculer `Resolution_sans_allocation_existante` (prompt 01) sur la surcharge `reuse`, le renommer `Resolution_sans_allocation` et retirer son `Skip` (section A) ; il doit échouer (API absente) tant que la surcharge manque.
  2. Ajouter la surcharge `Resolve(profile, samples, reuse)` et le constructeur public vide de `ResolvedControls` (section B). Éliminer dans `DeviceMatcher.Resolve` et `BindingResolver` les allocations par appel : tableau `devices`, dictionnaire des correspondances, fermetures, `First`, nouveaux `ResolvedDigital`. Un `DeviceMatcher.Resolve` qui renvoie un objet neuf appelle une variante sans allocation ajoutée à côté (l'existante reste, mêmes résultats).
  3. `BindingResolver.Resolve(profile, samples)` (sans `reuse`) garde son comportement : il appelle la surcharge avec une instance neuve.
  4. Ne pas modifier `Resolution_identique_a_la_reference` ni ses jeux : il doit rester vert, et la surcharge est aussi comparée à la référence.
- Ne pas toucher `CommandGates.cs`, `DrivingCommandMapper.cs` (prompt suivant), ni `FastAxisMap.cs`.
- Validation : `./tools/test.ps1 -Palier unit,architecture` ; puis `-Only AllocationsPilotageTests.Resolution` doit exécuter au moins 2 tests PASS.
- Critère de sortie : tests de résolution verts, `Mappeur_sans_allocation` toujours suspendu (le mappeur n'est pas fini), build propre. Commit de `src/RacingGame.Controls/` et des tests.
