# Prompt 07 — Échantillons de choc de carrosserie

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-echantillons.md](contrat-echantillons.md).

- Objectif : couche d'échantillons des chocs de carrosserie, tolérante à l'absence de fichiers (l'utilisateur les dépose après coup dans `content/audio/impacts/`).
- Fichiers de départ : `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` (ctor ~l.60-146 : groupe enfant du master comme « RacingGame Core » ~l.134 ; `Play` ; `Dispose`) ; `src/RacingGame.Host/GameHost.Compose.cs` (~l.80, création du backend : y passer le dossier `content/audio/impacts` tiré de la racine de contenu de l'hôte) ; `src/RacingGame.Audio/ImpactSynth.cs` (gain × 0,5 quand un échantillon joue).
- Créer `src/RacingGame.Audio/ImpactSampleBank.cs` (manifeste, sélection pure `Select`, tourniquet) et `content/audio/impacts/impacts.json` (liste visée du contrat, noms de fichiers prévus) + `content/audio/impacts/README.md` (format exigé, liste à fournir, colonne source et licence vide).
- Vérifier que `content/audio` n'a pas besoin de jonction client (`tools/content/link-content.ps1`) : l'audio est lu par l'hôte seul.
- Scénarios : `Run("échantillons de choc : manifeste, paliers, variantes, fichiers absents", …)` (`ImpactSampleScenarios.cs`) : Strength 0,2 / 0,5 / 0,9 → light / medium / heavy ; palier absent → le plus proche ; tourniquet sans répétition consécutive sur 50 tirages ; Building → concrete ; manifeste absent → banque vide sans exception ; fichier listé mais absent → ignoré, un message ; `body` seulement à medium et heavy.
- Itération : `RG_ONLY=échantillons de choc|branchement des chocs`.
- Critère de sortie : scénarios verts ; Acquis : nombre de fichiers présents (0 attendu) et chemin du README à remplir par l'utilisateur.
