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

- Prompt 01 : projet `RacingGame.Host.Native` ; scénarios « natif : composition », « natif : touches » (62 touches) ; fragment RG_ONLY `natif :|architecture`.
- Prompt 02 : exports de cycle de vie, image et événements ; `rg_last_error` complet ; `AllowUnsafeBlocks` (Headless).
- Prompt 03 : `rg_host_session_info` ; `rg_vehicle_info` 144 o, `rg_session_info` 200 o ; roues et volant par nom Godot, `brakes` = NULL.
- Prompt 04 : `rg_frame_view` 5800 o, `rg_host_event` 76 o ; empreinte 0fe9a85ea3367d32 (20 000 pas, Porsche 992 Cup, Imola).
- Prompt 05 : publication NativeAOT OK (13 exports, DLL 10,9 Mo) ; VS 2026 trouvé par repli dans find-msvc.ps1.
- Prompt 07 : projet Unreal 5.8.4 (Interchange seul, GLTFImporter absent) ; import Imola/Cup OK ; écart piste 0,054 cm, voiture 0,000 cm.
- Prompt 08 : hôte dans Unreal (`URacingHostSubsystem`, `ARacingGameMode`) ; test Lifecycle OK ; 377 PASS. Volant en exclusif premier plan : Godot et Unreal ne peuvent pas avoir le retour de force en même temps. FMOD Studio absent sous Unreal (vibreurs seuls).
- Prompt 06 : empreinte AOT = JIT ; tick moyen 490 µs ; essai Moza à faire (`run-bench.ps1 -Drive`).
- Prompt 09 : `ARacingCarPawn`, HUD, clavier ; alignement roues 3,75 cm ; carte Imola 110 acteurs ; pas de rayon avant ni course de suspension dans `rg_vehicle_info`.
- Prompt 10 : 4 durcissements (arrêt de NativeHost, poignées create/destroy) ; carrossage écrit à la main dans RacingCarPawn.cpp (point ouvert).

## Prompts

- [Prompt 01 — Projet natif et composition](prompt-01.md) — Fait
- [Prompt 02 — API C : cycle de vie, image et événements](prompt-02.md) — Fait — dépend de 01
- [Prompt 04 — En-tête généré et empreinte du solveur](prompt-04.md) — Fait — dépend de 02
- [Prompt 03 — Informations de session à plat](prompt-03.md) — Fait — dépend de 04
- [Prompt 05 — Publication NativeAOT](prompt-05.md) — Fait — dépend de 03
- [Prompt 06 — Banc C++ et empreinte AOT](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Projet Unreal et import du contenu](prompt-07.md) — Fait — dépend de 05
- [Prompt 08 — Hôte dans Unreal](prompt-08.md) — Fait — dépend de 06, 07
- [Prompt 09 — Voiture, caméra et vitesse dans Unreal](prompt-09.md) — Fait — dépend de 08 — essai en jeu
- [Prompt 10 — Revue](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Finalisation](prompt-11.md) — À faire — dépend de 10 — essai en jeu
