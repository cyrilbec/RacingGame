# Contrat — entrée unique tools/test.ps1

Lu par les prompts 07 et 08.

## Usage

`./tools/test.ps1 -Palier <palier>[,<palier>…] [-Only <fragments>] [-GodotPath <exe>] [-GodotJobs <n>] [-ImportAssets]`

| Palier | Contenu | Accord de l'utilisateur requis (`AGENTS.md`) |
|---|---|---|
| `docs` | `python -I tools/check_docs.py` puis `python -I tools/check_plans.py` | non |
| `python` | `python -I -m pytest tools -q`, tests branchés par le prompt 02 | non |
| `headless` | build Release de Headless puis suite ; `-Only` devient `RG_ONLY` ; sans `-Only`, suite complète | oui sans `-Only` |
| `bench` | suite avec `--bench` | oui |
| `godot` | scripts de `tests/godot/`, même ordre, mêmes paquets et mêmes enregistrements `--ai-lap` que `verify.ps1` aujourd'hui | oui sans `-Only` (avec `-Only` : scripts dont le nom contient un fragment) |
| `unreal` | `tools/unreal/test.ps1` | oui |
| `tout` | `docs`, `python`, `headless`, `bench` (si les conditions actuelles de `Test-BenchDiff` sont remplies), `godot`, `unreal` (si trouvé) | oui |

Les paliers des plans 2 et 3 (`unit`, `reference`, `e2e`) s'ajoutent plus tard. Le paramètre `-Palier` valide ses valeurs par `ValidateSet`.

## Comportement

- Les fonctions de `tools/verify.ps1` (`Invoke-Step`, `Add-Failure`, `Invoke-Headless`, `Test-BenchDiff`, `Invoke-GodotTest`, `Invoke-GodotVehicleTest`, `Add-GodotVehicleJobs`, `Invoke-GodotPacket`, `Get-LongestFirst`…) passent dans `tools/test.ps1`, ou dans un module `tools/test/TestSteps.psm1` si `test.ps1` dépasse 400 lignes. Elles sont déplacées, pas réécrites.
- `tools/verify.ps1` garde ses paramètres actuels et devient une enveloppe : `-HeadlessOnly` correspond à `docs,python,headless,bench`, et sans ce drapeau à `tout`. `-Client` choisit d'inclure `unreal`. `tools/verify-quick.ps1` reste inchangé dans son usage.
- Un échec n'arrête pas la passe. À la fin, une ligne `FAIL  <palier> : <message>` par échec et le code 1 ; le code 0 si tout passe. La ligne `DUREE  <palier> <s> s` est conservée (lue par `verify-quick.ps1`).
- Le jeu de tests Python retenu est celui que le prompt 02 a branché ; les tests sautés affichent leur raison (`-rs`).

## Docs

- `tools/README.md`, section « Validation du dépôt » : `test.ps1` en tête, `verify.ps1` décrit comme enveloppe.
- `docs/regles-agents.md`, section « Validation » : les commandes deviennent celles de `test.ps1`. Les règles d'accord ne changent pas.
