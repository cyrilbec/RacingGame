# Chantier « Réalisation des objets de bord de piste » — index

Orchestrateur : Haiku, thinking low

Objectif : livrer sur Sebring un pilote jouable avec obstacles rigides, barrières de pneus déformables et objets mobiles, dont des panneaux qui cèdent au-delà d'un seuil de force.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 105-realisation-objets-bord-piste

## Règles communes

- Détecter les candidats dans le GLB de Sebring et les rapprocher des placements et collisions existants. Prévoir des corrections persistantes après le retour des essais en jeu.
- Initialiser et documenter les réglages du pilote. Un circuit sans configuration conserve son comportement. Une entrée invalide est signalée et conserve le traitement existant de l'objet.
- Validation : scénarios ciblés par prompt ; suite complète au dernier prompt. Les échecs préexistants de la base sont consignés et comparés, pas corrigés dans ce plan.
- Les trois familles sont essayées ensemble dans Godot sur Sebring. Le portage Unreal et le déploiement sur les autres circuits feront l'objet d'un plan suivant.

## Contrats figés

- [contrat-realisations.md](contrat-realisations.md) : invariants communs et résultats confirmés de l'étude 104.

## Acquis

- Prompt 01 : l'outil de Sebring produit un manifeste déterministe à partir des GLB, placements et collisions, avec corrections persistantes et diagnostics des associations ambiguës.
- Prompt 01 : quatre témoins pilotes sont définis — mur, segment de 175 pneus sur 10,397 m, panneau de freinage et plot isolé.
- Prompt 02 : `TireBarrierManifest` valide le sidecar et `StageSetup.TireBarriers` porte les segments configurés, avec repli vers les collisions d'origine en cas de donnée invalide.
- Prompt 02 : la compression dissipative est publiée par `PhysicsSession.TireBarrierCompressions`, restaurée au reset et couverte par les scénarios ciblés.
- Prompt 03 : `MobileObjectWorld` conserve un état 6DOF partagé, applique les contacts réciproques, le sommeil et le réveil, puis reconstitue les panneaux cassés au reset.
- Prompt 03 : le seuil de panneau est vérifié à 400, 800, 1 000 et 2 000 Hz ; les six scénarios mobiles ciblés passent.
- Prompt 04 : les poses du même pas passent par un snapshot préalloué vers `FrameView` et `IHostBuffers.TracksideObjects` ; identifiants et liaisons sont publiés dans `SessionInfo`.
- Prompt 04 : les contrôles ciblés d'ordre stable, reset, circuit vide et copie sans allocation passent ; l'export natif `rg_host_trackside_objects` est ajouté.
- Prompt 05 : Godot conserve les indices source, anime les placements mobiles et pneus, affiche les pièces cassées et fournit un mode d'inspection sur Sebring.
- Prompt 05 : build Debug sans avertissement et `verify_trackside.gd` PASS ; les essais en jeu mouvement, rupture, reset et déformation restent à faire.
- Prompt 06 : quatre bancs de charge passés à 1 000 et 2 000 Hz, zéro allocation/abandon, maximum 40,39 µs par pas pour deux voitures et six états.
- Prompt 06 : les scénarios mobiles et le rejeu à 60/144 images/s passent ; correction de la double conversion, du sens de compression et de l'extraction des clips pneus dans Godot.
- Prompt 07 : documentation finale et fiche d'essai Sebring publiées ; clôture et archivage effectués à la demande de l'utilisateur malgré 25 échecs headless et une passe verify-quick interrompue.

## Prompts

- [Prompt 01 — Détection GLB et manifeste pilote de Sebring](prompt-01.md) — Fait
- [Prompt 02 — Barrières fixes amortissantes](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Objets mobiles et rupture des panneaux](prompt-03.md) — Fait — dépend de 01
- [Prompt 04 — Publication des poses et des états](prompt-04.md) — Fait — dépend de 02, 03
- [Prompt 05 — Rendu et inspection dans Godot](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Revue physique et déterministe](prompt-06.md) — Fait — dépend de 02, 03, 04, 05
- [Prompt 07 — Finalisation et validation complète](prompt-07.md) — Fait (validation ignorée à la demande de l'utilisateur) — dépend de 06
