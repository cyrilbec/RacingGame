# Prompt 19 — Revue

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-outils.md](contrat-outils.md).

- Objectif : lire `git diff main...HEAD` (hors données générées) : déterminisme et réversibilité des générateurs, clés absentes qui changeraient un autre circuit, frontière client, `obstacles.json` et `terrain.bin` intacts, licences notées.
- Corriger ou signaler ; scénarios et seuils intouchables.
- Contrôles : `RG_ONLY=dents :|json|frontière|architecture` si le code change.
- Critère de sortie : défauts corrigés ou « aucun » dans « Acquis ».
