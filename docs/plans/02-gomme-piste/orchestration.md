# Orchestration (orchestrateur seulement)

- Branche de travail `feature/gomme-piste`, créée depuis `main` une fois la branche courante fusionnée.
- Les prompts d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne les branches dans `feature/gomme-piste` entre deux vagues. Seuls conflits attendus : une ligne d'enregistrement de scénario dans `Program.cs` et des sections de doc, à résoudre en gardant les deux.
- Un agent qui échoue deux fois sur le même point s'arrête et rend compte ; l'orchestrateur relance le prompt avec sonnet si c'était un prompt haiku.
- Après le prompt 09 : enchaîner sur le plan 03 selon « Suite : chantier surfaces hors piste » de [contexte.md](contexte.md).
