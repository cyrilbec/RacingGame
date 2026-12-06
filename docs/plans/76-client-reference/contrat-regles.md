# Contrat — règles du client de référence et du comblement

Lu par les prompts 02 à 09. La règle de l'utilisateur prime : un troisième moteur se branche sans toucher à l'hôte.

## Le client de référence

- Fichiers : `tools/reference_client/rg_binding.py` (ctypes construit des seuls en-têtes), `tools/reference_client/rg_reference_client.py` (client et rapport), `tools/reference_client/besoins.json` ([contrat-besoins.md](contrat-besoins.md)), `tools/reference_client/run.ps1` (produit la DLL si absente ou périmée, lance le client). Lanceur C# : `src/RacingGame.Physics.Headless/ReferenceClientScenarios.cs`. Python lancé par `python -I`.
- Ne lit que `src/RacingGame.Host.Native/include/rg_host.h`, `rg_frame_view.h`, `rg_keys.h` et la DLL `artifacts/native/bin/RacingGame.Host.Native.dll`. N'importe rien de `src/` ni du jeu.
- Interdits : ouvrir un fichier sous la racine du contenu ou sous `src/` (crochet `sys.addaudithook`, événement `open`, rapporté dans `fichiers_ouverts`) ; appeler un symbole de la DLL qui ne commence pas par `rg_` ; écrire un jeton de matériau (`asphalt`, `tarmac`, `gravel`, `grass`, `sand`, `snow`, `dirt`, `mud`, `concrete`, `kerb`, `curb`) ; combiner des champs (aucune somme, comparaison de seuil ou règle : seuls `controle` et les parties jugent). Le client écrit sa propre requête de session dans un dossier temporaire : c'est le rôle du launcher, permis.
- Partie : `rg_host_create` (`audio` = 0, `engine` = 1, `user_data_dir` temporaire, `owns_user_data` = 1), `rg_host_start`, `rg_host_tick` en boucle (`real_dt` mesuré, pas de `Sleep` de durée fixe côté lanceur C#), fin quand `simulated_seconds` ≥ 10 ou borne de sécurité de 120 s côté client. Touches par `is_key_down`. Événements vidés à chaque image par `rg_host_next_event`.
- Rapport JSON `artifacts/reference-client/rapport.json` : `version`, `api`, `frame_view`, `besoins` (`id`, `etat`, `detail`), `exports_appeles`, `exports_exemptes` (avec raison), `fichiers_ouverts`, `symboles_hors_api`, `jetons_interdits`, `couverture` (feuilles non rattachées). Jamais de trace recopiée au compte rendu : chiffres et chemins.
- Un export de `rg_host.h` non appelé et non exempté est un échec. Exemptions admises : `[diag]` (`rg_diag_solver_hash`) et `[modele]` (exports qui reçoivent une donnée lue sur le modèle du moteur : `rg_host_set_anchors`, `rg_host_set_body_bounds`, `rg_host_set_wiper_geometry`, `rg_host_set_windscreen`) ; le client les appelle quand la description de véhicule donne les valeurs, et justifie l'exemption sinon.

## Scénarios (libellés exacts)

- « client de référence : liaison C » : ctypes construit des en-têtes ; `ctypes.sizeof` égale chaque `static_assert` des en-têtes et `rg_frame_view_size()` de la DLL. Charge la DLL, ne joue pas.
- « client de référence : couverture des vues » : sans DLL ; chaque feuille de `rg_frame_view`, `rg_vehicle_visual_info`, `rg_session_info`, chaque type d'événement et chaque export est rattaché à un besoin (`lectures`) ou à `ignores` ; toute `lectures` se résout dans les structures. Message : chemin non classé.
- « client de référence : API seule » : partie jouée ; `fichiers_ouverts`, `symboles_hors_api`, `jetons_interdits` vides ; exports non appelés exemptés.
- « client de référence : besoins couverts » : partie jouée ; aucun besoin `absent` ni `manque`. Message : `id`, état, détail.
- Déterminisme : le lanceur C# n'utilise ni horloge, ni `Sleep`, ni durée ; `Process.WaitForExit` borné (borne de sécurité seulement) ; dossiers temporaires par `HeadlessEnvironment.UniqueName`. Valeurs machine sur une ligne `~`.

## Comblement d'un manque

1. Ordre : champ de la vue ; clé de la description de scène ; champ de `rg_vehicle_visual_info` ou de `rg_session_info` ; export nouveau seulement après décision (`Bloqué (décision : export <nom>)`, jamais d'export ni de version pour lui).
2. Additif : champ en fin de structure ou clé JSON nouvelle ; aucun champ retiré, déplacé ni changé de sens ; valeurs des champs existants identiques (scénarios d'équivalence et de frontière inchangés).
3. Écrit par le publieur ou le constructeur concerné de `RacingGame.Host` (`FrameViewBuilder`, `*Publisher`, `SceneInfo`, `SessionInfoBuilder`), jamais calculé par le client. Une règle déjà codée dans Godot ou Unreal est déplacée dans l'hôte seulement si le plan 73 ou 71 l'a déjà fait ; sinon `Bloqué (décision : règle)`.
4. Disposition changée : `FrameView.CurrentVersion` et `RG_API_VERSION` +1, une seule fois pour tout le plan (valeur inscrite dans « Acquis » du prompt qui la prend) ; `--write-native-header` ; en-tête versionné ; constantes et tailles de `NativeHeaderWriter` alignées.
5. Une entrée `[contrat]` (raison « lu par le client de référence ») est ajoutée aux tables de `FrontiereClientScenarios.cs` pour tout champ lu seulement par lui ; `besoins.json` reçoit la lecture ; `docs/contrat-client.md` le champ.
6. Aucun scénario ni seuil existant n'est modifié ou affaibli.

## Plans 74 et 75

Un besoin couvert par le plan 74 (matériaux et aspect) ou 75 (dégâts) est marqué `plan` tant que leurs champs ne sont pas dans la base ; s'ils le sont, il est lu comme les autres.
