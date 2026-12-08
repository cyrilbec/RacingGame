# Chantier « temps qui avance » — index

Orchestrateur : Haiku, thinking low

Objectif : l'heure avance pendant la séance (multiplicateur au choix), le ciel, les ombres, la lune et l'éclairage suivent sans à-coups ni surcoût hors budget, l'heure locale s'affiche au HUD et le rejeu reproduit le même instant. Étape 3 de 4.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 90-temps-qui-avance

## Règles communes

- Plan écrit le 2026-12-07, avant l'exécution des plans 87 et 89 : le prompt 01 vérifie ses hypothèses au démarrage ; s'il est `Bloqué`, mettre le plan à jour par `/write-plan 90` avant tout autre prompt.
- Multiplicateur 1 (défaut) avec heure fixe ≡ comportement du plan 89 ; « Actuel » inchangé.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt, banc au prompt 07, suite complète et Godot au prompt 08.

## Contrats figés

- [contrat-horloge-seance.md](contrat-horloge-seance.md) : horloge de séance, multiplicateur, pas de publication, rejeu, cas de référence.
- [contrat-vue-temps.md](contrat-vue-temps.md) : champs de l'heure locale, réglage F+21, option `time.rate`, HUD.

## Acquis

- Prompt 01 : hypothèses vérifiées (SkyPublisher, SkyView, TimeSettings, ReplayConditions format 3 par clés, rang HostRenderSetting 51 libre, FrameView version 18 → 19). Aucun changement de code.

## Prompts

- [Prompt 01 — Vérification au démarrage](prompt-01.md) — Fait
- [Prompt 02 — Scénarios de l'horloge de séance](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Horloge de séance et rejeu](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Heure locale dans la vue et au HUD](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Godot : ciel et ombres qui évoluent](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Unreal : ciel et ombres qui évoluent](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Mesure des coûts du temps qui avance](prompt-07.md) — Fait (banc écrit, mesure non faite) — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — Fait (sans tests, décision utilisateur) — dépend de 07
