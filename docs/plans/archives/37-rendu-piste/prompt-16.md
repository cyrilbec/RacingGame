# Prompt 16 — Finalisation

Modèle : Haiku, thinking low

- Finalisation seulement : documentation, validations, corrections éventuelles et archivage. Aucune fonctionnalité nouvelle. Une correction de code délicate est confiée à un sous-agent `sonnet` demandé explicitement.
- Documentation :
  - `src/RacingGame.Client/Track/README.md` : sections « État de route dans les matériaux », « Asphalte et vibreurs », « Billes et débris », « Sondes de reflet », « Familles de matériaux et feuillage », « Ombres lointaines » (10 lignes au plus chacune) ;
  - `docs/import-circuit-assetto-corsa.md` : étapes de cuisson des coordonnées (`tools/bake-road-uv.ps1`) et des hauteurs (`tools/bake-far-height.ps1`), et `materials_look.json` écrit à la main ;
  - README client ou `docs/` : ciel, post-traitement, étalonnage et préréglages, selon les titres existants (grep) ;
  - contrats codés remplacés par un lien vers leur source et une ligne de résumé.
- Validation : `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si des ressources restent à importer).
- Planche récapitulative (`capture`) : `-Tag 16-final -Compare 00-reference`, puis `-Tag 16-final-ultra -Quality Ultra -Compare 00-reference-ultra`, puis `-Tag 16-final-bas -Quality Bas -Compare 02-bas`.
- Essais en jeu à lister pour l'utilisateur (ne pas les faire) :
  - Imola et Sebring, au sec puis sous une pluie qui monte, tours rapides en vue cockpit et en poursuite ;
  - grillages, arbres et lointain sans scintillement en mouvement ;
  - pas de fantôme FSR2 avec le flou ;
  - ombres de nuages qui défilent ;
  - mirage en ligne droite ;
  - billes hors trajectoire après quelques tours ;
  - reflets dans l'eau stagnante ;
  - aucune voiture figée dans les reflets de la route ;
  - feuillage qui bouge sans fantôme FSR2 ni pied décollé ;
  - raccord des ombres vers 325 m (500 m en Ultra) ;
  - étalonnage stable quand la pluie arrive, HUD sans vignette ni grain ;
  - fréquence d'image en Haut (cible : 120 Hz).
- Archivage : `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Critère de sortie : `verify-quick` complet vert, ou échecs préexistants signalés (`git stash`) ; planches produites ; plan archivé.
