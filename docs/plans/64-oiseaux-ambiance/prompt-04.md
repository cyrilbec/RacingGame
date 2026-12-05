# Prompt 04 — Prélèvement des voitures dans la session

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md).

- Objectif : alimenter `WildlifeTrafficQueue` (section « Prélèvement »), au `Reset` et dans le pas.
- Tests d'abord : `Physics.Headless/WildlifeTrafficScenarios.cs`, « trafic : … » : cadence 20 Hz à 400, 800, 1 000 et 2 000 Hz ; contenu (joueur puis adversaires) ; nouvel essai ; file pleine comptée ; non configuré : propriété null et empreinte identique au bit ; configuré : empreinte identique et 0 octet par pas.
- Fichiers de départ : `Session/PhysicsSession.cs` (`Reset` ~258, fin du pas ~365-431, adversaires `CollectOpponents`), `Session/WildlifeTraffic.cs`, `Physics.Headless/RealtimeAllocationScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=trafic|architecture|allocation|empreinte`.
- Boucle temps réel touchée : lancer ces mêmes fragments avec `--bench` ; signaler tout `AVERT`.
- Critère de sortie : verts ; aucune empreinte régénérée.
