# Prompt 03 — Temps virtuel : hôte et frontière

Modèle : Sonnet, thinking medium (synchronisation hôte-boucle, points d'injection de production)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-temps-virtuel.md](contrat-temps-virtuel.md), [contrat-audit.md](contrat-audit.md), [contrat-lanceur.md](contrat-lanceur.md).

- Objectif : les fichiers de la section « Prompt 03 » de `contrat-audit.md` n'attendent plus de durée réelle : chaque image client est un `host.Tick` suivi de `clock.Run(dt)` (boucle pas à pas, `HostOptions.LoopOptions`), chaque attente d'un état passe par `HeadlessEnvironment.Until`.
- Fichiers de départ : ceux de la section (lignes données) ; `src/RacingGame.Host/HostOptions.cs` (`LoopOptions`, l. ~82), `GameHost.Compose.cs` l. ~81 ; production à rendre injectable : `GameHost.Presentation.cs` l. ~10 et ~50, `GameHost.Recording.cs` l. ~87.
- Frontière client : aucune lecture nouvelle hors de `RacingGame.Host` côté client ; les contrôles « frontière » gardent toutes leurs assertions. Une attente de 60 s devient `Until` avec le délai de garde (`HeadlessEnvironment.Guard`), jamais un seuil de verdict.
- Un contrôle qui compte des événements produits par un travailleur cadencé en temps réel (FFB, DirectInput, adversaires) : attendre l'état final par `Until`, ne pas affirmer un nombre de ticks (voir « Pièges »).
- Scénarios d'itération : `RG_ONLY="hôte|frontière|entrées|enregistrement|pause"` (vérifier par `RG_LIST=1` que la liste couvre les fichiers touchés) ; puis 3 passes `RG_RESULTS` distincts dont une `RG_ORDER=shuffle` et une sous charge (un `powershell -NoProfile -Command "while(1){}"` par processeur logique) : empreintes identiques.
- Critère de sortie : contrôles verts, empreintes stables, plus aucun `Thread.Sleep` ni `DateTime.UtcNow` dans ces fichiers ; durée cumulée de ces contrôles relevée avant/après dans le compte rendu.
