# Prompt 09 — Calage de la végétation : herbe et feuillage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-couleur.md](contrat-couleur.md), [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : amener l'herbe et le feuillage des quatre circuits dans les seuils face aux photos (luminance, saturation, teinte), dans les deux clients, par le contenu seul. Fichiers modifiés : `content/stages/<circuit>/materials_look.json` (blocs `vegetation.grass` et `vegetation.foliage`, à créer ; `ground.maxLuma` si l'herbe reste trop claire malgré `gain`), et les valeurs attendues de `src/RacingGame.Physics.Headless/FrontiereMateriauxAttendus.cs` qui recopient ce contenu. Aucun code de client, aucun `look.render`, aucun calque de revêtement.
- Fichiers de départ : les quatre `materials_look.json` (clés `vegetation`, `ground`) ; `content/stages/README.md` (section `materials_look.json`) ; `tools/look/render_reference.json` (cibles, vues témoins). Le sous-agent ne cherche rien d'autre.
- Leviers : `gain`, `saturation` et `tint` de `vegetation.grass` (sol herbeux et brins ensemble) et de `vegetation.foliage` (feuilles des arbres et des buissons). `vegetation.alphaCutoffFloor` et `vegetation.haut` ne changent pas.
- Familles jugées ici : `herbe` et `feuillage` (luminance, saturation, teinte). Les autres lignes des tableaux sont ignorées, mais une famille déjà calée (`asphalte`, `beton`, `ciel`) qui passerait à `ECHEC` est signalée.
- Procédure : la règle de calage du contrat, circuit par circuit, étiquette `p124-vegetation-<circuit>` ; chaque passe mesure Unreal (après `./tools/unreal/prepare.ps1`) et Godot. En fin de circuit : capture d'albédo et commande `albedo`, l'albédo primant sur la photo.
- Départ connu : végétation jaune-vert, saturée et uniforme ; feuillage de la photo de Long Beach sombre (0,19) et peu saturé ; herbe de Sebring en aplat jaune pâle. Le premier pas est donc en général `saturation` inférieure à 1 et un `tint` au rouge abaissé.
- Scénarios d'itération : `RG_ONLY="matrices de couleur|équivalence scène de piste|description de scène|réglages d'image"`. Une valeur attendue qui recopie le contenu modifié se met à jour ; aucun seuil ne change.
- Critère de sortie : `herbe` et `feuillage` au verdict `OK` pour les quatre circuits et les deux clients, ou écart consigné au titre de la priorité de l'albédo ; contrôles ci-dessus passés ; `gpu_ms` moyen de Sebring relevé ; « Acquis » proposé : valeurs de `vegetation.grass` et `vegetation.foliage` par circuit, écarts restants. Essai en jeu demandé à l'utilisateur (non bloquant pour la suite) : palmiers et pelouses de Long Beach, herbe de Sebring, forêt de Road Atlanta, par beau temps, dans les deux clients, face aux photos.
