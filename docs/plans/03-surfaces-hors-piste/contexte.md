# Chantier « physique des surfaces hors piste » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Constat (état au 2026-11-26)

- `FlatBvhTrackQuery.ToSurfaceType` replie les matériaux : `Grass → Mud`, `Sand → Gravel`, `Dirt → Dirt`, `Curb → TarmacDry`. Sable et gravier ont donc le même comportement, et l'herbe utilise le profil de la boue.
- Les profils hors piste (`gravel`, `dirt`, `mud`, `snow`, `ice`) sont définis **par véhicule** dans `vehicle.json`. La Porsche ne définit que `tarmacDry` et `tarmacWet`. Les autres profils sont remplis de zéros, et `VehicleSimulator.ConfigureSurfaceProfiles` (`VehicleSimulator.Tires.cs`) retombe alors sur le **grip du pneu sur asphalte** (`TireLongitudinalGrip`/`TireLateralGrip`), sans creusement ni traînée. Hors piste, la voiture adhère donc presque comme sur la piste : c'est la cause principale du défaut ressenti.
- `RollingResistance` et `LateralPlowDrag` sont additionnés à la force du pneu puis bornés par `ClampGrip`. La résistance du sol ne peut donc jamais dépasser l'adhérence, alors qu'un bac à gravier freine surtout par enfoncement et bulldozing, sans passer par le frottement du pneu.
- La rugosité (`FlatBvhTrackQuery.Roughness`) est codée en dur. Elle n'agit que si le profil a une `RoughnessLoadAmplitude`, qui vaut 0 par défaut.
- Il n'y a ni enfoncement de la roue, ni contact du fond plat avec le sol meuble, ni effet de l'herbe mouillée.

## Objectif

1. **Catalogue global des surfaces hors piste** (`surfaces.json`). Il ne dépend ni du circuit ni du véhicule : une même surface se comporte de la même façon sur tous les circuits. Seuls les profils d'asphalte (`tarmacDry`, `tarmacWet`) restent propres au véhicule, car ils dépendent du pneu.
2. **Physique spécifique par surface**, avec un modèle sol/pneu inspiré de la terramécanique (Bekker pour l'enfoncement, Janosi-Hanamoto pour le cisaillement) :
   - **Herbe** : faible adhérence, qui chute fortement avec la vitesse de glissement (la sève et les brins lubrifient). Elle est très dégradée quand l'herbe est mouillée. Enfoncement faible, sol bosselé. Freiner roues bloquées n'y sert presque à rien.
   - **Gravier** (bac FIA, galets roulés de 5 à 16 mm sur environ 250 mm de profondeur) : adhérence moyenne avec un pic à fort glissement. Enfoncement marqué, qui diminue avec la vitesse (la roue survole la couche). Forte résistance au roulement par compactage et bulldozing. Une roue bloquée pousse un bourrelet de gravier devant elle. Une glisse latérale crée une butée qui peut faire basculer la voiture. Le fond plat touche le gravier et la voiture peut s'échouer.
   - **Sable** : enfoncement plus profond que le gravier. Le patinage fait creuser la roue (enfoncement lié au glissement) : une voiture arrêtée dans le sable ne doit presque pas pouvoir en sortir seule. Freine plus vite que le gravier.
   - **Terre** (bas-côtés compacts) : adhérence assez bonne mais rugueuse, enfoncement faible. Elle devient de la boue quand elle est mouillée.
3. **Forces du sol séparées du frottement du pneu** : le compactage et le bulldozing ne sont plus bornés par `ClampGrip`.
4. **État par roue** : enfoncement dynamique avec constantes de temps, surface vue par roue et mélange déjà existant aux transitions.
5. **Nettoyage** de l'ancienne physique : profils hors piste par véhicule, repli sur le grip d'asphalte, `SurfaceType.Mud`, `Snow` et `Ice`, rugosité codée en dur, champs de creusement et de traînée dans `SurfacePhysicsProfile`.
6. **Retour de force, audio et rendu** cohérents avec les nouvelles surfaces.
7. **Facteur d'adhérence hors piste par pneu** : facultatif, par surface et par modèle de pneu. Un slick tient moins qu'un pneu de route sur l'herbe ou la terre. La surface reste décrite par le catalogue global ; seul le pneu module son μ.
8. **Vibreurs** : un type de surface à part. Leur adhérence dérive du profil d'asphalte du véhicule, multiplié par les facteurs du catalogue. La peinture est un peu moins adhérente au sec et nettement plus glissante sous la pluie.
9. **Débris ramenés sur la piste** : une roue sale dépose sur l'asphalte la terre, le gravier ou le sable qu'elle perd. Ces dépôts forment une couche `Debris` de la grille du chantier gomme-piste : glissante, balayée par les passages et visible au rendu.

Comportement inchangé sur l'asphalte : tant que les roues ne touchent pas une surface hors piste, les forces sont identiques à aujourd'hui (même pas fixe, mêmes entrées, mêmes résultats). Toutes les assertions existantes sur l'asphalte et le mouillé restent vertes sans retouche de seuil.

## Décisions prises (2026-11-26)

1. **Neige et glace** : supprimées. Les matériaux `Snow`/`Ice` des terrains déjà importés sont lus comme `Dirt`.
2. **Facteur par pneu** : inclus (prompt 03, `offTrackGrip` par modèle de pneu).
3. **Vibreurs** : inclus (type `Curb`, entrée de catalogue, prompt 03).
4. **Débris ramenés sur la piste** : inclus (prompt 08, prompt 09). Le chantier gomme-piste est un prérequis bloquant.

## Notes de parallélisation (reprises de l'ancienne orchestration)

- prompt 01 est seul dans sa vague, car il change un enum utilisé par la télémétrie, l'audio et la session. Il doit compiler tout le dépôt.
- Les prompts d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne entre deux vagues. prompt 02 et prompt 03 touchent tous deux `ComputeTireForces`. prompt 02 écrit dans un nouveau fichier `VehicleSimulator.Soil.cs`, prompt 03 dans `VehicleSimulator.TireContamination.cs`, et chacun ne modifie `VehicleSimulator.Tires.cs` qu'à un point d'appel. Un conflit sur ces points d'appel se résout en gardant les deux.
- Un agent qui échoue deux fois sur le même point s'arrête et rend compte. L'orchestrateur relance alors le prompt avec sonnet si c'était un prompt haiku.
