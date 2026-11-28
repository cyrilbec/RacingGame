# Prompt 04 — Fiche d'essais en jeu

Modèle : Haiku, thinking low.

Contrats à lire : [contrat-essais.md](contrat-essais.md).

- **But** : une fiche que l'utilisateur suit au volant, sans autre lecture : `docs/essais-hors-piste.md`, liée depuis `docs/PHYSICS.md` (section « Sol meuble ») et `docs/force-feedback.md`.
- **Préparation** : lancement avec `--test-spawn`, réglages FFB à noter (profil Moza R12 V2, force globale), emplacement des replays, commande du rapport hors piste.
- **Cas**, chacun avec départ, manœuvre, attendu et quoi noter :
  1. Gravier, entrée en ligne droite à 150 km/h sans freiner : arrêt vers 110 m (référence headless), volant qui s'allège et vibre, bruit de gravier.
  2. Gravier, entrée en glisse à environ 100 km/h : la voiture roule plus que sur l'herbe, sans s'envoler.
  3. Sable, même entrée : arrêt plus court que dans le gravier (vers 84 m), voiture qui ne repart pas en pleine charge ; puis sortie au pas.
  4. Herbe, deux roues dehors au freinage : le nez part vers l'asphalte ; adhérence nettement plus faible.
  5. Vibreurs lent et rapide : texture au volant, pas d'oscillation entretenue, perte d'adhérence modérée.
  6. Retour sur la piste après herbe ou terre : pneus sales quelques centaines de mètres, débris visibles sur la trajectoire, balayés après quelques passages.
  7. Audio : distinction herbe, gravier, sable, terre, vibreur ; aucun clic aux transitions.
- **Notes** : modèle de `docs/plans/16-essais-hors-piste/notes-essais.md` à copier : par cas, note de 1 à 5, nom du replay, remarque libre, réglages FFB.
- **Hors périmètre** : herbe mouillée et pluie (plan 15), autres circuits et véhicules.
- Aucun code modifié. Validation : `python -I tools/check_plans.py` seulement.
