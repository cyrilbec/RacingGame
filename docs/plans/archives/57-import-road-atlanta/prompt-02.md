# Prompt 02 — Contact et roulage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md).

Boucle rapide sans textures (portes.md, « Contact seul ») jusqu'à V1 (phase contact), V2 et V3 verts.

- À chaque échec : situer (station, décalage, `--locate` pour l'arrêt de l'IA), formuler une hypothèse, changer une seule chose dans la recette, relancer.
- C04 ou V3 : clés écartées et fichiers exclus d'abord (R10). C06 : clé prise pour un mur. C08 : `followSlope`.
- Comparer longueur de route et `ui_track.json` ; vérifier le sens de course et le mode `loop`.
- Cinq hypothèses sans progrès : défaut de l'importeur probable. Le corriger avec un test, ou `Bloqué (échec : <porte> <mesure>)`.
- Dérogation seulement si la cause est établie dans le mod (mesure et borne dans la recette).

Réussi si : `validate-ac-track.ps1 -Phase contact` code 0, temps des trois tours au compte rendu.
