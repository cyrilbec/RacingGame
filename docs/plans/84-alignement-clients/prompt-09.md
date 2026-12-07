# Prompt 09 — Tests Unreal : commandes

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-tests-unreal.md](contrat-tests-unreal.md).

- Objectif : écrire les tests « Commandes » du contrat dans `Source/RacingGame/Tests/VerificationCommandsTest.cpp`, avec les enveloppes du prompt 08.
- Fichiers de départ : `Source/RacingGame/Tests/HostLifecycleTest.cpp` (création de session), `HostTestSettings.h` ~13 ; scripts Godot cités par le contrat (assertions à reproduire) ; `tools/unreal/test.ps1`.
- Retirer les entrées « prompt 09 » de `Derogation["Unreal"]`.
- Scénarios d'itération : `RG_ONLY=frontière : couverture du contrat`.
- Critère de sortie : le scénario passe ; `./tools/unreal/test.ps1` réussit, nouveaux tests compris (Unreal absent : `AVERT`).
