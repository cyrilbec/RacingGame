# Prompt 02 — Tests Godot et enregistrements en parallèle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-godot-parallele.md](contrat-godot-parallele.md).

- Objectif et périmètre : faire tourner les tests Godot sans rendu par paquet de `-GodotJobs` processus, et les trois enregistrements `--ai-lap` pendant ce paquet. Mêmes tests, mêmes arguments ; rendus, `stage-replay-test` et `--replay` restent séquentiels.
- Fichiers de départ : `tools/verify.ps1` (`Invoke-GodotTest`, `Invoke-GodotVehicleTest` lignes ~20-52 ; liste des tests et enregistrements lignes ~160-205 ; lots headless lignes ~115-135 comme modèle de `Start-Process`) ; `tools/verify-quick.ps1` (paramètres et `$args`). Le sous-agent ne cherche rien d'autre.
- Interdit : modifier ou assouplir un `tools/verify_*.gd`, retirer un test ou un mode. Un test qui échoue seulement en parallèle va dans `$sequentialGodot` avec sa raison ; s'il échoue aussi avec `-GodotJobs 1`, `Bloqué (échec : …)`, sauf échec préexistant (`git stash`), à signaler.
- Mesures (exception aux validations répétées) : une passe complète avec `-GodotJobs 4`, une avec `-GodotJobs 6` ; garder la plus rapide sans échec comme `$defaultGodotJobs` (6 seulement si elle gagne plus de 5 % sur `godot tests`). Puis deux autres passes avec la valeur par défaut : trois passes réussies au total avec elle.
- Acquis proposés : `$defaultGodotJobs` = valeur et raison ; durées de `godot tests` et `total` (médiane) contre la référence du prompt 01 ; contenu de `$sequentialGodot`.
- Critère de sortie : trois passes complètes consécutives réussies avec la valeur par défaut ; `tools/README.md` (entrée `verify.ps1`) décrit `-GodotJobs` en une phrase.
