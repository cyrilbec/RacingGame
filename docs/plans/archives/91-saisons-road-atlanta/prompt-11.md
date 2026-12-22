# Prompt 11 — Mesure des coûts des saisons

Modèle : Sonnet, thinking low

- Objectif : au banc, Road Atlanta, 15 janvier puis 15 juillet à 14:00, préréglage Haut (annoncer la résolution) : `gpu_ms`, mémoire vidéo et temps de chargement de la spéciale, dans les deux moteurs, F+22 actif puis coupé.
- Seuils : surcoût GPU ≤ +0,3 ms ; mémoire vidéo ≤ +300 Mo ; chargement ≤ +2 s.
- Dépassement : le signaler avec la cause mesurée (maillages nus, textures, imposteurs) ; ne rien élargir.
- Scénarios : aucun.
- Critère de sortie : section « Mesures du plan 91 » dans `docs/plans/archives/heure-nuit-saisons-sondes.md`.
