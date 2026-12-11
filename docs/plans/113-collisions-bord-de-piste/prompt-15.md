# Prompt 15 — Revue du diff

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-option.md](contrat-option.md), [contrat-particules.md](contrat-particules.md), [contrat-banc.md](contrat-banc.md).

- Objectif : relire `git diff main...HEAD` ; corriger les erreurs de signe, d'unité ou de repère (ISO 8855 côté simulation, `EngineCoordinates` côté présentation), les allocations dans `Step` ou par trame, toute lecture client hors contrat, tout nom de circuit en dur.
- Vérifier en particulier : option coupée = aucun chemin de code nouveau exécuté ; RNG des débris séparé ; remise à zéro des drapeaux précédents de `ParticlePublisher` au `Reset` ; ABI particules alignée des deux côtés.
- Ne pas modifier `BordDePisteScenarios.cs`, `MobileObjectScenarios.cs`, `TracksideBindingScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=bord de piste|bordpiste|particules|natif :|options :|architecture`.
- Critère de sortie : corrections commitées ou constat « rien à corriger » ; Acquis : liste des corrections (une ligne).
