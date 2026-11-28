# Prompt 04 — Validation, documentation et archivage

Modèle : Haiku, thinking low (finalisation et validation).

- **Validation** : `./tools/verify-quick.ps1` complet (Godot) ; `-ImportAssets` si le shader l'exige. Échec : vérifier s'il est préexistant (`git stash`) et le signaler sans le corriger ; sinon le corriger, avec un sous-agent `sonnet` si le code est délicat.
- **Documentation** :
  - `docs/tire-model.md` : § Plats, retirer la limite « ne se voit pas » ; § Déformation visuelle.
  - `docs/ARCHITECTURE.md` (« Déformation des pneus »).
  - `src/RacingGame.Client/vehicles/README.md`.
- **Fin de plan** : checklist de `docs/plans/README.md` (archive, demande d'essai).
- **Essais en jeu** à lister :
  - blocage franc puis arrêt : plat au sol, visible en vue extérieure ;
  - roulage lent : le plat passe une fois par tour, sans scintillement ;
  - `flatSpotGain` 1 puis 5 : retenir une valeur ;
  - `flatSpotMarking` : marque visible sans paraître peinte ;
  - roue sans plat : rendu identique à avant.
