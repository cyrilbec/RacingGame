# Prompt 06 — Recette indépendante

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-regles.md](contrat-regles.md).

Recetteur : ne corrige rien, ne modifie aucun fichier hors rapport.

1. `./tools/content/assetto_corsa/validate-ac-track.ps1 -Stage road_atlanta -Godot -Capture -Recipes`.
2. `python -I -m unittest discover -s tools/content/assetto_corsa -p "test_*.py"` et `$env:RG_ONLY="json|frontière"`, élargi aux fragments de `rg-only-from-diff.ps1 -Base racinggame-github/main` s'il ne répond pas `complet`.
3. Contrôles anti-complaisance de portes.md.
4. Juger la planche ligne par ligne (`oui / non / indécidable`, vues citées), en la comparant à celle d'un circuit livré.
5. Écrire `artifacts/ac-validation/road_atlanta/recette.md` : tableau des portes, dérogations, liste visuelle, verdict.

`Statut : Fait` seulement si aucune porte `FAIL` ni `NON LANCE` et aucun `non` non parqué ; sinon `Bloqué (échec : <porte ou ligne> <mesure>)`. Aucun commit si rien n'a changé.
