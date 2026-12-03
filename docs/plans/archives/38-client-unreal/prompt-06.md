# Prompt 06 — Banc C++ et empreinte AOT

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-banc.md](contrat-banc.md), [contrat-api-c.md](contrat-api-c.md).

- Objectif : `tools/native/bench/rg_bench.cpp`, `rg_win_keys.h`, `build-bench.ps1`, `run-bench.ps1`. Égalité de l'empreinte JIT et AOT, puis essai matériel au Moza.
- Fichiers de départ :
  - `src/RacingGame.Host.Native/include/rg_host.h`, `rg_frame_view.h`, `rg_keys.h` (prompts 02-04) ;
  - `tools/native/find-msvc.ps1`, `tools/native/publish-host.ps1` (prompt 05) ;
  - Acquis du prompt 04 : nom du champ de vitesse.
- Empreinte : `./tools/native/run-bench.ps1` doit rendre 0. En cas d'écart JIT/AOT :
  - vérifier que `IlcInstructionSet=native` est bien appliqué (journal de publication) ;
  - puis comparer l'empreinte avec 1 000, 5 000 et 10 000 pas pour situer la divergence ;
  - rendre `Bloqué (empreinte AOT : JIT=<x> AOT=<y>, divergence avant <n> pas)`. Ne jamais modifier le solveur ni l'empreinte du headless.
- Conduite : `rg_bench --drive --seconds 10` lancé une fois par l'agent, sans volant : le titre change et le code de sortie est 0, sans erreur dans la console. Le ressenti au volant n'est pas jugé ici.
- Essai matériel (à demander à l'utilisateur dans le compte rendu, pas à simuler) : `./tools/native/run-bench.ps1 -Drive`, volant Moza branché, profil réglé dans Godot. Retour de force présent, son du moteur, vitesse dans le titre, Échap ferme la fenêtre.
- Scénarios d'itération : aucun (code C++ et scripts) ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : `run-bench.ps1` rend 0 (empreintes égales) ; `--drive` sort proprement ; `tools/native/README.md` (15 lignes au plus) : prérequis, trois scripts, essai matériel.
- Acquis à proposer : empreinte AOT ; temps moyen de `rg_host_tick` mesuré par le banc (µs) ; essai matériel « à faire » ou son résultat.
