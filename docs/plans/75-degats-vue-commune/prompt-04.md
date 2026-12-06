# Prompt 04 — Unreal lit le bloc Damage, exceptions retirées

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md) (« Arbitrage » et « Surface d'affichage »), [contrat-preuves.md](contrat-preuves.md).

- Objectif : Unreal lit dans le bloc `damage` de la vue les mêmes champs d'issue L qu'au prompt 03 et les affiche dans la surface retenue, avec le même texte (libellés, unités, décimales) ; retirer de `FrontiereClientScenarios.cs` les entrées `Damage.*` de `ReadElsewhere` des champs lus par les deux clients, la constante `DamageReason` si plus utilisée, et les entrées `Damage.*` de `UnrealNotRead` (plan 72).
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingCarDamage.cpp` (39-45, lecture actuelle), la surface désignée par l'inventaire (`RacingHud.cpp` ~222 : modèle du texte de panne), noms C en snake_case de `rg_damage_view` (type déjà utilisé par `URacingCarDamage::Present`, `RacingCarDamage.cpp` 34-45 ; en-tête écrit par `NativeHeaderWriter`).
- Contraintes : mêmes que le prompt 03 ; aucune version d'API, aucun export ; `src/RacingGame.Host`, `Physics`, `Session` intouchés. Une seule instance d'Unreal à la fois ; Unreal absent : `AVERT`, validation partielle signalée.
- Ne pas modifier `FrontiereDegatsClientsScenarios.cs` ni les seuils ; seules les entrées du lot sont retirées. Ne pas toucher aux fichiers Godot du prompt 03.
- Scénarios d'itération : `RG_ONLY=dégâts lus par les deux clients|champs consommés|client factice|équivalence dégâts|architecture` ; puis `./tools/unreal/build.ps1` et `./tools/unreal/test.ps1`.
- Critère de sortie : D vert (décisions en attente listées au compte rendu) ; « champs consommés (Unreal) » vert ; compilation et tests Unreal passés ou `AVERT`. Essai en jeu à lister : Unreal, même choc qu'en Godot, mêmes valeurs.
