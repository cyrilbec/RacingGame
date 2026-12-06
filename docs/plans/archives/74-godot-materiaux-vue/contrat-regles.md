# Contrat — classes, grille de décision, scénarios

Lu par les prompts 01 et 02 (11 : rappel). Lecture des fichiers de contenu : `RacingGame.Frontend/Scene` seul ; Godot et Unreal reçoivent la description.

## Classes

| Classe | Sens | Sort |
|---|---|---|
| P | rôle : la clé classe des noms (matériaux ou nœuds du GLB) | publiée dans `roles`, lue par Godot et Unreal |
| V | valeur : réglage numérique de contenu utile aux deux moteurs | publiée dans `values`, lue par Godot et Unreal (chaque moteur l'applique à son shader) |
| R | rendu Godot pur : budget, LOD ou paramètre de shader sans équivalent ailleurs | reste lue par Godot, liste `RenduGodotPur` justifiée |
| D | déjà publiée | rien à faire (vérifiée par B) |
| O | hors périmètre (autre fichier, aucune règle propre à Godot) | signalée au rapport final |

## Grille de décision (dans l'ordre)

1. La clé contient une expression ou une liste de noms : P (jamais R), même si son effet est un réglage de shader.
2. Sinon, un paramètre équivalent existe dans les matériaux ou scripts d'Unreal (`tools/unreal/rg_*materials.py`, `rg_grass.py`, `Source/**`, relevé au prompt 01) : V.
3. Sinon, le réglage ne vaut que pour un shader, un budget ou un niveau de détail de Godot : R, avec une raison d'une ligne qui nomme l'absence d'équivalent.
4. Un champ publié sans équivalent applicable côté Unreal reste publié (Godot le lit) ; Unreal l'inscrit dans `UnrealNotRead` avec la raison `[moteur] …`, relevée à l'essai final.
5. Un lot garde 8 champs au plus ; l'excédent passe au lot suivant ; un lot vide est `Fait` sans changement, le dire au compte rendu.

## Scénarios (fichier `src/RacingGame.Physics.Headless/FrontiereMateriauxScenarios.cs`, `NativeHostScenarios.Roles.cs` pour D ; enregistrés dans `Program.cs` près de « frontière : équivalence scène de piste »)

| Libellé exact | Contrôle | Échec attendu sur la base |
|---|---|---|
| A « frontière : Godot ne lit pas materials_look.json » | dans `src/clients/RacingGame.Client.Godot/**/*.cs` (hors `obj/`, `bin/`, lignes de commentaire), les jetons `materials_look`, `SurfaceFamilies.FileName`, `ReadLookObject` n'apparaissent que dans les fichiers de la table `RenduGodotPur` (fichier, jeton, raison) ; une entrée sans jeton dans son fichier est périmée (échec) ; chaque propriété de `StageSceneInfo.Roles` et `Values` est lue par un fichier de Godot (jeton = nom de propriété) | toutes les lectures actuelles sont hors table |
| B « frontière : rôles de la description » | pour Imola, Sebring, Road Atlanta, Daytona, Long Beach : chaque liste de `Roles` égale, dans l'ordre, à la liste en dur ; les listes viennent des anciennes expressions appliquées aux noms du GLB (script jetable du prompt 02, jamais du code testé) | listes vides (`StageRoles.Empty`) |
| B2 « frontière : valeurs de la description » | mêmes circuits : chaque champ de `Values` égal à la valeur en dur relevée dans `materials_look.json` avec les bornes et défauts de Godot | valeurs par défaut |
| C « frontière : Unreal lit la description de scène » | chaque clé JSON de `roles` et `values` (liste du [contrat-description.md](contrat-description.md)) apparaît entre guillemets dans une ligne de code de `tools/unreal/*.py`, ou figure dans `UnrealNotRead` (clé, raison `[moteur] …`) ; aucune ligne de code de `tools/unreal/*.py` ne contient `materials_look` | aucune clé lue |
| D « natif : rôles et valeurs de la description » | JSON de `rg_content_describe_stage` (Sebring, Road Atlanta) : `roles` et `values` égaux à `StageSceneDescription` et aux valeurs en dur de B, version 1, libération sans fuite | clés absentes |

Libellés de B et B2 : un seul PASS par circuit et par groupe, message d'échec « circuit : liste ou champ ». Tables et valeurs en dur figées au prompt 02 ; aucun prompt suivant ne les modifie (un seuil faux est `Bloqué (échec : …)`).
