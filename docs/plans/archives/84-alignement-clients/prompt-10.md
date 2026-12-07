# Prompt 10 — Tests Unreal : présentation et caméra libre

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-tests-unreal.md](contrat-tests-unreal.md).

- Objectif : écrire les tests « Présentation » du contrat dans `Source/RacingGame/Tests/VerificationPresentationTest.cpp`, avec les enveloppes du prompt 08.
- Fichiers de départ : `Source/RacingGame/Tests/HostLifecycleTest.cpp`, `TiresKeychainTest.cpp` (modèle de test de pneus) ; scripts et relais Godot cités par le contrat ; `tools/unreal/test.ps1`.
- Retirer les entrées « prompt 10 » de `Derogation["Unreal"]` : la table doit être vide.
- Scénarios d'itération : `RG_ONLY=frontière : couverture du contrat`.
- Critère de sortie : le scénario passe, toutes tables de dérogations vides ; `./tools/unreal/test.ps1` réussit (Unreal absent : `AVERT`).
