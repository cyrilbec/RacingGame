# Chantier « client Unreal » — index

Orchestrateur : Haiku, thinking low

Objectif : l'hôte publié en DLL NativeAOT avec une API C, validé par un banc C++, puis un client Unreal 5 minimal où la Porsche 992 Cup roule sur Imola. Godot reste le client principal, inchangé.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 38-client-unreal

## Règles communes

- Aucun fichier de `src/RacingGame.Client` modifié (sauf la `.sln`) ; aucune empreinte régénérée.
- Outillage absent (Visual Studio C++ au prompt 05, Unreal au prompt 07) : `Bloqué (outillage : …)` ; l'utilisateur installe, puis le prompt est relancé.
- Projet Unreal en texte seul : `Binaries/`, `Intermediate/`, `Saved/`, `Content/` jamais versionnés.
- Validation : `AGENTS.md` ; les prompts C++ et Unreal ajoutent leurs scripts (`tools/native/`, `tools/unreal/`) ; Godot complet au prompt 11.

## Contrats figés

- [contrat-composition-native.md](contrat-composition-native.md) : projet `RacingGame.Host.Native`, `NativeHost`, codes clavier.
- [contrat-api-c.md](contrat-api-c.md) : options, exports, erreurs, `rg_keys.h`.
- [contrat-session-info.md](contrat-session-info.md) : `rg_session_info` à plat.
- [contrat-entete.md](contrat-entete.md) : `rg_frame_view.h` généré, empreinte du solveur.
- [contrat-banc.md](contrat-banc.md) : publication NativeAOT, banc C++, scripts.
- [contrat-unreal.md](contrat-unreal.md) : projet, import, classes, tests Unreal.

## Acquis

- Prompt 01 : scénarios « natif : composition » et « natif : touches » ; 62 éléments clavier ; projet ajouté à RacingGame.sln (racine) et au Graph d'architecture ; fragment RG_ONLY `natif :|architecture`.
- Prompt 02 : exports faits : rg_api_version, rg_frame_view_size, rg_host_{create,start,tick,notify_key,set_focused,send_action,next_event,destroy}, rg_last_error ; `rg_last_error` rend la longueur complète du message ; `AllowUnsafeBlocks` ajouté au csproj de Headless. - Prompt 03 : rg_host_session_info exporté ; sizeof(rg_vehicle_info) = 144, sizeof(rg_session_info) = 200 (static_assert 64 bits) ; nœuds retenus : roues WheelFrontLeft/WheelFrontRight/WheelRearLeft/WheelRearRight, volant SteeringWheel ; brakes = NULL (aucun étrier dans le modèle).
- Prompt 03 : rg_host_session_info exporté ; sizeof(rg_vehicle_info) = 144, sizeof(rg_session_info) = 200 (static_assert 64 bits) ; nœuds retenus : roues WheelFrontLeft/WheelFrontRight/WheelRearLeft/WheelRearRight, volant SteeringWheel ; brakes = NULL (aucun étrier dans le modèle).
- Prompt 05 : publication NativeAOT OK (`tools/native/publish-host.ps1`, 13 exports rg_*, DLL 10,9 Mo, 8,3 s) ; VS 2026 (Insiders) trouvé par repli dans find-msvc.ps1.
- Prompt 06 : empreinte AOT = JIT = 0fe9a85ea3367d32 (Porsche 992 Cup, Imola, 20 000 pas) ; rg_host_tick moyen 490 µs au banc ; vitesse lue dans dynamics.speed_mps. Essai matériel Moza à faire (`./tools/native/run-bench.ps1 -Drive`).
- Prompt 04 : sizeof(rg_frame_view) = 5800, sizeof(rg_host_event) = 76 ; empreinte à 20 000 pas (Porsche 992 Cup, Imola) = 0fe9a85ea3367d32 ; `--write-native-header` écrit l'en-tête ; `rg_diag_solver_hash` rend -1 sur argument nul.

## Prompts

- [Prompt 01 — Projet natif et composition](prompt-01.md) — Fait
- [Prompt 02 — API C : cycle de vie, image et événements](prompt-02.md) — Fait — dépend de 01
- [Prompt 04 — En-tête généré et empreinte du solveur](prompt-04.md) — Fait — dépend de 02
- [Prompt 03 — Informations de session à plat](prompt-03.md) — Fait — dépend de 04
- [Prompt 05 — Publication NativeAOT](prompt-05.md) — Fait — dépend de 03
- [Prompt 06 — Banc C++ et empreinte AOT](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Projet Unreal et import du contenu](prompt-07.md) — À faire — dépend de 05
- [Prompt 08 — Hôte dans Unreal](prompt-08.md) — À faire — dépend de 06, 07
- [Prompt 09 — Voiture, caméra et vitesse dans Unreal](prompt-09.md) — À faire — dépend de 08 — essai en jeu
- [Prompt 10 — Revue](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Finalisation](prompt-11.md) — À faire — dépend de 10 — essai en jeu
