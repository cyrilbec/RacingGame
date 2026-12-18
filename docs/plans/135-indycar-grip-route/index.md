# Chantier « IndyCar 2026, grip et route » — index

Orchestrateur : Haiku, thinking low

Objectif : rendre plus lisibles la saturation avant et le relief en courbe que dans rFactor 2, par le seul couple physique. Vérifier séparément les deux gains et la fidélité aux mesures disponibles.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 135-indycar-grip-route

## Règles communes

- Témoin IndyCar Road, sec, alternés chauds, 20 L et 540°. Garder les contrôles froids et primaires séparés.
- Seule la chaîne contact, direction et restitution mécanique produit le signal. Conserver la variante témoin si la preuve manque.
- Consigner les incertitudes et les mesures réservées. Ne pas ajuster les seuils sur les résultats.
- Validation : palier du projet avec -Only à chaque prompt, paliers entiers à la finalisation et banc requis par AGENTS.md.

## Contrats figés

- [contrat-mesures.md](contrat-mesures.md) — scénarios, acquisition et indicateurs.
- [contrat-physique.md](contrat-physique.md) — calculs, unités, cas numériques et décisions.
- [contrat-essais.md](contrat-essais.md) — essai comparatif et conditions du verdict.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Phase 1 · Référence instrumentée](prompt-01.md) — À faire
- [Prompt 02 — Phase 1 · Scénarios de discrimination](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Phase 2 · Grip transitoire et combiné](prompt-03.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 04 — Phase 3 · Relief sous l’empreinte](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Phase 4 · Transmission dans la direction](prompt-05.md) — À faire — dépend de 04 — essai en jeu
- [Prompt 06 — Phase 5 · Appui et mouvement de caisse](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Phase 6 · Livraison Direct Drive](prompt-07.md) — À faire — dépend de 06 — essai en jeu
- [Prompt 08 — Phase 7 · Essais comparatifs](prompt-08.md) — À faire — dépend de 07 — essai en jeu
- [Prompt 09 — Revue](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09
