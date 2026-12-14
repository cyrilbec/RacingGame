# Prompt 01 — Mesure de référence et outils de capture

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif : figer la référence d'image et de coût avant tout changement de rendu, et outiller la comparaison avant/après.
- Fichiers de départ : `tools/unreal/capture-track-render.ps1` (choix du fichier de vues par `-Views`), `tools/godot/capture_track_views.json` (format d'une vue, vues existantes par spéciale), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingCapture.cpp` (`ARacingCaptureDirector` : `station`, `offset`, `height`, `lookAhead`). Le sous-agent ne cherche rien d'autre.
- Étapes :
  1. `./tools/unreal/prepare.ps1` dans le worktree.
  2. Ajouter `-Views relief` et créer `tools/unreal/capture_relief_views.json` (contrat). Placement : partir d'une vue `track` existante qui montre la surface visée (virage avec vibreur, bac à gravier, mur), reprendre sa `station`, régler `offset` (bord de chaussée ± 1 m), `height`, `lookAhead`, `pitchDeg`. Au plus trois essais par vue ; si la surface reste hors champ, garder le meilleur et le noter.
  3. Créer `tools/unreal/compare-captures.ps1` (contrat), testé sur deux runs identiques (écarts ≈ 0, code 0).
  4. Référence : pour chaque spéciale du contrat, runs `-Views track` et `-Views relief`, tags `p122-ref-<spéciale>-<vues>`.
- Scénarios d'itération : aucun (outils PowerShell et captures).
- Critère de sortie : 4 spéciales × 2 jeux de vues capturés sans erreur de journal ; `compare-captures.ps1` rend 0 sur deux runs identiques de Sebring `relief` et donne leur bruit GPU (moyenne des écarts) ; vues `relief-*` qui montrent leur surface (sinon notées).
- Acquis à proposer : chemins des tags de référence, `gpu_ms` moyen par spéciale, bruit GPU entre deux runs identiques, vues dont la surface n'est pas visible.
