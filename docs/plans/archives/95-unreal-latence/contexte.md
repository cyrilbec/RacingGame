# Chantier « unreal-latence » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-08, utilisateur)

- Symptôme : latence volant → image ressentie ; rien d'autre de précis.
- Périmètre : Reflex, résolution dynamique, MegaLights, sortie HDR. « Tous doivent être réglables ou désactivables depuis les options du launcher. »
- Hors périmètre : build Shipping et cache PSO (autre chantier), VR, triple écran, Godot.
- Réussi si : le journal `RG_PERF` montre une latence jeu → rendu plus basse avec Reflex actif que coupé, à situation identique ; la résolution dynamique tient la cible choisie ; chaque réglage du lanceur change l'état journalisé.
- Essai en jeu : Unreal, circuit et voiture habituels, un tour avec Reflex coupé puis actif ; de nuit pour MegaLights ; HDR Windows activé pour le HDR.

## Faits établis (2026-12-08)

- `RacingRenderQuality.cpp` n'active Reflex qu'avec la génération d'images (`t.Streamline.Reflex.Enable = bFrameGen`).
- Plugins NVIDIA (DLSS, Streamline, StreamlineReflex) installés dans `C:\Users\Cyril\Epic Games\UE_5.8\Engine\Plugins\Marketplace` ; ils restent facultatifs dans le `.uproject`, donc pilotage par variables console, sans dépendance de module.
- `t.Streamline.Reflex.Mode` : 0 coupé, 1 faible latence, 2 avec boost (`StreamlineReflex.cpp` ~76).
- Latence lisible par l'interface moteur `ILatencyMarkerModule` (`Performance/LatencyMarkerModule.h`).
- La colonne `TargetFps` des préréglages (180, 120, 60, 0) n'est que journalisée aujourd'hui.
- Aucune mesure de latence, de cadence ou de saccade n'existe en conduite ; `-rgcapture` mesure `gpu_ms` hors conduite.
- Lumières : jusqu'à 128 sur le circuit, 2 spots de phare par voiture (ombre sur un seul).
- Noms de variables `r.DynamicRes.*`, `r.AllowHDR`, `r.HDR.UI.*` : connaissance du moteur, non vérifiés dans les sources installées (introuvables par recherche). `RacingRender::SetCVar` signale une variable absente.

## Options

| Option | Retenue | Raison |
|---|---|---|
| Reflex seul | non | l'utilisateur veut aussi résolution dynamique, MegaLights et HDR |
| Reflex, résolution dynamique, MegaLights, HDR | oui | choix de l'utilisateur |
| Avec build Shipping | non | écarté par l'utilisateur ; aucun script de cuisson, chemins relatifs au projet |

## Décisions

- Réglages `Unreal*` : Godot ne les affiche pas et n'a rien à traiter.
- « Préréglage » (Auto) : Reflex actif ; résolution dynamique à la `TargetFps` du préréglage (Ultra : coupée) ; MegaLights actif en Haut et Ultra seulement (Bas et Moyen sont sans lancer de rayons matériel) ; HDR coupé (dépend de l'écran).
- Rangs 46 à 49. Le 45 est laissé libre pour le plan 93, dont `PerfOverlay = 42` entre en collision avec `HeadlightShadows = 42` de `main` (plan 89) : à renuméroter avant sa fusion.
- Mesure par journal `RG_PERF` plutôt que par l'overlay du plan 93 : pas de dépendance à une branche non fusionnée, et valeurs comparables après coup.
- Pas de prompt de revue : ni physique ni FFB.

## Pré-mortem

- Latence inchangée au ressenti : le journal `RG_PERF` dit si Reflex a agi (prompt 02 avant le 03) ; la physique et la lecture du volant ne sont pas dans le périmètre.
- Image dégradée sans le voir venir : `ecran_pct` est journalisé, et le réglage se coupe.
- MegaLights bruité en mouvement : essai de nuit, défaut revu à la finalisation selon l'avis de l'utilisateur.
- HDR délavé ou HUD trop sombre : essai dédié ; coupé par défaut.
