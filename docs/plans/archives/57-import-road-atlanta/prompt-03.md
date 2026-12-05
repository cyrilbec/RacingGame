# Prompt 03 — Import complet et listes

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md).

1. `./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe road_atlanta -NoStore -ImportGodot` ; relever la ligne `road :` de la cuisson (R36) et `FARHEIGHT`.
2. Vérifier : aucun fichier `.glb`, `.png`, `.jpg` suivi par git ; les `.import`, `.bin` et `.json` du circuit le sont (R64).
3. Inscrire le circuit (R66, porte C14) : listes de référence de `FrontiereRejeuScenarios` (noms triés et nombre) et de `JsonContextScenarios` (le scénario affiche l'empreinte observée), section dans `content/stages/README.md`. Ajouter des entrées, ne rien modifier d'existant.
4. `$env:RG_ONLY="json|frontière"` (jamais la suite complète, même si `rg-only-from-diff.ps1` répond `complet`). Échec connu : retours R67.
5. `validate-ac-track.ps1 -Stage road_atlanta -Godot` : V2 à V6 verts ; V1 peut encore signaler C10 à C12 (prompts 04 et 05).

Réussi si : import code 0, scénarios ciblés PASS, C14 vert, V4 et V5 verts.
