# Prompt 10 — Film et sillages

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-film.md](contrat-film.md).

- Objectif : grille eulérienne du film (spray, séchage, advection par cisaillement et gravité, perlage en gouttes) et sillages des gouttes qui glissent ; les filets suivent les traces mouillées (`WetFactor` déjà branché au prompt 04).
- Fichiers de départ : `WindscreenFilm.cs` (tableau de travail alloué au constructeur, accès `internal float[] Cells`) ; pas du film dans `WindscreenDrops.Film.cs` (classe partielle, appelé une fois par `Step` après les sous-pas : il lit `WindscreenAirflow`, `g_t` du dernier sous-pas et appelle `Add` pour le perlage) ; sillage dans `WindscreenDrops.Forces.cs` après le déplacement (pseudo-code du contrat).
- Le séchage suit la règle de `WindscreenWater.cs` l. 146 (pluie < 0,01 mm/h et pas de spray).
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé` ; fin de prompt : headless complet.
- Critère de sortie : `film et sillages` vert, les six du prompt 02 verts (`budget` compris) ; seul `balai` en échec. Essai en jeu à lister : traces mouillées derrière les gouttes, film qui assombrit et floute, séchage à l'arrêt de la pluie.
