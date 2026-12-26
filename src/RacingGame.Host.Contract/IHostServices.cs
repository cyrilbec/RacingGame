using System.Numerics;

namespace RacingGame.Host;

/// <summary>Lit l'état d'une touche physique (code du moteur) ; appelée par l'hôte quand le clavier ne remonte que des appuis.</summary>
public delegate bool HostKeyState(int physicalKeycode);

/// <summary>Reçoit les messages de journal de l'hôte.</summary>
public delegate void HostLogSink(HostLogLevel level, string message);

/// <summary>Géométrie des essuie-glaces relevée sur le modèle ; nulle si le modèle n'est pas encore chargé.</summary>
public delegate WiperGeometry? HostWiperGeometrySource();


/// <summary>Rappels du client vers l'hôte, fixés une fois à la création de la partie (hors du contrat de cadence : jamais par image sauf <see cref="IsKeyDown"/>).</summary>
public readonly record struct HostCallbacks(HostKeyState? IsKeyDown = null, HostLogSink? Log = null,
    HostWiperGeometrySource? WiperGeometry = null);

/// <summary>Fabrique de l'hôte : le client ne construit aucun type de l'hôte, il reçoit une fabrique (racine de composition).</summary>
public interface IHostFactory
{
    [NativeExport("rg_host_create")]
    IHostServices Open(in HostLaunch launch);
    /// <summary>Démarrage sans partie : disponible avant <see cref="Open"/>.</summary>
    [NativeExport("rg_session_resolve")]
    IHostStartup Startup { get; }
    /// <summary>Descriptions statiques et diagnostics, sans partie.</summary>
    [NativeExport("rg_content_describe_stage")]
    IHostDescriptions Descriptions { get; }
}

/// <summary>Démarrage d'un client, sans partie : racine du contenu et requête de la partie à lancer.</summary>
public interface IHostStartup
{
    /// <summary>Dossier de contenu : <paramref name="explicitRoot"/>, sinon la variable d'environnement, sinon le contenu livré ou celui du dépôt ; null si introuvable.</summary>
    [NativeExport("rg_session_resolve")]
    string? ResolveContentRoot(string? explicitRoot);
    /// <summary>
    /// Requête de session du démarrage sans menu : le rejeu de <c>--replay &lt;fichier&gt;</c> dans <paramref name="userArguments"/>, sinon la requête de
    /// <c>--session &lt;chemin&gt;</c>, sinon la dernière partie du dossier utilisateur, sinon celle des options par défaut. Un rejeu est vérifié ici :
    /// véhicule et spéciale de son en-tête, départ en pause et message du verdict. Dossier utilisateur nul = celui du moteur.
    /// </summary>
    /// <exception cref="InvalidDataException">Requête ou rejeu illisible ou refusé.</exception>
    [NativeExport("rg_session_resolve")]
    SessionStart LoadSessionRequest(string contentRoot, string? userDataDirectory, HostEngine engine, IReadOnlyList<string> userArguments);
}

/// <summary>Description statique d'une spéciale ou d'un véhicule lue sans partie, et empreinte du solveur (exports de description, outils).</summary>
public interface IHostDescriptions
{
    /// <exception cref="InvalidDataException">Contenu illisible.</exception>
    [NativeExport("rg_content_describe_stage")]
    StageSceneInfo Stage(string contentRoot, string stageId);
    /// <exception cref="InvalidDataException">Contenu illisible.</exception>
    [NativeExport("rg_content_describe_vehicle")]
    VehicleSceneInfo Vehicle(string contentRoot, string vehicleId);
    /// <summary>
    /// Aspect seul de la spéciale si <paramref name="lookJson"/> remplaçait <c>materials_look.json</c> (rien n'est écrit) : réglages d'image, vocabulaire,
    /// rôles, valeurs, familles et passages ; les autres champs restent vides. Assez court pour suivre un curseur de réglage.
    /// </summary>
    /// <exception cref="InvalidDataException">Texte illisible, d'une autre version ou hors vocabulaire.</exception>
    [NativeExport("rg_content_describe_stage")]
    StageSceneInfo StageLookPreview(string contentRoot, string stageId, string lookJson);
    /// <summary>Ciel de la spéciale à une date (<c>DateOnly.DayNumber</c>) et une heure locale (minutes) ; mode 0 sans site.</summary>
    [NativeExport("rg_host_tick")]
    SkyView SkyPreview(string contentRoot, string stageId, int dayNumber, float localMinutes);
    /// <summary>Aspect de la météo pour une couverture nuageuse et une pluie de 0 à 1, sans lissage.</summary>
    [NativeExport("rg_host_tick")]
    WeatherLookView WeatherPreview(float cloudCover01, float rain01);
    /// <summary>Nom de la famille de matériaux (minuscules, sans accent) ; ce que lit <c>materials_look.json</c>.</summary>
    [NativeExport("rg_content_describe_stage")]
    string FamilyName(int family);
    /// <summary>Empreinte du solveur : session sans adversaire ni audio avancée de <paramref name="steps"/> pas sous un pilote scripté.</summary>
    [NativeExport("rg_diag_solver_hash")]
    ulong SolverHash(string contentRoot, string vehicleId, string stageId, int steps);
}

/// <summary>Services de l'hôte ouverts pour un processus : parties et réglages de rendu.</summary>
public interface IHostServices : IDisposable
{
    /// <summary>Crée et compose une partie.</summary>
    [NativeExport("rg_host_create")]
    IGameSession CreateSession(in SessionStart start, in HostCallbacks callbacks);
    /// <summary>Réglages de rendu du dossier utilisateur du lancement.</summary>
    [NativeExport("rg_host_create")]
    IHostRenderSettings Render { get; }
}
