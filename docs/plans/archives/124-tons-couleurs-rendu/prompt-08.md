# Prompt 08 — Calage des revêtements : chaussée et béton

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-couleur.md](contrat-couleur.md), [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : amener l'asphalte et le béton des quatre circuits dans les seuils face aux photos, dans les deux clients, par le contenu seul. Fichiers modifiés : `content/stages/<circuit>/materials_look.json` (calques `RoadTone`, `SlabTint`, `WallBlocks`), et les valeurs attendues de `src/RacingGame.Physics.Headless/FrontiereMateriauxAttendus.cs` qui recopient ce contenu. Aucun code de client, aucun `look.render`, aucune clé de végétation.
- Fichiers de départ : les quatre `materials_look.json` (clés `road`, `families`, `layers`) ; `content/stages/README.md` (section `materials_look.json`) ; `tools/look/render_reference.json` (cibles, vues témoins) ; tableaux `captures/p124/etat0-<client>-<circuit>.txt` s'ils existent encore, sinon les refaire. Le sous-agent ne cherche rien d'autre.
- Leviers, dans cet ordre : un calque `RoadTone` par groupe de matériaux de chaussée (`match` = noms de la clé `road` ; clés `albedo`, `saturation`, `tint`), à créer s'il manque ; `tint` de `SlabTint` (variation de teinte entre dalles : la baisser quand la chaussée montre des bandes colorées, comme à Long Beach) ; `albedoMax` de `WallBlocks` pour le béton des murs. Les calques existants gardent leur `roughness` et leur `minQuality`.
- Familles jugées ici : `asphalte` et `beton` (luminance, saturation). Les autres lignes des tableaux sont ignorées.
- Procédure : la règle de calage du contrat, circuit par circuit, étiquette `p124-sols-<circuit>` ; chaque passe mesure Unreal (après `./tools/unreal/prepare.ps1`, qui réimporte la spéciale modifiée) et Godot. En fin de circuit : capture d'albédo et commande `albedo`, l'albédo primant sur la photo.
- Départ connu : chaussée de Long Beach trop claire et trop colorée par endroits (0,45 à 0,66 selon la vue, cible 0,50 à 0,56, gris neutre) ; béton de Daytona et de Road Atlanta foncé sous Godot depuis le prompt 05.
- Scénarios d'itération : `RG_ONLY="matrices de couleur|équivalence scène de piste|description de scène|réglages d'image"`. Une valeur attendue qui recopie le contenu modifié se met à jour ; aucun seuil ne change.
- Critère de sortie : `asphalte` et `beton` au verdict `OK` pour les quatre circuits et les deux clients, ou écart consigné au titre de la priorité de l'albédo ; contrôles ci-dessus passés ; `gpu_ms` moyen de Sebring relevé ; « Acquis » proposé : calques ajoutés ou modifiés par circuit avec leurs valeurs, écarts restants. Essai en jeu demandé à l'utilisateur (non bloquant pour la suite) : chaussée de Long Beach et dalles de Sebring, par beau temps, dans les deux clients, face aux photos.
