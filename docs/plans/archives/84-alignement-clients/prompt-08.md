# Prompt 08 — Unreal : liaison des exports de vérification

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-tests-unreal.md](contrat-tests-unreal.md).

- Objectif : pointeurs, `Resolve` et enveloppes de la table « Liaison » du contrat, sans test (prompts 09 et 10).
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostApi.h` (~21-60, modèle `SetAnchors` ~44), `RacingHostApi.cpp` (`Resolve` ~41-80), `RacingHostSubsystem.h/.cpp` (modèle `SetWiperGeometry` ~205) ; signatures dans `src/RacingGame.Host.Native/include/rg_host.h` ~531-587.
- Un export absent de la DLL fait échouer le chargement (`bOk = false`), comme les autres : ne pas le rendre facultatif.
- Scénarios d'itération : `RG_ONLY=frontière : client Unreal`.
- Critère de sortie : le scénario passe ; `./tools/unreal/build.ps1` réussit (Unreal absent : `AVERT`).
