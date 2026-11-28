# Prompt 02 — Enregistrement des sessions conduites

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-essais.md](contrat-essais.md).

- **But** : chaque essai en jeu laisse un `.rgreplay` qui se re-simule au bit près en headless, pour relever les chiffres d'une sensation.
- **Départ** : `src/RacingGame.Session/Replay/ReplayRecorder.cs` (existe, pas encore utilisé par le client), `src/RacingGame.Client/RacingGameRoot.cs` (composition de la session), `docs/replay.md`.
- **Client** : en conduite (pas en rejeu), envelopper la source de commandes du pilote dans `ReplayRecorder` ; écrire la tentative selon le contrat (nom, dossier, déclencheurs, durée minimale, rotation des 30 fichiers, écriture hors du fil physique). Un départ d'essai (prompt 01, s'il est fait) entre dans le nom ; sans lui, le nom n'a pas de suffixe.
- **Garde** : aucune allocation par pas sur le fil physique au-delà de la capacité réservée par l'enregistreur ; vérifier le budget de la boucle (le test `verify_ffb_ui.gd` est sensible au temps de calcul en Debug).
- **Scénario headless** (nouveau `*Scenarios.cs`) : une session conduite par une source de commandes scriptée, enregistrée avec la même enveloppe que le client puis rejouée, donne le même état final au bit près ; une tentative de moins de 2 s n'est pas écrite ; la rotation garde les 30 plus récentes.
- **Contrôle Godot** : script ciblé dans `tools/` : conduite courte, « Recommencer », fichier présent dans `user://replays/` puis relu par `ReplayLauncher` sans avertissement ; inscrit dans `verify.ps1`.
- **Docs** : `docs/replay.md` (section client : enregistrement, emplacement, rotation).
