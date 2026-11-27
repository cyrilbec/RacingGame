# Chantier « FFB en physique pure » — plan par prompts

Orchestrateur : Sonnet, thinking medium

Objectif : un retour de force dans l'esprit de rFactor 2. Le couple envoyé à la base est l'effort de direction calculé par le moteur physique, sans aucun effet inventé. Les curseurs de l'interface ne font qu'**amplifier ou atténuer des grandeurs calculées par la physique**. Le principe devient une spécification du projet (Prompt 01), vérifiée en continu par un scénario de garde (Prompts 01 et 08).

Reprend la partie restante du [Prompt 05 du plan 06](06-pneu-physique.md) (FFB en physique pure, `peakSlipAngleLoadExponent`, activation de S3 et S4 sur la Porsche) ; le Prompt 08 de ce plan la clôt.

**Ordre d'exécution** : 01, 02, 03, 04, 05, **09**, 06, 07, 08. Le Prompt 09 a été ajouté après coup ; il est placé dans le fichier à son rang d'exécution.

Suite : cinématique de suspension, [plan 08](../08-cinematique-suspension/index.md), après la fin de ce plan.

## Faits établis (2026-11-27)

- Le couple de colonne physique existe déjà : `Σ moment de pivot × WheelPerColumn` ([`VehicleSimulator.SteeringCues.cs`](../../../src/RacingGame.Physics/VehicleSimulator.SteeringCues.cs), `pure`), avec `NormalForcePivotMomentNm` et `LongitudinalForcePivotMomentNm` par roue avant.
- Les composantes « Alignement » (`pure − roadBase`) et « Route » (`roadBase`) forment une **partition** du couple physique (somme exacte). Le reste est ajouté par-dessus.
- Mesures déjà faites (scénarios `FfbPhysicalScenarios`, `FfbDirectDriveScenarios`) :
  - au pic d'effort latéral avant (7,0° de dérive), le couple physique seul vaut 88 % de son maximum (pic de Mz à 3,7°) ; avec la composante synthétique, 38 % ;
  - décrochage arrière : 19,5 N·m de rappel physique 300 ms après +1° de dérive arrière ;
  - ABS : la voie physique donne environ 0,12 N·m RMS au volant (après ×0,19) sur sec au niveau 8 ;
  - volant lâché à 150 et 240 km/h : oscillation entretenue sans l'avance de la bande basse, même avec 1,4 N·m·s/rad d'amortissement (inertie du modèle de scénario : 0,035 kg·m²).
- `peakSlipAngleLoadExponent` à 0,3 fait échouer trois scénarios FFB : la roue avant intérieure atteint 98,5 % d'utilisation avant l'extérieure.
- Carcasse (S4 : `carcassLateralDampingRatio`, `longitudinalRelaxationLengthMeters`) et carrossage (S3 : `camberThrustPerRad`, `camberGrip*`, `camberLoadShiftPerRad`, `staticCamberRadians`) sont codés mais à 0 sur la Porsche ; son bloc `steering.front` n'a ni carrossage ni pente de débattement (`casterRadians` 0,165, `kingpinInclinationRadians` 0,14, `scrubRadiusMeters` 0,012, `ackermannFraction` 0,42).

## Définition : ce qui est de la triche

**Autorisé** (ne crée aucun signal) :

1. Le couple de colonne issu des efforts du pneu au contact et de la géométrie de direction (forces, Mz, chasse, déport, Ackermann, rapport).
2. La **mécanique de direction du véhicule**, en unités physiques et propre à chaque voiture : inertie ramenée au volant (roues autour du pivot, crémaillère, colonne), frottement de crémaillère, amortissement de l'assistance, butée de crémaillère. Valeurs sourcées ou marquées « estimation » dans `SPECIFICATIONS.md`.
3. Une décomposition du couple physique en composantes dont **la somme est exactement le couple physique**, par source d'effort ou par bande de fréquence (filtres complémentaires).
4. Des gains **linéaires** de l'utilisateur sur ces composantes ; à 1 partout, la consigne vaut exactement `NominalGain × couple physique`.
   *Écart implémenté (Prompt 07, validé au Prompt 08)* : la consigne vaut `NominalGain × T + SteeringSystemGain × SteeringSystemNm`, la mécanique de direction étant hors du poids ; avec le poids 0,19 l'amortissement de 0,7 N·m·s/rad serait divisé et le volant lâché diverge à 250 km/h.
