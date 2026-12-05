# Prompt 26 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-dalles.md](contrat-dalles.md).

- Objectif : lire `git diff main...HEAD` (hors données générées) et corriger ou signaler les erreurs : signes et unités des joints et des dents, repères ISO / Godot, déterminisme, allocations dans le pas, frontière client, clés absentes qui changeraient un autre circuit, générateurs non réversibles.
- Ne modifier ni les scénarios ni leurs seuils.
- Contrôles : `RG_ONLY=dalles :|dents :|pneu|empreinte|Replay :|frontière` si le code change.
- Critère de sortie : liste des défauts corrigés ou « aucun » dans « Acquis ».
