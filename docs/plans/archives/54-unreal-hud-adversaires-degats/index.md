# Chantier « unreal-hud-adversaires-degats » — index

Orchestrateur : Haiku, thinking low

Objectif : donner au client Unreal le HUD de Godot, l'affichage des adversaires et les dégâts visibles (cibles de morphing par zone, pièces détachées).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 54-unreal-hud-adversaires-degats

## Règles communes

- Prérequis : plan 50 fusionné (API version 4, noms des zones). Une seule instance d'Unreal à la fois.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `build.ps1`, `test.ps1` et les planches du prompt ; suite complète et `verify-quick.ps1 -Client all` au prompt 05.
- Rien sous `Content/` n'est commité. Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-hud-adversaires-degats.md](contrat-hud-adversaires-degats.md) : HUD, adversaires, dégâts (import et exécution).

## Acquis
- Prompt 01 : HUD de Godot porté dans `ARacingHud`, API v9 (`rg_frame_view` : `steering_lock_rad`, `gear_diagnostic` ; prochaine libre v10) ; non portés : `SuspensionHubView` ; pluie, aéro, pause, panne et avis non vus à l'écran.
- Prompt 02 : `ARacingOpponentPawn`, `RacingCarModel`, `capture-track-render.ps1 -Opponents N`, API v10 (prochaine libre v11) ; sans habitacle animé ni état de surface propre ; adversaires vérifiés en `-Views car`, hors cadre sur `depart` (grille devant le joueur).
- Prompt 02 : échec `GearDiagnostic` corrigé (bbc46e8, scénario « frontière : refus de rapport ») ; à corriger en finalisation : motif tronqué à 63 octets côté Unreal (`Utf8Text64`, élargir demande une version d'API).
- Prompt 03 : nœuds à cibles en maillage squelettique à un os (`nodes.json` `"format": 2` + `"kind"`, `RacingCarModel::{MeshBox,ComponentMeshBox,NewMeshComponent}`), `morph_threshold_position` 1e-5 ; AMG et 2024 R non comparées à l'œil avant/après.
- Prompt 04 : `URacingCarDamage`, forçages `damage` / `detach` ; adversaires sans dégâts (non publiés par l'hôte).
- Prompt 04 : Toit enfoncé sous l'arceau et trous sombres à l'avant et à l'arrière : viennent des cibles du contenu (`damage_morphs.py`), mêmes géométries sous Godot ; ombrage non comparé.
- Prompt 05 : API v11, `FrameView` version 9 : `gear_diagnostic` en `Utf8Text128` (motifs jusqu'à 67 octets), retour à la ligne dans `ARacingHud` ; prochaine API libre v12 ; preuve : « frontière : refus de rapport » (tous les `ShiftRefusal`).
- Prompt 05 : validation ciblée sur dérogation (ni suite complète ni verify-quick) ; échecs préexistants : « architecture » (2 fichiers Physics > 500 lignes), « host : gamehost » (`lock` dans `LinkEndpoint.cs`).

## Prompts

- [Prompt 01 — HUD](prompt-01.md) — Fait — essai en jeu
- [Prompt 02 — Adversaires](prompt-02.md) — Fait — essai en jeu
- [Prompt 03 — Import des cibles de dégâts](prompt-03.md) — Fait
- [Prompt 04 — Dégâts à l'exécution](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Finalisation](prompt-05.md) — Fait — dépend de 01, 02, 04