5. La décimation (moyenne des sous-pas) et un lissage passe-bas facultatif réglé par l'utilisateur (0 par défaut).
6. Les sécurités : plafond de sortie, coupure d'un échantillon périmé, rampe de la force globale, neutralisation à la perte de focus, au reset ou à l'arrêt.

**Interdit** :

- un couple dérivé d'un **indicateur d'état** (utilisation d'adhérence, seuil de glissement, activité de l'ABS ou de l'antipatinage, dérive arrière lissée) au lieu d'un effort ;
- un **oscillateur** (sinus, impulsion) ;
- une **anticipation** (avance de phase, extrapolation) ;
- un amortissement, une inertie ou un frottement qui dépend d'un indicateur d'état ou de la vitesse du véhicule sans mécanisme physique identifié ;
- un gain fixé dans le manifeste sur une **partie** du signal physique (par exemple `roadFlatSpotGain` = 56) : seul l'utilisateur règle les proportions, par les curseurs ;
- toute porte (seuil de vitesse, zone morte) qui modifie la **somme** des composantes.

### Inventaire à retirer

| Élément actuel | Fichier | Catégorie | Remplacement |
| --- | --- | --- | --- |
| Saturation de l'avant (`FrontSaturation*`, part 0,6) | `VehicleSimulator.SteeringCues.cs` | indicateur d'état | chute de la chasse pneumatique (Prompt 04) |
| Décrochage de l'arrière (`RearSlip*`, 30 N·m) | idem | indicateur d'état | déjà physique (19,5 N·m mesurés) |
| Vibration de glissement longitudinal et d'antipatinage (`LongitudinalVibration*`, 32 Hz) | idem | oscillateur | moment des efforts longitudinaux (Prompt 05) |
| Impulsions ABS (`AbsPulse*`, `AbsGain`) | `VehicleSimulator.SteeringCues.cs`, processeur | oscillateur | idem |
| Gain du plat de pneu (`roadFlatSpotGain` = 56) | manifeste Porsche, `SteeringCues` | gain partiel du manifeste | signal physique seul, amplifiable par curseur |
| Avance de la bande basse (`LowBandLeadSeconds`) | `ForceFeedbackProcessor.cs` | anticipation | mécanique de direction (Prompt 03) |
| Amortissement selon la vitesse (`Damping*SpeedNmsPerRad`, `DampingBlendSpeedMps`) | processeur | sans mécanisme identifié | amortissement de la mécanique de direction ; torsion statique du pneu déjà en physique |
| Relâche de l'amortissement au décrochage (`RearSlipDampingRelease`) | processeur | indicateur d'état | aucun |
| Inertie et frottement du processeur (`InertiaKgM2`, `FrictionNm`) | processeur | non attachés au véhicule | mécanique de direction du véhicule |

## Contrats figés

### Composantes publiées (`SteeringTorqueSample`, `ForceFeedbackOutput`)

Partition exacte du couple de colonne physique `T` (N·m au volant, positif à gauche) :

| Composante | Définition |
| --- | --- |
| `LateralNm` | `T − VerticalNm − LongitudinalNm` : efforts latéraux et Mz (poids, transfert de charge, allègement à la limite, rappel au décrochage) |
| `VerticalNm` | `Σ NormalForcePivotMomentNm × WheelPerColumn` : charge, relief, vibreurs, plat de pneu |
| `LongitudinalNm` | `Σ LongitudinalForcePivotMomentNm × WheelPerColumn` : freinage, motricité, blocage, ABS, antipatinage |

`LateralNm + VerticalNm + LongitudinalNm = T` au bit près à 1e-4 N·m. Les champs `FrontSaturation*`, `RearSlip*`, `LongitudinalSlip*`, `Abs*` disparaissent du contrat (Prompt 06). Les indicateurs utiles à la télémétrie (F7) restent publiés ailleurs, jamais lus par le processeur.

### Mécanique de direction (`physics.steering.system`, `SteeringSystemSpecs`)

| Clé | Rôle | Unité | Défaut |
| --- | --- | --- | --- |
| `inertiaKgM2` | Inertie ramenée au volant (roues autour du pivot ÷ rapport², crémaillère, colonne), **moins** l'inertie de la jante de la base | kg·m² | 0 |
| `frictionNm` | Frottement de Coulomb de la crémaillère et de la colonne, au volant | N·m | 0 |
| `dampingNmsPerRad` | Amortissement visqueux (assistance, crémaillère) | N·m·s/rad | 0 |
| `rackStopRampRadians`, `rackStopDampingNmsPerRad` | Butée de crémaillère (reprend la butée logicielle actuelle) | rad, N·m·s/rad | 0,06, 2 |

0 partout = aucune mécanique, couple de colonne seul. Calcul dans le processeur (il dispose de l'angle de la base à la cadence d'envoi), paramètres transmis par la session au chargement du véhicule. Le couple de la mécanique est une composante à part, `SteeringSystemNm`.

### Curseurs F8 (profil de commandes)

| Curseur | Effet | Plage | Défaut |
| --- | --- | --- | --- |
| Force globale | Rampe et échelle de sortie (existant) | 0–100 % | inchangé |
| Poids de la direction (`NominalGain`) | Échelle commune de toutes les composantes | 0–1 | 0,19 |
| Efforts latéraux | Gain de `LateralNm` | 0–2 | 1 |
| Charge et route | Gain de `VerticalNm` | 0–3 | 1 |
| Freinage et motricité | Gain de `LongitudinalNm` | 0–3 | 1 |
| Mécanique de direction | Gain de `SteeringSystemNm` | 0–2 | 1 |
| Détails (bande haute) | Gain de la partie de `T` au-dessus de la fréquence de coupure (filtres complémentaires) | 0–3 | 1 |
| Lissage | Passe-bas facultatif de la sortie | 0 (aucun) – 100 Hz | 0 |

Curseurs supprimés : Saturation de l'avant, Décrochage de l'arrière, ABS, Inertie virtuelle, Frottement, Bande basse (remplacée par Efforts latéraux et Détails). Un profil antérieur est migré : gains supprimés oubliés, `Sign`, force globale et poids conservés, révision du profil incrémentée.

## Règles communes (à inclure dans chaque prompt)

- `AGENTS.md` et `CLAUDE.md` font foi. Branche `feature/ffb-physique-pure` depuis `main`, commits en fin de prompt avec chemins explicites.
- Lire seulement le prompt en cours, la définition de la triche et les contrats figés ci-dessus.
- Aucun ajout interdit par la définition, même temporaire, même à 0 par défaut. Un manque de ressenti se corrige par la physique (pneu, géométrie, mécanique de direction) ou se laisse à l'utilisateur (curseurs).
- Chaque retrait d'assertion ou changement de seuil est expliqué dans le compte rendu et dans la documentation du scénario.
- Itération : `$env:RG_ONLY="<fragment>"` + `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles` ; fin de prompt : `./tools/verify-quick.ps1 -HeadlessOnly`.
- Artefacts dans `artifacts/ffb-physique-pure/`, chiffres clés seulement.
- Documentation par sections ciblées dans le même prompt.
- Modèle et effort de raisonnement : indiqués en tête de chaque prompt, à régler avec `/model` avant de lancer le prompt. Haiku ne convient à aucun prompt entier (chaque prompt touche des scénarios ou de la physique) ; Opus seulement si deux tentatives Sonnet en effort `high` échouent sur le même point, et seulement pour ce point.

## Prompt 01 — Spécification et garde anti-triche — Fait

Modèle : Sonnet, thinking medium (rédaction et scénario de mesure sans changement de comportement).

- Écrire la spécification : section « Principe : physique pure » en tête de [force-feedback.md](../../force-feedback.md) (définition autorisé / interdit ci-dessus, curseurs = gains linéaires sur des grandeurs physiques) ; règle d'une ligne dans `AGENTS.md` (section Modifications) renvoyant à cette section ; titre « Direction et retour de force » dans la fiche à copier de `src/RacingGame.Client/vehicles/README.md` et dans le `SPECIFICATIONS.md` de la Porsche (contenu : géométrie, mécanique de direction, sources ou « estimation »).
- Scénario `FfbPurityScenarios`, **mode rapport** : sur une trace Porsche reproductible (virage lent, sous-virage, décrochage, freinage ABS, vibreurs, blocage), mesurer l'écart entre la consigne et `NominalGain × couple physique` (RMS, crête) et la part de chaque élément de l'inventaire. Il devient assertif au Prompt 08 (écart < 1e-3 N·m à gains 1 et lissage 0).
- Résultat attendu : aucun changement de comportement.

## Prompt 02 — Référence « physique seule » — Fait

Modèle : Sonnet, thinking low (mesures et tableau, aucun code de production).

- Mesurer, sur les manœuvres des scénarios FFB existants, la version actuelle contre la physique seule (parts physiques à 1, vibration, ABS et avance à 0, amortissement du processeur à 0) : allègement avant, rappel au décrochage, blocage, ABS, vibreurs, plat de pneu, volant lâché à 50 / 150 / 243 km/h.
- Tableau des écarts dans [force-feedback.md](../../force-feedback.md) ; il fixe les cibles des Prompts 03 à 05.
- Essais Moza R12 V2 (par l'utilisateur, avec le manifeste modifié localement) : ressenti de la physique seule, à noter dans le plan.
- Essais Moza R12 V2 : à faire par l'utilisateur.
- Tableau livré dans [force-feedback.md](../../force-feedback.md#référence-physique-seule) ; scénario `PhysicsOnlyReferenceReport` (mode rapport).

## Prompt 03 — Mécanique de direction physique — Fait

Modèle : Sonnet, thinking high (nouveau contrat et stabilité du volant lâché sans avance).

- `SteeringSystemSpecs` et `physics.steering.system` (contrat ci-dessus), lecture par le chargeur et le schéma, transmission au processeur, composante `SteeringSystemNm`.
- Valeurs Porsche : inertie à partir de l'inertie des roues autour du pivot et du rapport, frottement et amortissement d'une crémaillère à assistance hydraulique GT3 ; sources ou estimations dans `SPECIFICATIONS.md`.
- Cible : volant lâché stable à 50 / 150 / 243 km/h **avec l'avance à 0** (seuils actuels du scénario). Si la mécanique seule ne suffit pas, chercher la cause dans la physique (relaxation, retard de publication, inertie de la jante) et la documenter ; ne pas réintroduire d'avance.

## Prompt 04 — Allègement avant par la physique — Fait

Modèle : Sonnet, thinking high (modèle de pneu et seuils tirés d'une courbe Mz(α)).

- Reprend le reste du Prompt 05 du plan 06 : chute de la chasse pneumatique à l'approche de la limite, `peakSlipAngleLoadExponent` à 0,3, saturation de l'axe (deux roues) plutôt que de la première roue, écart 400 / 4 000 Hz.
- Cible : courbe Mz(α) d'un slick de course tirée de sources publiques (à citer) ; le scénario A/B de `FfbPhysicalScenarios` passe sur le couple physique seul avec un seuil tiré de cette courbe.
- Le rappel au décrochage arrière reste physique (contrôle seulement).

## Prompt 05 — Efforts longitudinaux et route par la physique — Fait

Modèle : Sonnet, thinking medium (vérification d'abord ; passer à `high` seulement si une cause physique est à corriger).

- Vérifier que blocage, patinage, ABS et antipatinage passent par `LongitudinalNm` (déport au sol, relaxation longitudinale, modulation de pression de l'ABS) et le plat de pneu par `VerticalNm`, sans gain du manifeste.
- Si un signal est trop faible, chercher la cause physique (déport, raideur, dynamique du modulateur) et la corriger ; sinon documenter qu'il se règle par les curseurs « Freinage et motricité » et « Charge et route ».
- Scénarios : blocage et ABS ressentis (contenu fréquentiel du couple physique), cohérence 400 / 4 000 Hz.

## Prompt 09 — Carcasse et carrossage actifs sur la Porsche — Fait

Modèle : Sonnet, thinking medium (paramètres de manifeste et mesures ; les mécanismes existent déjà).

S'exécute après le Prompt 05 et avant le Prompt 06 : les composantes synthétiques sont encore là pour comparer.

- Activer sur la Porsche, par essieu : carcasse latérale en ressort-amortisseur (`carcassLateralDampingRatio`), relaxation longitudinale (`longitudinalRelaxationLengthMeters`), carrossage statique et pente de débattement à l'avant (`steering.front.camberRadians`, `camberGainRadiansPerMeter`), `staticCamberRadians` à l'arrière, poussée, optimum de μ et déport de charge de carrossage. Valeurs GT3 sourcées ou marquées « estimation » dans `SPECIFICATIONS.md` (section « Masses non suspendues et pneus »).
- Mesurer l'effet sur le couple physique : retard et forme de la montée de Mz à l'entrée en virage, allègement avant, rappel au décrochage, blocage ; comparer aux chiffres du Prompt 02.
- Gardes : `TireTargetSheetScenarios` (g latéral, freinage, Imola), scénarios FFB, cohérence 400 / 4 000 Hz, volant lâché. Une garde de la fiche cible ne bouge que volontairement, avec la fiche et une explication.
- Essais Moza R12 V2 : entrée en virage, transitions gauche-droite, freinage en appui.

## Prompt 06 — Retrait des composantes synthétiques — Fait

Modèle : Sonnet, thinking medium (retrait étendu mais guidé par l'inventaire ; le soin porte sur les assertions remplacées).

- Retirer tout l'inventaire du code, des contrats, des manifestes et du schéma. Une clé supprimée dans un manifeste est refusée par le chargeur avec un message qui renvoie à la spécification.
- Publier `LateralNm`, `VerticalNm`, `LongitudinalNm` (contrat ci-dessus).
- Scénarios : remplacer les assertions portant sur les composantes supprimées par leur équivalent physique (Prompts 03 à 05) ; lister chaque assertion retirée ou modifiée et pourquoi.

## Prompt 07 — Curseurs et profils — Fait

Modèle : Sonnet, thinking medium (processeur, interface et migration de profils selon les contrats figés).

- Processeur : gains des contrats, filtres complémentaires pour « Détails », lissage facultatif ; à gains 1, sortie = `NominalGain × T + SteeringSystemNm` (mécanique hors poids, voir l'écart des contrats figés).
- Panneau F8 et graphe F7 : nouveaux curseurs et composantes, libellés indiquant la grandeur physique amplifiée.
- Migration des profils (révision), `ControlsScenarios`, `FfbProcessingScenarios`, script `tools/verify_*.gd` du panneau.
- `controls.md` : section Retour de force.

## Prompt 08 — Garde assertive, spécifications et validation — Fait

Modèle : Sonnet, thinking low (assertions sur un scénario existant, documentation, validation et archivage) ; `medium` si la garde révèle un écart à corriger.

- `FfbPurityScenarios` assertif : consigne = `NominalGain × T + SteeringSystemNm` à gains 1 ; somme des composantes = `T` ; consigne nulle volant immobile et couple physique nul ; chaque curseur linéaire.
- Spécifications : section « Direction et retour de force » de la Porsche remplie ; si la Mercedes est fusionnée, la sienne aussi (sinon, signaler au plan 04) ; [force-feedback.md](../../force-feedback.md), `src/RacingGame.Physics/README.md` (direction et retour de force), README du headless.
- `./tools/verify-quick.ps1` complet.
- Essais Moza R12 V2 à lister : sous-virage, contre-braquage, freinage ABS, vibreurs, volant lâché, réglage de chaque curseur.
- Passer le Prompt 05 du plan 06 à `Fait`, archiver les plans 06 et 07 avec `git mv`, corriger les liens.
