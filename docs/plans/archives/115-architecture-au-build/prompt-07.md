# Prompt 07 — Frontière Unreal au pré-build

Modèle : Haiku, thinking medium

- Objectif : `tools/unreal/check-boundary.ps1` s'exécute pour toute compilation des cibles, sans passer par `build.ps1`.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame.Target.cs` et `RacingGameEditor.Target.cs`, `tools/unreal/build.ps1`, `tools/unreal/find-unreal.ps1`.
- Dans le constructeur des deux `TargetRules`, pour Win64 : `PreBuildSteps.Add("powershell -NoProfile -ExecutionPolicy Bypass -File \"$(ProjectDir)\\..\\..\\..\\tools\\unreal\\check-boundary.ps1\"");`. L'appel de `build.ps1` reste.
- Preuve : lancer `tools/unreal/prepare.ps1`, ajouter à un `.cpp` du module un littéral `"content/x"`, compiler par `Engine\Build\BatchFiles\Build.bat RacingGameEditor Win64 Development` (sans `build.ps1`) : échec attendu nommant le fichier, y compris lors d'un second lancement. Retirer la ligne : succès.
- Critère de sortie : les deux résultats ; sans Unreal disponible, `Bloqué (échec : Unreal absent)`.
