# Prompt 05 — Dépouillement et corrections

Modèle : Sonnet, thinking high.

Contrats à lire : [contrat-essais.md](contrat-essais.md).

- **Entrées** : `docs/plans/16-essais-hors-piste/notes-essais.md` (rempli par l'utilisateur) et les replays qu'il cite. Si les notes manquent : s'arrêter et le signaler.
- **Dépouillement** : lancer le rapport hors piste sur chaque replay cité ; tableau dans le compte rendu : cas, note, chiffres clés, écart à la référence headless. Classer les écarts : réglage (valeur du catalogue `surfaces.json`, gains FFB ou audio par surface), bug (comportement contraire à l'attendu), ou ressenti sans écart chiffré.
- **Corrections** : un bug se reproduit d'abord par un scénario headless qui échoue, puis se corrige. Un réglage change une valeur documentée (source ou raisonnement dans `docs/PHYSICS.md`, `docs/force-feedback.md` ou le README audio) et garde les scénarios existants verts ; ne jamais élargir une borne pour faire passer un réglage. Une sensation sans écart chiffré : la noter, ne rien changer.
- **Fin** : `./tools/verify-quick.ps1` complet ; lister au compte rendu les cas à refaire en jeu avec les nouvelles valeurs. Si l'utilisateur doit refaire des essais, ce prompt reste « À faire » avec une ligne d'acquis ; sinon, checklist de fin de plan.
