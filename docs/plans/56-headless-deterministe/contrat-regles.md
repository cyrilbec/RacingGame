# Contrat — règles et documentation

Lu par le prompt 10. Textes à reprendre tels quels (adapter seulement un chiffre mesuré entre-temps : durée de la suite, nombre de contrôles). Les autres phrases des sections touchées restent.

## `AGENTS.md`, section « Validation »

Remplacer les puces « Itération » et « Fin de prompt d'un plan » par :

- Suite headless : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` ; parallèle par elle-même (un processus par contrôle), tous circuits compris, ~<durée mesurée> s. Ciblée : `$env:RG_ONLY="<fragment>|<autre>"` (aucun contrôle retenu = échec) ; fragments non donnés par le prompt : `./tools/rg-only-from-diff.ps1` (`complet` → suite complète, `aucun` → rien).
- La suite bloquante est déterministe : aucun verdict ne dépend de l'horloge, de la charge ou de la machine. Mesure de temps réel ou de coût : banc seulement (même commande avec `--bench`, un contrôle à la fois, rien d'autre sur la machine, verdict propre à la machine). Banc **obligatoire** après une modification de la boucle temps réel, du FFB, des contrôles DirectInput ou du coût du pas (`RacingGame.Physics`, `RacingGame.Session`, `RacingGame.Host`, `RacingGame.Controls*`, `RacingGame.ForceFeedback`) ; un seuil non tenu y sort en `AVERT`, sans code d'échec : un `AVERT` de cadence se signale dans le compte rendu et se confirme sur machine au repos (un `FAIL` du banc reste un échec).
- Fin de prompt d'un plan : scénarios ciblés (`RG_ONLY`) ; la suite complète est assez rapide pour la fin de toute modification hors plan.

Ajouter à la puce « fréquences par défaut » : « La suite vérifie leur configuration et le cadencement en temps virtuel ; la cadence tenue se mesure au banc, aux mêmes seuils ; un écart reste à corriger à la source, jamais en élargissant une tolérance. »

## `docs/regles-agents.md`, section « Scénarios et seuils »

Ajouter :

- Un contrôle bloquant ne lit pas l'horloge murale, n'attend pas une durée et n'utilise ni aléa non semé ni culture implicite : temps virtuel (`VirtualClock`, `SteppingClock`), attente d'un état (`HeadlessEnvironment.Until`), graine explicite, `CultureInfo.InvariantCulture`. Le contrôle « architecture : déterminisme » le vérifie ; une exception ne s'ajoute qu'à sa liste d'adaptateurs, avec sa raison.
- Une valeur propre à la machine (durée, µs, cadence mesurée, nombre de fils) s'affiche sur une ligne commençant par `~` : elle n'entre pas dans l'empreinte du contrôle.
- Mesure de temps : `Bench(...)`, corps dans un type de banc déclaré dans `DeterminismAdapters` ; garder à côté un contrôle bloquant de la logique en temps virtuel.
- Doute sur un déterminisme : `./tools/headless-proof.ps1 -Quick` ; écarts : `./tools/compare-headless.ps1`.

## README headless (`src/RacingGame.Physics.Headless/README.md`)

- « Exécuter et diagnostiquer » : `RG_ONLY`, `RG_SKIP`, `RG_LIST`, puis le tableau des variables et des sorties de `contrat-lanceur.md` (sans `RG_SHARD`).
- Remplacer « Lots parallèles et contrôles isolés » par « Lanceur, banc et preuve » : un processus par contrôle, ordre, résultats et empreintes, banc (`--bench`, verdict `AVERT` hors seuil, liste des bancs par `RG_LIST=1` avec `--bench`), lien vers la section « Déterminisme et preuve » (prompt 09).
- Section « Empreinte du solveur » l. ~203 : retirer « ne pas le combiner avec `RG_SHARD` ».

## Autres fichiers

| Fichier | Changement |
|---|---|
| `tools/README.md` l. ~8-14 | `verify.ps1` : étapes `headless suite` et `headless banc` (`-Bench`), plus de saut implicite ; `compare-headless.ps1`, `headless-proof.ps1` (une ligne chacun, renvoi au README headless) |
| `rg-only-map.txt` (dans `tools/`) | une ligne `Runner/` et `VirtualClock.cs` → `complet` ; vérifier que chaque fragment existe encore (`RG_LIST=1`) |
| `.claude/skills/launch-plan/SKILL.md` l. ~27, ~57 | inchangé sur le fond ; préciser « suite headless complète (une commande, parallèle) » |
| `docs/plans/README.md` l. ~43 | idem |
| `docs/CONTRIBUTING.md` l. ~16, `docs/integration-circuit-toolkit.md` l. ~20 et ~144, `docs/vehicle-calibration.md` l. ~36 | `-HeadlessOnly` garde son sens ; retirer toute mention de lots, d'isolés ou de `RG_SHARD` |
| `docs/ARCHITECTURE.md` l. ~92 | « (`PilotLoopScenarios`, contrôles isolés) » → « (`PilotLoopScenarios`, banc) » ; section « Règles » : ajouter « Déterminisme des contrôles : voir `docs/regles-agents.md` » si la section liste les règles vérifiées par les contrôles |
