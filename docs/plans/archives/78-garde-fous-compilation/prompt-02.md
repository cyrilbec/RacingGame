# Prompt 02 — Égalité sur les tableaux en ligne

Modèle : Sonnet, thinking high (déterminisme : la cause peut être dans le code d'exécution, pas seulement dans les scénarios)

Contrats à lire : [contrat-echecs.md](contrat-echecs.md).

- Objectif : ligne 5 du contrat. Trouver toutes les égalités générées (`==`, `Equals`, `record struct`, `HashCode`) sur un type qui contient un `[InlineArray]` (chercher `[InlineArray]` dans `src/`), dans le code d'exécution comme dans les scénarios ; les remplacer par une comparaison explicite (méthode `SameAs(in T other)` sur le type de données, comparaison des spans).
- Fichiers de départ : `src/RacingGame.Physics.Headless/AudioScenarios.cs` (l.113-115), `src/RacingGame.Session/PhysicsSession.cs` (`PublishedStep`, l.11).
- Une égalité du code d'exécution qui changeait de sens (toujours fausse ou exception) : la corriger et le signaler dans le compte rendu, c'est un bogue de rejeu ou d'interpolation.
- Ne pas modifier les attentes des scénarios ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=conditionnement audio|interpolation|composition de session|franchissement`.
- Critère de sortie : les 11 contrôles verts ; plus aucune égalité générée sur un type à tableau en ligne (liste des sites corrigés dans le compte rendu).
