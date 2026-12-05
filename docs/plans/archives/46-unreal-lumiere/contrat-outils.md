# Contrat — outils et règles du client Unreal

Lu par les prompts 02 à 15. `P` = `src/clients/RacingGame.Client.Unreal`.

## Moteur

- Unreal 5.8.4, trouvé par `tools/unreal/find-unreal.ps1`. Seuls les en-têtes du moteur sont installés (`Engine/Source/**.h`, aucun `.cpp`) : une propriété se vérifie dans l'en-tête, une variable console par `-ListCVars` (prompt 05), jamais de mémoire.
- Une seule instance d'Unreal à la fois, jamais pendant un build. Le premier lancement après un changement de `Config/DefaultEngine.ini` compile les shaders : jusqu'à 30 min, à lancer en arrière-plan et à attendre sans relancer.

## Commandes (depuis la racine du worktree)

| But | Commande |
|---|---|
| Construire | `./tools/unreal/build.ps1` (code de retour) |
| Tests sans rendu | `./tools/unreal/test.ps1` (tests `RacingGame.*`) |
| Importer | `./tools/unreal/import-content.ps1 -Stage <id> -Vehicle <id>` |
| DLL de l'hôte | `./tools/native/publish-host.ps1` |
| Matériaux (prompt 08) | `./tools/unreal/build-materials.ps1` |
| Planche (prompt 06) | `./tools/unreal/capture-track-render.ps1 -Tag <t> -Stage imola_2024 -State sec -Quality Haut` |

## Texte seul

- `P/Content/` est ignoré par git. Tout asset vient d'un script (`tools/unreal/*.py`) ou est créé en C++ à l'exécution. Les valeurs de réglage vivent dans le C++ ou les `.ini`, jamais dans un asset édité à la main.
- Shaders : fichiers `.ush` dans `P/Shaders/`, versionnés.

## Code

- Journal : catégorie `LogRacingRender` (déclarée dans `RacingRender.h`, prompt 03). Préfixes de ligne : `RG_RENDER`, `RG_ENV`, `RG_CAPTURE`, `RG_CLOUD`.
- Variable console : uniquement par `RacingRender::SetCVar(Nom, Valeur)` (priorité `ECVF_SetByCode`). Variable absente : `UE_LOG(LogRacingRender, Error, TEXT("RG_RENDER cvar absente : %s"))`. Variable d'un plugin facultatif : `RacingRender::SetCVarOptional` (absente = ligne `Log`, pas d'erreur).
- Client : aucune lecture hors de l'API C (`rg_host.h`, `rg_frame_view.h`).
- Repère Unreal : cm, X avant, Y droite, Z haut. Point glTF ou Godot `(x, y, z)` en m → Unreal `100 · (−z, x, y)`.

## Critères d'une planche (à partir du prompt 06)

- Le script rend 0, et `captures/rendu-unreal/<Tag>/` contient un PNG par vue, `gpu.txt` et `stats.txt`.
- `stats.txt` : une ligne par image, `<stage>-<etat>-<vue> luma=<0..1> noir=<fraction> brule=<fraction>`.
- Aucune ligne `RG_RENDER cvar absente`, `LogMaterial: Error` ni `LogShaderCompilers: Error` dans le journal de la planche.
