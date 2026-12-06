using System.Numerics;

namespace RacingGame.Host;

/// <summary>Valeurs de gomme, de billes et de débris à un décalage latéral de la piste (vérification de la texture de gomme).</summary>
public readonly record struct RubberSample(float Rubber, float Marbles, float Debris);

/// <summary>Profil latéral de la gomme peint par <see cref="IGameSession.PaintRubberFixture"/> : appelé une fois par cellule, hors image.</summary>
public delegate RubberSample RubberByLateralOffset(float offsetMeters);

/// <summary>
/// Une partie ouverte : le seul objet que le client appelle une fois par image (<see cref="Tick"/>). Le client lit la vue
/// <see cref="FrameView"/> qu'il possède, les tampons <see cref="Buffers"/> et la file <see cref="Events"/> ; il écrit par <see cref="Commands"/>.
/// </summary>
public interface IGameSession : IDisposable
{
    /// <summary>Un pas de présentation : remplit <paramref name="view"/> ; aucune allocation.</summary>
    void Tick(double realDeltaSeconds, ref FrameView view);
    /// <summary>Démarre la boucle temps réel (après la composition et la pose des ancrages du modèle).</summary>
    void Start();

    IHostBuffers Buffers { get; }
    IHostEvents Events { get; }
    IHostCommands Commands { get; }
    /// <summary>Réglages du véhicule chargé et magasins du dossier utilisateur.</summary>
    IHostSettings Settings { get; }
    /// <summary>Description statique de la partie ; valable après la composition.</summary>
    SessionInfo Info { get; }
    string VehicleId { get; }
    bool IsRunning { get; }
    bool StoppedCleanly { get; }
    HostPauseState PauseState { get; }
    float ResumeCountdown { get; }

    void SetFocused(bool focused);
    void NotifyKeyPress(int physicalKeyCode, long timestamp);
    void NotifyPointer(HostPointerEvent kind, float x, float y);
    /// <summary>Lecture des commandes : appelée une fois par image par le client avant <see cref="Tick"/>.</summary>
    void UpdateControls(double deltaSeconds);
    void FlushControls();
    string AdjustCockpitNamed(string action);
    void AdjustSeatNamed(string action);
    string? DuplicateActiveProfileNamed(string name);

    /// <summary>Périphériques simulés pour les scripts de vérification ; nul sinon.</summary>
    IHostSimulatedControls? SimulatedControls { get; }

    // Vérification et chargement : appelés hors image.
    void SetWeatherBase(in WeatherBaseCommand dry);
    void SetRainOverride(float intensity01);
    void SetTireGeometry(int wheel, float outer, float rim, float half);
    TireShapeView ForceTireShape(int wheel, float radial, float lateral, float longitudinal, float inclinationRad);
    RubberFixture? PaintRubberFixture(RubberByLateralOffset byLateralOffset);
    WaterFixture? PublishWaterFixture();
    /// <summary>Essuie-glaces joués hors boucle (vérification) pour la géométrie relevée sur le modèle ; nul sans essuie-glaces.</summary>
    IWiperRehearsal? CreateWiperRehearsal(WiperGeometry geometry);
}

/// <summary>Données variables d'une image, valables jusqu'au <see cref="IGameSession.Tick"/> suivant ; lecture seule, sans copie.</summary>
public interface IHostBuffers
{
    ReadOnlySpan<SkidPointView> SkidPoints { get; }
    ReadOnlySpan<byte> RubberTexture { get; }
    ReadOnlySpan<byte> WaterTexture { get; }
    ReadOnlySpan<byte> GrassDamage { get; }
    ReadOnlySpan<byte> SoilRuts { get; }
    ReadOnlySpan<HostFfbPoint> FfbTelemetry { get; }
    int FfbTelemetryCount { get; }
    /// <summary>État de la sortie du retour de force.</summary>
    string FfbStatus { get; }
    /// <summary>Texte de refus de changement de rapport ; même référence tant que le texte ne change pas.</summary>
    string? GearDiagnostic { get; }
    /// <summary>Libellé d'un <see cref="HostFfbPoint.Status"/>.</summary>
    string DescribeFfbStatus(byte status);
    /// <summary>Distance au bitume et aux vibreurs (R8, <see cref="SceneConstants.VergeTexels"/>², 5 m sur 255), valable depuis <see cref="VergeRevision"/> ; vide sans carte.</summary>
    ReadOnlySpan<byte> VergeMap { get; }
    /// <summary>Origine de la fenêtre des bas-côtés dans le plan du sol du moteur (m).</summary>
    Vector2 VergeOriginMeters { get; }
    /// <summary>Révision de la carte des bas-côtés ; 0 sans carte.</summary>
    uint VergeRevision { get; }
    /// <summary>Billes et débris posés par l'hôte (en-tête, pavés, transformations ; <c>rg_host_copy_road_texture</c> kind 6), valables depuis <c>FrameView.Scatter.Revision</c> ; vide sans révision.</summary>
    ReadOnlySpan<byte> ScatterBlob { get; }
    /// <summary>Eau du pare-brise ; nul tant que le client n'a pas décrit sa vitre.</summary>
    IWindscreenBuffer? Windscreen { get; }
}

/// <summary>Eau du pare-brise publiée par l'hôte, lue par le client.</summary>
public interface IWindscreenBuffer
{
    float WidthMeters { get; }
    float HeightMeters { get; }
    int FilmCellsX { get; }
    int FilmCellsY { get; }
    /// <summary>La vitre porte de l'eau : sinon rien à dessiner.</summary>
    bool Wet { get; }
    ReadOnlySpan<WindscreenDropView> Drops { get; }
    /// <summary>Épaisseur du film (µm), première rangée en haut de la vitre.</summary>
    ReadOnlySpan<float> FilmMicrometers { get; }
}

/// <summary>File des événements de l'hôte vers le client.</summary>
public interface IHostEvents
{
    /// <summary>Lit le plus ancien événement ; faux si la file est vide.</summary>
    bool TryDequeueEvent(out HostEvent e);
}

/// <summary>Entrées ponctuelles du client : actions, caméra, rejeu, fenêtre.</summary>
public interface IHostCommands
{
    void Send(HostAction action);
    void SetTelemetryVisible(bool visible);
    void SetFocused(bool focused);
    void NotifyKey(int physicalKeyCode, long timestamp);
    bool FreeCameraDragging { get; }
    void SetFreeCamera(in FreeCameraCommand command);
    void SetViewer(in ViewerCommand command);
    void SetAnchors(in AnchorsCommand command);
    void SetKeychainContacts(in KeychainContactsCommand command);
    void SetBodyBounds(Vector3 minMeters, Vector3 maxMeters);
    void SetWindscreen(WindscreenFrame frame);
    void Replay(in ReplayCommand command);
    void SetTimeScale(float scale);
    CameraView CameraState { get; }
    CameraView PresentFree(Vector3 carPosition, Quaternion carRotation, double delta);
    float GroundHeight(Vector3 position);
}

/// <summary>Périphériques simulés pilotables par une vérification (base, rim, pedals, handbrake, shifter).</summary>
public interface IHostSimulatedControls
{
    void SetConnected(string fixture, bool connected);
    void SetAxis(string fixture, int code, float value);
    void SetButton(string fixture, int code, bool down);
}
