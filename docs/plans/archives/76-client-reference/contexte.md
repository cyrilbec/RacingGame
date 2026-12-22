# Chantier « client-reference » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026) et règle de l'utilisateur : Godot et Unreal passent par la même interface (`FrameView`, `HostBuffers`, `SessionInfo`, commandes de `RacingGame.Host`, exportées en C par `RacingGame.Host.Native`). Il veut pouvoir brancher un troisième moteur sans toucher à l'hôte. Les plans 68 à 73 rapprochent les deux clients de la vue ; aucun ne prouve qu'un moteur neuf, qui n'a ni les sources de Godot ni celles d'Unreal, dispose de tout. Ce plan le prouve par un troisième client volontairement minimal.

## Fiche de cadrage

- Symptôme : rien ne montre qu'un troisième moteur peut dessiner le jeu par l'API C seule. Les contrôles de frontière lisent les sources de Godot et d'Unreal, pas un moteur qui part de zéro. Les lectures hors vue connues (regex de `materials_look.json`, nœuds cachés, réglages) sont des manques latents que seul un client sans fichier révèle.
- Réussi si : le client de référence joue Imola 10 s, une partie sous la pluie avec adversaires et un rejeu, n'appelle que des exports `rg_*`, n'ouvre aucun fichier du jeu, ne calcule aucune règle, ne classe aucun matériau, et trouve chaque donnée de chaque besoin de `besoins.json` ; chaque champ publié de la vue est rattaché à un besoin ou à une exemption motivée ; `docs/contrat-client.md` décrit exports, vues, ordre d'appel et ce qui reste au moteur. Essai en jeu : Godot et Unreal inchangés après les champs ajoutés.
- Priorité : prouver sans règle ajoutée dans l'hôte, puis ajouter seulement des champs additifs, puis la durée.
- Hors périmètre : audio FMOD (le client ouvre l'hôte avec `audio` = 0), entrées matériel (volant, DirectInput, retour de force : le client passe par le clavier du rappel `is_key_down`), toute fonction de rendu, tout test Godot ou Unreal, les plans 74 et 75 (leurs besoins sont marqués, pas comblés ici).

## Options étudiées

| Option | Verdict |
|---|---|
| Scénario statique : liste des champs de la vue contre une liste de besoins | écartée seule : ne prouve ni l'en-tête C, ni l'ordre d'appel, ni qu'une donnée est non nulle en jeu ; gardée comme scénario « couverture des vues » |
| Client C# du harnais, appelant `Exports.*` par pointeurs de fonction (comme `NativeHostScenarios`) | écartée : il partage les types C# de l'hôte et ne prouve pas que l'en-tête suffit |
| Client C (`cl`, comme `tools/native/bench/rg_bench.cpp`) | viable ; écartée : pas d'introspection des champs, JSON à écrire, un compilateur de plus |
| Client Python (`ctypes`) construit à partir des seuls en-têtes `rg_*.h` | retenue : l'introspection par nom de champ permet de classer chaque feuille de la vue ; `json` lit les descriptions ; `sys.addaudithook` prouve qu'aucun fichier du jeu n'est ouvert |

Les en-têtes sont la seule description du contrat que lit le client : s'ils sont faux ou incomplets, il échoue, ce qui est le but.

## Pré-mortem

- Le client prouve seulement ce que la liste de besoins énumère : cause principale d'un faux vert. Parades : prompt 01 mine les lectures hors vue de Godot et d'Unreal (ouvertures de fichier, `Regex`, `materials_look.json`) ; scénario « couverture des vues » : toute feuille de `rg_frame_view`, `rg_vehicle_visual_info`, `rg_session_info` et tout export de `rg_host.h` est rattaché à un besoin ou à une exemption motivée.
- Le client triche en lisant un fichier du jeu : crochet d'audit, jetons de matériaux interdits dans sa source.
- Partie jouée instable (temps réel) : attente d'un état (`simulated_seconds` ≥ 10), jamais d'une durée ; contrôles qualitatifs (fini, non nul au moins une image, borné), jamais une valeur exacte.
- DLL NativeAOT longue à produire ou MSVC absent : prompt 02 mesure la durée ; DLL non produite = échec (preuve non exécutée), jamais un saut.
- Un manque exige un nouvel export : pas d'export nouveau ici (version d'API non réservée) ; `Bloqué (décision : export …)`, question ouverte du compte rendu.
- Les champs ajoutés cassent un client : ajouts en fin de structure seulement, scénarios d'équivalence et de frontière gardés ; Unreal se reconstruit sur le nouvel en-tête, à contrôler après fusion.

