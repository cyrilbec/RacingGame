# Prompt 04 — Temps virtuel : hôte natif, liaison, contrôles

Modèle : Sonnet, thinking medium (API native et service de contrôles, points d'injection de production)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-temps-virtuel.md](contrat-temps-virtuel.md), [contrat-audit.md](contrat-audit.md), [contrat-lanceur.md](contrat-lanceur.md).

- Objectif : les fichiers de la section « Prompt 04 » de `contrat-audit.md` n'attendent plus de durée réelle et n'écrivent plus dans un dossier partagé entre processus (deux contrôles lancés en même temps ne se gênent pas).
- Fichiers de départ : ceux de la section (lignes données) ; production à rendre injectable : `src/RacingGame.Host/ControlsService.cs` l. ~452 et ~483 (horodatage des appuis, fenêtre `_ignorePressesBefore`), `src/RacingGame.Host.Native/NativeHost.cs` l. ~87 (`NotifyKey`). Injection seulement (propriété `internal` d'horloge, défaut réel) ; l'API native exportée ne change pas.
- `ControlsHostScenarios` l. ~283 (`Sleep(900)`) : la durée attendue est une fenêtre du service ; la franchir en avançant l'horloge injectée, même valeur.
- Dossiers : tout dossier de scénario sous `Path.GetTempPath()` porte un GUID et est supprimé en fin de contrôle (`try/finally`), y compris le catalogue `rg-native2-catalog` et celui de `NativeHostScenarios.cs` l. ~192.
- Scénarios d'itération : `RG_ONLY="natif|liaison|contrôles :"` (vérifier par `RG_LIST=1`) ; puis 3 passes `RG_RESULTS` distincts dont une `RG_ORDER=shuffle` et une sous charge (un `powershell -NoProfile -Command "while(1){}"` par processeur logique) : empreintes identiques.
- Critère de sortie : contrôles verts, empreintes stables, plus aucun `Thread.Sleep` décisif ni dossier temporaire fixe dans ces fichiers.
