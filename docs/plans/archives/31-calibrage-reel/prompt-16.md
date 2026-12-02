# Prompt 16 — Circuit Imola

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : vérifier que le circuit ne fausse pas les voitures calées sur essais isolés, et le corriger sinon. Résultat attendu : groupes `qss` et `track` des trois voitures dans leurs bandes, sans toucher un manifeste de voiture. Comportements touchés : surfaces, vibreurs, gomme, profil d'Imola, donc chronos et pilote automatique.
- Fichiers de départ :
  - `src/RacingGame.Client/stages/imola_2024/` : `stage.json`, `route.json` ; `src/RacingGame.Client/stages/README.md`.
  - `src/RacingGame.Client/surfaces/surfaces.json` et `surfaces.schema.json`.
  - `src/RacingGame.Physics/Track/` : `ImportedTrack.cs` (`TryQuery` l.66), `RoadAlignment.cs`, `RubberSettings.cs` ; `src/RacingGame.Physics/Surfaces/SurfaceCatalog.cs`.
  - `src/RacingGame.Physics.Headless/LapDriver.cs` (`Report` l.458, `EdgeMargin`), `ImolaScenarios.cs`, `RubberBaselineTool` (carte de gomme de référence).
  - Journal : lignes renvoyées à ce prompt par 10, 13 et 15.
- À faire, dans cet ordre, en s'arrêtant dès que les bandes sont tenues :
  1. Géométrie : longueur de la ligne médiane contre la longueur officielle (écart maxi 0,5 %), dénivelé contre la valeur publiée, largeur aux virages clés. Écart : le corriger s'il vient de `route.json`, sinon le noter comme limite (le `.glb` n'est pas modifiable ici).
  2. Par virage : vitesse mini du QSS de chaque voiture contre les cibles T ; rayon de la ligne ; a_y demandé comparé à D1 / D2. Un virage où les trois voitures s'écartent du même rapport désigne le circuit (rayon, largeur, limites), pas les voitures.
  3. Adhérence : l'asphalte sec de référence est celui sur lequel les pneus ont été calés ; une surface d'Imola qui s'en écarte a une raison écrite (peinture, vibreur). Gomme : gain sur la ligne dans une plage sourcée (quelques pourcents) ; sinon le ramener et régénérer la carte de référence.
  4. Vibreurs : hauteur et profil plausibles (quelques centimètres) ; pris à vitesse de course, la voiture ne décolle pas et garde du grip.
  5. Limites de piste du pilote : contrôler `LineOffsets` de la ligne retenue (pas de coupe par une échappatoire asphaltée).
- Interdit : modifier un manifeste de voiture ou une cible pour faire tomber un chrono ; ajuster l'adhérence d'une surface sans raison physique écrite.
- Les bancs sur sol plat utilisent le même asphalte de référence : s'il change, remesurer D1-D5 des trois voitures et le dire.
- Scénarios d'itération : `RG_ONLY="Imola|gomme|surfaces|calibrage réel"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat (références régénérées : empreintes, carte de gomme).
- Critère de sortie : cibles bloquantes `qss` et `track` des trois voitures dans leur bande, ou écart expliqué au journal (géométrie non modifiable, cible contestée) ; tour lancé bouclé pour les trois voitures ; 0 `FAIL`.
