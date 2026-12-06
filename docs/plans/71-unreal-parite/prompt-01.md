# Prompt 01 — Vues vides, versions et scénarios (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-publication.md](contrat-publication.md).

- Préalable : `git rebase <branche de campagne>` ; `RG_API_VERSION` doit valoir 15 et `FrameView.CurrentVersion` 11 sur cette branche, sinon `Bloqué (dépendance : plans 69 et 70 non intégrés)`.
- Constat d'abord : la session calcule-t-elle les dégâts des adversaires (grep `Damage` dans `src/RacingGame.Session` autour de `AddOpponent` et `OpponentState`) ? L'écrire dans le compte rendu. Si non, `OpponentExtras` ne porte que la surface. Le porte-clés est-il déjà publié (grep `Keychain` dans `FrameView*.cs`) ? Si oui, pas de `KeychainView`.
- Objectif : sous-vues vides, export `rg_host_copy_ffb_telemetry` et nouveaux `kind` de texture du sol (sans données), versions 12 et 16, en-tête régénéré ; champs ajoutés à une table temporaire `PendingPlan71` de « champs consommés ».
- Scénarios (fichier `src/RacingGame.Physics.Headless/FrontierePariteScenarios.cs`, enregistrés près des « frontière : équivalence » de `Program.cs`) : « frontière : équivalence pilote et vue » (torse, tête, `ViewMotionPercent` à 0, 100 et 200 %, 5 cas, valeurs calculées à la main depuis `VehicleDriverMotion.cs`) ; « frontière : équivalence abri de pluie » (caméra dedans, au bord, dehors d'un passage de Sebring) ; « frontière : adversaires » étendu (surface après 10 s de pluie non nulle) ; « natif : télémétrie FFB » ; « natif : champs au sol ». Ils échouent tant que les vues sont vides.
- Scénarios d'itération : `RG_ONLY=natif :|frontière|architecture`.
- Critère de sortie : build vert, nouveaux scénarios en échec sur une comparaison de valeur, tous les autres verts.
