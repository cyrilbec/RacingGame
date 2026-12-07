# Prompt 06 — Sessions factices multiples (rejeu, tour, choc, défaut, caméra)

Modèle : Sonnet, thinking high (sessions déterministes, rejeu)

Contrats à lire : [contrat-zero.md](contrat-zero.md).

- Objectif : `Play(ProbeScript)` avec cache par script, puis les sessions « rejeu », « tour », « choc », « défaut », « caméra » du contrat ; retirer de `ZeroAllowed` les champs qu'elles rendent non nuls.
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (l.57-192, l.211-316, l.353-384), `src/clients/RacingGame.Client.Probe/ProbeClient.cs`.
- Le client factice reste sur le contrat seul ; un état se provoque par entrée, commande, réglage ou contenu de test, jamais par écriture dans l'hôte.
- Durée totale de la suite : chaque session ≤ 30 s de calcul ; noter les durées.
- Scénarios d'itération : `RG_ONLY=frontière champs consommés|frontière client factice`.
- Critère de sortie : contrôles verts, `ZeroAllowed` réduite des champs de ces groupes ; un champ inatteignable = `Bloqué (décision : champ mort …)`.
