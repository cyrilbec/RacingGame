# Prompt 04 — Habillage visuel

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md).

But : liste du « Juge visuel » (portes.md) sans `non`, hors arbres (prompt 05).

1. C10 en échec : `visualKeepPhysical` ancré sur les clés manquantes (R30, R31), réimport `-Force -NoStore -ImportGodot`.
2. `validate-ac-track.ps1 -Stage {ID} -Capture` puis lire la planche ; ouvrir les vues douteuses en pleine taille.
3. Écrire `content/stages/{ID}/materials_look.json` : `"version": 2`, `families`, puis une entrée `materials` (`alphaMode` `Opaque`) et `hiddenNodes` seulement pour des matériaux ou nœuds identifiés (R32, R33). Les noms se lisent dans le GLB et dans C11.
4. Défaut qui demande du code client : le corriger seulement s'il est borné et couvert par un contrôle ; sinon le parquer avec le nom de la vue.
5. Ajouter au besoin des vues du circuit (départ, rasant, vibreur, aérien) à `tools/godot/capture_track_views.json`.

Réussi si : C10 vert, C11 décidé, planche finale produite, défauts restants listés par vue.