## Faits établis (6 décembre 2026)

- Base : `campagne/clients-68-72` ; `RG_API_VERSION` 15 et `FrameView.CurrentVersion` 11 sur cette branche au moment de l'écriture ; v14 (plan 68), v15 (plan 69), v16 (plan 71) sont prises. Les plans 73, 74 et 75 sont écrits sur d'autres branches.
- 34 exports `rg_*` (`src/RacingGame.Host.Native/Exports.cs`, `Exports.Content.cs`), en-têtes `rg_host.h`, `rg_frame_view.h` (généré par `--write-native-header`), `rg_keys.h`. `rg_frame_view` porte ~35 blocs (voir `rg_frame_view.h`, « rg_frame_view »).
- `tools/native/bench/rg_bench.cpp` est un client C existant (fenêtre, vitesse) : il ne lit pas la vue complète.
- `NativeHostScenarios` appelle les exports en processus, horloge virtuelle (`NativePace`). Un client Python extérieur ne peut pas recevoir cette horloge : le verdict dépend d'un état de la simulation, pas de sa durée (règle « Scénarios et seuils » de `docs/regles-agents.md`).
- Session choisie par `session_path` (`SessionRequest`, `HostConditions` : météo, adversaires) ou par `vehicle_id` et `stage_id` ; rejeu par `replay_path`, pas fixe par `offline_step`, caméras par `replay_cameras`.
- Touches par le rappel `is_key_down(key_code)`, codes `RG_KEY_*` ; le profil clavier par défaut est `HostKeys.DefaultKeyboard` (haut = accélérateur).

## Décisions

- Le comblement d'un manque suit l'ordre : champ de la vue (varie par image) ; clé de la description de scène (`rg_content_describe_*`, statique) ; champ de `rg_vehicle_visual_info` ou `rg_session_info` (statique, lié à la session) ; export nouveau seulement après décision de l'utilisateur.
- Une seule version d'API et de `FrameView` est prise par ce plan, au premier comblement qui change une disposition (v17 attendue, à confirmer sur la branche) ; sans comblement, aucune version. Elle est inscrite dans « Acquis » dès qu'elle est prise.
- Un champ ajouté lu par le seul client de référence prend une entrée `[contrat]` citant « client de référence » dans les tables de `FrontiereClientScenarios.cs` (forme du plan 73 si intégré). Il n'y a pas de lecture factice dans Godot ou Unreal.
- Le lanceur C# n'utilise ni horloge, ni `Sleep`, ni durée : `Process.WaitForExit` borné et état attendu par le client.
- Le contrat de documentation est `docs/contrat-client.md`. Le plan 72 (prompt 04) prévoit une section « Contrat d'adaptateur » dans `docs/portage-moteur.md` : elle doit renvoyer vers ce fichier au lieu de le dupliquer (mise à jour du plan 72 à faire, non faite ici).
- Le plan 72 contrôle les règles en double dans Unreal et Python : `tools/reference_client/` devient son troisième client (jetons interdits à ajouter à son contrat).

## Ordre dans la campagne

Après les plans 71 et 73, idéalement après 74 et 75, avant le plan 72. L'index du plan 73 écrit « 73 après 71 et 72 » : l'ordre à tenir est 71, 73, (74, 75), 76, 72 (décision de l'utilisateur du 6 décembre 2026) ; l'index du 73 est à corriger à l'intégration.
