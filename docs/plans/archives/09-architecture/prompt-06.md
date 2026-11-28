# Prompt 06 — Aérodynamique

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-composants.md](contrat-composants.md).

Extraire `Aerodynamics` dans `AerodynamicsModel` (atmosphère, ouvertures, télémétrie aéro, accélération latérale précédente). `_atmosphere` est lu par `Contract` et les autres par le cœur : propriétés en lecture. `_chassis` reste au cœur et est passé en paramètre.
