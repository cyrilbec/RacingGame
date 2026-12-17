# Chantier « perf-presentation-parallele » — index

Orchestrateur : Haiku, thinking low

Objectif : mesurer ce que le C# de présentation de l'hôte coûte encore sur le fil principal de Godot ; si le gain atteignable est d'au moins 1 ms par image, préparer en parallèle une partie de la présentation avec une image de retard au plus, sans toucher à la physique, au FFB ni à la cadence temps réel ; sinon, abandonner et le documenter.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 133-perf-presentation-parallele

## Règles communes

- Branche `feature/perf-presentation-parallele`, base `campagne/perf-affichage`, worktree `RacingGame-slot1`, aucun push ; prompts en série. Interdits : physique, FFB, `RealtimePhysicsLoop`, DirectInput, `src/clients/`, contrat `Host.Contract` hors le rang 121 de `HostRenderData.cs`, en-têtes C hors sa constante. Besoin hors périmètre : `Bloqué (information manquante)`.
- **Condition d'abandon** : si `Conclusion : abandon` (gain estimé < 1 ms) ou si la liste Worker est vide, le prompt 02 réécrit lui-même les lignes 03 à 07 de cet index en `Abandonné` (seule écriture d'index permise à un prompt) ; `Abandonné` vaut `Fait` pour `dépend de` ; le prompt 08 archive alors le plan sans code (ni essai en jeu, ni fusion de code).
- Mesures : `— exclusif machine` (`qwinsta` montre `>console`, aucun autre Godot ouvert, jamais en fermer un ; A/B dans la même session). Unreal plante au démarrage sur cette machine (D3D12, préexistant) : côté Unreal, compilation et tests sans fenêtre seulement.
- Validation : exception à `AGENTS.md` sans effet ; ce plan : `./tools/test.ps1 -Palier unit,architecture` après tout C# (7 échecs `ImpactAudioTests` préexistants à ignorer, `-Only` pour cibler) ; jamais `verify.ps1`, `verify-quick.ps1` ni la suite headless complète.
- Preuves : [contrat-preuves.md](contrat-preuves.md) ; sorties sous `artifacts/perf-presentation/` ; mesures de campagne dans `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (section « perf-presentation-parallele »).

## Contrats figés

- [contrat-conception.md](contrat-conception.md) : réglage, critères de classement des modules, formule du gain et seuil, squelette de test, séquence du pipeline, liste de revue.
- [contrat-preuves.md](contrat-preuves.md) : critères, commandes, valeurs attendues, essai final.

## Acquis

- Prompt 01 : campagne (40f0f775, plans 128 à 130 intégrés ; 131 et 132 parqués) fusionnée sans conflit (befc007f) ; 8 symboles attendus présents ; build Debug 0 erreur, 0 avertissement ; check_plans 0 erreur ; note `artifacts/perf-presentation/synchro.md`.
- Prompt 02 (0d0534d1) : **Conclusion : abandon**, `G` au plus 1 µs (banc 1 µs, trace 872 µs), liste Worker vide ; ΣB = 51 µs pour 23 modules, ΣT des `Publish` = 922 µs par image (windscreen 400, lamps 180, dashboard 122, wipers 106, scatter 98) ; windscreen, scatter, particles, verge, effects-textures et birds écrivent des `HostBuffers` ; trace en jeu (RDP) : FIL image médiane 8,16 ms, FIL process médiane 1,09 ms ; mesure sous Bureau à distance, banc et trace concordent sous 1 ms.

## Prompts

- [Prompt 01 — Synchro avec la campagne](prompt-01.md) — Fait
- [Prompt 02 — Mesure du coût de présentation et décision](prompt-02.md) — Fait — dépend de 01 — exclusif machine
- [Prompt 03 — Tests du pipeline (rouges) et squelette](prompt-03.md) — Abandonné — gain estimé < 1 ms
- [Prompt 04 — Réglage PresentationThreading](prompt-04.md) — Abandonné — gain estimé < 1 ms
- [Prompt 05 — Pipeline de présentation de l'hôte](prompt-05.md) — Abandonné — gain estimé < 1 ms
- [Prompt 06 — Revue du pipeline](prompt-06.md) — Abandonné — gain estimé < 1 ms
- [Prompt 07 — Mesure A/B et banc de cadence](prompt-07.md) — Abandonné — gain estimé < 1 ms
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 02
