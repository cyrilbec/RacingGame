# Chantier « modele-eau » — index

Orchestrateur : Haiku, thinking low

Objectif : rendre l'aquaplanage (λ) gradué entre 0,1 et 2,5 mm d'eau, pour que W8 à W10 du calage mouillé soient tenus, sans toucher au sec.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 30-modele-eau

## Règles communes

- Physique pure : aucun effet synthétique. Une seule loi λ(h, v) dans `Aquaplaning.cs`, constantes sourcées (Horne, Gallaway) ou calées par les bandes de `CalibrationTargets`.
- Sec inchangé au bit (hauteur nulle). Bancs à 1000 Hz.
- Validation : exception au règlement de `AGENTS.md` ; headless à chaque prompt, Godot complet au dernier. L'essai en jeu n'est pas fait par l'utilisateur : le plan le remplace par le contrôle headless et le signale dans `contexte.md`.

## Contrats figés

- [contrat-modele.md](contrat-modele.md) : loi λ(h, v), constantes, invariants. Index : 4 096 octets au plus, contrats dans leurs fichiers (voir `docs/plans/README.md`).

## Acquis

- Prompt 01 : scénario λ ajouté, échoue (λ 0 ; 0,904 ; 1,000). 14 échecs headless préexistants (calage, audio, empreintes) ignorés sur consigne de l'utilisateur.
- Prompt 02 : loi 1 − exp(−h/1,0 mm) implémentée (93b7a4a), non testée ; tests à corriger sur main.

## Prompts

- [Prompt 01 — Scénario de saturation de λ](prompt-01.md) — Fait
- [Prompt 02 — Loi λ(h, v) graduée](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Recalage mouillé des trois voitures](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Revue et finalisation](prompt-04.md) — À faire — dépend de 03
