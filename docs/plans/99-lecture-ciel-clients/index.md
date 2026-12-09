# Chantier « lecture du ciel par les clients » — index

Orchestrateur : Haiku, thinking low

Objectif : les clients lisent `Sky.LocalDayNumber` et `Sky.TimeAdvancing`, ou ces champs quittent le contrat (ils ne servent aujourd'hui qu'à l'hôte, `SeasonPublisher`).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 99-lecture-ciel-clients

## Règles communes

- Validation : `RG_ONLY=frontière|contrat d'hôte` puis headless complet au dernier prompt.

## Prompts

- [Prompt 01 — Lire ou retirer les deux champs](prompt-01.md) — À faire
