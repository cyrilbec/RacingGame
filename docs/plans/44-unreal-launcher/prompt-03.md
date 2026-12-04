# Prompt 03 — Clavier par positions physiques

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : section « Touches » du contrat. Fichiers d'en-tête seulement, plus le banc.
  - `rg_keys.h` : quatre touches ajoutées (`RG_KEY_PAGE_UP`, `RG_KEY_PAGE_DOWN`, `RG_KEY_HOME`, `RG_KEY_END`), valeurs de `HostKeys`.
  - `tools/native/bench/rg_win_keys.h` : champ `vk` de `rg_win_key_table` remplacé par `scan` (code de balayage du jeu 1 ; touche étendue : `0xE000 | code`) ; `rg_win_vk_from_key` rend `MapVirtualKeyW(scan, MAPVK_VSC_TO_VK_EX)` ; nouvelle fonction `rg_win_vk_at(index)` pour le parcours de la table. Commentaire d'en-tête : la table désigne des positions, pas des caractères.
  - Codes : ceux d'un clavier QWERTY américain (référence : « Keyboard Scan Code Specification » de Microsoft, jeu 1). Touches étendues : flèches, `Insert`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl` et `Alt` de droite, `Enter` et `/` du pavé numérique. Les 13 références du contrat sont vérifiées par le scénario.
  - Le banc (`tools/native/bench`) compile avec la nouvelle table. Le client Unreal est adapté au prompt 05 (`RacingKeyboard.cpp`).
  - Résultat attendu : une liaison faite dans Godot sur la touche physique « A » d'un clavier AZERTY (position `Q` américaine) répond à la même touche dans Unreal.
- Fichiers de départ : `src/RacingGame.Host.Native/include/rg_keys.h`, `tools/native/bench/rg_win_keys.h`, `tools/native/bench/` (grep `rg_win_`), `src/RacingGame.Host/HostKeys.cs`.
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`).
- Scénarios d'itération : `RG_ONLY=natif : positions|natif : constantes|natif : touches` ; fin de prompt : mêmes scénarios, `./tools/native/run-bench.ps1`.
- Critère de sortie : `natif : positions physiques` vert ; banc vert.
