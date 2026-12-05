# Prompt 02 — Mode hors ligne à pas fixe (si la mesure échoue)

Modèle : Sonnet, thinking high.

Contrats à lire : [contrat-rejeu.md](contrat-rejeu.md) (« Mode hors ligne »).

- Objectif et périmètre : `offline_step`, API version 5, chemin synchrone de la simulation pour un rejeu ; liaison Unreal (`struct_size` 112, option `-rgofflinestep`). Sans objet si le prompt 01 a conclu « déterministe ».
- Fichiers de départ : `src/RacingGame.Host.Native/include/rg_host.h` (`rg_host_options` l.60-77), `Exports.cs` (`Create`), `NativeHost.cs` (`BuildOptions`), `src/RacingGame.Host/HostOptions.cs`, `GameHost.cs`, `src/RacingGame.Session/RealtimePhysicsLoop.cs`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostSubsystem.cpp` (`FillOptions` l.65).
- Ne pas modifier le scénario du prompt 01 ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY="natif :"` ; fin de prompt : la même commande, plus `./tools/verify-quick.ps1 -HeadlessOnly` (la boucle physique est touchée).
- Critère de sortie : « natif : rejeu à pas fixe » vert avec `offline_step` = 1 ; aucun autre scénario cassé ; `publish-host.ps1` réussit.
