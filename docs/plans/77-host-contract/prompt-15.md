# Prompt 15 — Revue du diff de la branche

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : lire `git diff <branche de campagne>...HEAD` (hors fichiers de plan) et corriger ou signaler. Listes de contrôle :
  - Déplacements : aucun champ ajouté, retiré, réordonné ; `StructLayout`, `InlineArray`, `Pack` identiques ; `FrameView.CurrentVersion` et `RG_API_VERSION` inchangés ; empreintes (`fingerprints/solver.json`) non régénérées.
  - Pas du temps réel : `GameHost.Tick*`, `HostBuffers`, `FrameViewBuilder`, publieurs : aucune allocation, lambda, interface par élément ou LINQ ajoutés ; boucle de la session et ordre des appels inchangés.
  - Contrat : seules données et interfaces ; aucune méthode hors liste tolérée ; aucune dépendance cachée (`Type.GetType`, réflexion, `Assembly.Load` en dehors du chargeur du client et du harnais).
  - Clients : csproj du client Godot, du client factice et de l'adaptateur sans `Compile Include`, `Link`, `Reference`, `Import`, `InternalsVisibleTo` ; le chargeur du client ne cite aucun type de l'hôte.
  - Scénarios : aucune assertion retirée, aucun seuil élargi, rien ajouté à `RG_SKIP` ; seules modifications d'existants admises : `ExpectedReferences`, `Graph`, élargissement de « surface de l'hôte ».
  - Tables `ReadElsewhere` et `ZeroAllowed` vides ; aucune entrée sans `[plan NN-slug]`.
  - Natif : 31 exports, noms et signatures `rg_*` inchangés, `rg_host.h` et `rg_frame_view.h` identiques, DLL au même nom et chemin.
- Corriger les erreurs sûres ; une correction d'architecture est signalée, pas improvisée. Ne pas modifier de scénario pour le faire passer.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte|natif :|frameview|frontière|architecture`.
- Compte rendu : fichiers corrigés, constats non corrigés (avec la raison), nombre de points de la liste vérifiés. Commit des corrections, sans l'index.
