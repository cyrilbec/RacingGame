# Prompt 01 — Chronométrage et référence

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-durees.md](contrat-durees.md).

- Objectif et périmètre : ajouter les durées du contrat à `tools/verify.ps1` et `tools/verify-quick.ps1`, puis mesurer la référence. Aucun autre changement de comportement.
- Fichiers de départ : `tools/verify.ps1` (`Invoke-GodotTest` lignes ~20-41, `try` principal lignes ~92-213 : chaque étape est un bloc `Write-Host` / `Invoke-Checked` à envelopper) ; `tools/verify-quick.ps1` (après `Write-Output "$passed controle(s) PASS."`, ligne ~32). Le sous-agent ne cherche rien d'autre.
- Scénarios d'itération : aucun ; contrôle rapide : `./tools/verify-quick.ps1 -HeadlessOnly` doit afficher les étapes `documentation` à `headless isoles` et `total`.
- Mesure (exception aux validations répétées) : `./tools/verify-quick.ps1` complet **deux fois** de suite, rien d'autre ne tournant. Pour chaque passe : `total`, chaque étape, les 5 tests Godot les plus longs. Médiane de `total` = référence.
- Acquis proposés : `référence total <s> s` ; parts en % de `build debug`, `build release`, `headless lots`, `headless isoles`, `godot tests`, `enregistrements`, `godot replay` ; 3 tests Godot les plus longs.
- Critère de sortie : deux passes complètes réussies, durées relevées ; `tools/README.md` (section « Validation du dépôt », entrée `verify-quick.ps1`) mentionne `durees.txt` en une phrase.
