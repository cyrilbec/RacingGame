# Prompt 08 — Comblement, lot 2

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-manques.md](contrat-manques.md) (lot 08), [contrat-besoins.md](contrat-besoins.md).

- Préalable : même règle que le prompt 07 ; lot vide : prompt `Fait` sans changement. La version d'API et de `FrameView` prise au prompt 07 (lue dans « Acquis ») est réutilisée ; ne pas en prendre une seconde. Si le prompt 07 n'en a pas pris et que ce lot change une disposition, la prendre ici (une seule fois).
- Objectif : pour chaque manque du lot, les six étapes du prompt 07 (champ additif écrit par l'hôte ; version ; en-tête ; entrée `[contrat]` ; besoin lu dans `besoins.json` ; documentation).
- Fin de lot : « client de référence : besoins couverts » doit passer. Un besoin resté rouge parce que le manque est dans la deuxième section de `contrat-manques.md` (export nouveau, règle à déplacer) : ne pas le contourner ; l'orchestrateur le consigne en `Bloqué (décision : <id>)` et la liste va aux questions ouvertes du compte rendu final ; le scénario est alors rouge pour cette seule raison, signalée.
- Ne pas modifier les scénarios existants, leurs seuils ni `ReferenceClientScenarios.cs`. Aucun export nouveau. Aucun calcul de rendu dans l'hôte.
- Fichiers de départ : ceux de la colonne « Structure et fichier d'écriture » du lot ; mêmes fichiers de version, d'en-tête et de tables que le prompt 07.
- Scénarios d'itération : `RG_ONLY=client de référence|natif :|frameview|champs consommés|frontière|équivalence|architecture` ; build du client Godot. Critère de sortie : les besoins du lot sont `ok` ; les quatre scénarios « client de référence » sont verts, sauf la question ouverte déclarée ; scénarios cités verts. Essai en jeu à lister : Godot et Unreal, un tour d'Imola, rien ne change.
