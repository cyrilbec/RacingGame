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
    [NativeExport("rg_host_tick")]
    void Tick(double realDeltaSeconds, ref FrameView view);
    /// <summary>Démarre la boucle temps réel (après la composition et la pose des ancrages du modèle).</summary>
    [NativeExport("rg_host_start")]
    void Start();

    [NativeExport("rg_host_create")]
    IHostBuffers Buffers { get; }
    [NativeExport("rg_host_create")]
    IHostEvents Events { get; }
    [NativeExport("rg_host_create")]
    IHostCommands Commands { get; }
    /// <summary>Réglages de rendu du dossier utilisateur.</summary>
    [NativeExport("rg_host_create")]
    IHostRenderSettings Render { get; }
    /// <summary>Description statique de la partie ; valable après la composition.</summary>
    [NativeExport("rg_host_session_info")]
    SessionInfo Info { get; }
    [NativeExport("rg_host_session_info")]
    string VehicleId { get; }
    [NativeExport("rg_host_tick")]
    HostPauseState PauseState { get; }
    [NativeExport("rg_host_tick")]
    float ResumeCountdown { get; }

    [NativeExport("rg_host_set_focused")]
    void SetFocused(bool focused);
    [NativeExport("rg_host_notify_key")]
    void NotifyKeyPress(int physicalKeyCode, long timestamp);
    [NativeExport("rg_host_notify_pointer")]
    void NotifyPointer(HostPointerEvent kind, float x, float y);
    /// <summary>Lecture des commandes : appelée une fois par image par le client avant <see cref="Tick"/>.</summary>
    [NativeExport("rg_host_tick")]
    void UpdateControls(double deltaSeconds);
    [NativeExport("rg_host_destroy")]
    void FlushControls();
    /// <summary>Vérification : applique une action de cockpit par son nom ; rend le refus, vide si appliquée.</summary>
    [NativeExport("rg_host_adjust_cockpit")]
    string AdjustCockpitNamed(string action);
    /// <summary>Vérification : applique une action de siège par son nom.</summary>
    [NativeExport("rg_host_adjust_seat")]
    void AdjustSeatNamed(string action);
    /// <summary>Vérification : copie le profil de commandes actif sous un autre nom ; rend le message d'erreur ou null.</summary>
    [NativeExport("rg_host_duplicate_profile")]
    string? DuplicateActiveProfileNamed(string name);

    // Périphériques simulés des vérifications (base, rim, pedals, handbrake, shifter) : <see cref="InvalidOperationException"/>
    // si la partie n'a pas été ouverte avec <see cref="HostLaunch.SimulatedControls"/>.
    [NativeExport("rg_host_set_simulated_connected")]
    void SetSimulatedConnected(string fixture, bool connected);
    [NativeExport("rg_host_set_simulated_axis")]
    void SetSimulatedAxis(string fixture, int code, float value);
    [NativeExport("rg_host_set_simulated_button")]
    void SetSimulatedButton(string fixture, int code, bool down);

    // Vérification et chargement : appelés hors image.
    /// <summary>Intensité de pluie imposée de 0 à 1 ; négatif, la pluie suit la météo.</summary>
    [NativeExport("rg_host_set_rain_override")]
    void SetRainOverride(float intensity01);
    /// <summary>Déformation imposée d'un coup à une roue ; forme au repos si la roue n'est pas déformée.</summary>
    [NativeExport("rg_host_force_tire_shape")]
    TireShapeView ForceTireShape(int wheel, float radial, float lateral, float longitudinal, float inclinationRad);
    /// <summary>Peint la grille de gomme et rend la texture repliée ; nul sans état de gomme.</summary>
    [NativeExport("rg_host_paint_rubber_fixture")]
    RubberFixture? PaintRubberFixture(RubberByLateralOffset byLateralOffset);
    /// <summary>Publie l'eau à t = 0 et rend ses mesures et la texture repliée ; nul sans état d'eau.</summary>
    [NativeExport("rg_host_publish_water_fixture")]
    WaterFixture? PublishWaterFixture();
    /// <summary>Pilote et filet stabilisés depuis le repos sous une force spécifique du modèle (m/s²), à 120 Hz, sans toucher à la partie.</summary>
    [NativeExport("rg_host_settle_soft_parts")]
    SoftPartsView SettleSoftParts(Vector3 force, float seconds);
    /// <summary>Tableau de bord joué par l'hôte sur des signaux imposés ; tant qu'il est actif, <see cref="Tick"/> publie ce résultat dans <c>DashScreen</c>.</summary>
    [NativeExport("rg_host_rehearse_dashboard")]
    DashboardScreenView RehearseDashboard(in DashboardRehearsalCommand command);
    /// <summary>Essuie-glaces (et eau du pare-brise s'il est décrit) joués par l'hôte, état gardé entre appels.</summary>
    [NativeExport("rg_host_rehearse_wipers")]
    WiperRehearsalView RehearseWipers(in WiperRehearsalCommand command);
    /// <summary>Sommets bruts du pneu d'une roue (repère de la roue : axial vers la gauche, avant, bas ; m), mesurés par l'hôte.</summary>
    [NativeExport("rg_host_set_tire_points")]
    void SetTirePoints(int wheel, ReadOnlySpan<Vector3> pointsAfd, out TireGeometryView geometry);
    /// <summary>
    /// Placements d'herbe d'un pavé, indice <c>j * côté + i</c> ; rend le nombre de points écrits. Chargement et streaming, sans allocation.
    /// Le pavé (0, 0) est le motif commun des zones d'herbe générées par le shader (<see cref="GrassInfo.ZoneVariants"/>) : un seul appel suffit.
    /// </summary>
    [NativeExport("rg_host_grass_chunk")]
    int GrassChunk(int cellX, int cellZ, Span<GrassPointView> points);
    /// <summary>Écrit <c>min(looks.Length, ParticleKinds.Count)</c> apparences indexées par <see cref="ParticleLookView.Kind"/> ; rend le nombre écrit ; constant pendant une session.</summary>
    [NativeExport("rg_host_particle_looks")]
    int ParticleLooks(Span<ParticleLookView> looks);
}

/// <summary>Données variables d'une image, valables jusqu'au <see cref="IGameSession.Tick"/> suivant ; lecture seule, sans copie.</summary>
public interface IHostBuffers
{
    /// <summary>Dynamic trackside poses; valid until the next <see cref="IGameSession.Tick"/> and ordered by the session binding index.</summary>
    [NativeExport("rg_host_trackside_objects")]
    ReadOnlySpan<TracksideObjectView> TracksideObjects { get; }
    /// <summary>API 25 : table statique de liaison (rang, parent, famille, clip, liaisons), une entrée par SessionInfo.TracksideObjects.</summary>
    [NativeExport("rg_host_trackside_bindings")]
    ReadOnlySpan<TracksideBindingView> TracksideBindings { get; }
    [NativeExport("rg_host_skid_points")]
    ReadOnlySpan<SkidPointView> SkidPoints { get; }
    /// <summary>Oiseaux à dessiner à cette image (<see cref="FrameView.BirdCount"/>) ; vide si les oiseaux sont désactivés.</summary>
    [NativeExport("rg_host_birds")]
    ReadOnlySpan<BirdInstanceView> Birds { get; }
    /// <summary>Particules de la dernière image présentée, vide entre deux images sans émission ; ordre : voiture, roue, genre, puis tirage.</summary>
    [NativeExport("rg_host_particle_spawns")]
    ReadOnlySpan<ParticleSpawnView> ParticleSpawns { get; }
    /// <summary>Particules abandonnées faute de capacité à cette image.</summary>
    [NativeExport("rg_host_particle_spawns")]
    int ParticleSpawnsDropped { get; }
    [NativeExport("rg_host_copy_road_texture")]
    ReadOnlySpan<byte> RubberTexture { get; }
    [NativeExport("rg_host_copy_road_texture")]
    ReadOnlySpan<byte> WaterTexture { get; }
    [NativeExport("rg_host_copy_road_texture")]
    ReadOnlySpan<byte> GrassDamage { get; }
    [NativeExport("rg_host_copy_road_texture")]
    ReadOnlySpan<byte> SoilRuts { get; }
    [NativeExport("rg_host_copy_ffb_telemetry")]
    ReadOnlySpan<HostFfbPoint> FfbTelemetry { get; }
    [NativeExport("rg_host_copy_ffb_telemetry")]
    int FfbTelemetryCount { get; }
    /// <summary>Texte de refus de changement de rapport ; même référence tant que le texte ne change pas.</summary>
    [NativeExport("rg_host_tick")]
    string? GearDiagnostic { get; }
    /// <summary>Libellé d'un <see cref="HostFfbPoint.Status"/>.</summary>
    [NativeExport("rg_host_session_info")]
    string DescribeFfbStatus(byte status);
    /// <summary>Distance au bitume et aux vibreurs (R8, <see cref="SceneConstants.VergeTexels"/>², 5 m sur 255), valable depuis <see cref="VergeRevision"/> ; vide sans carte.</summary>
    [NativeExport("rg_host_copy_road_texture")]
    ReadOnlySpan<byte> VergeMap { get; }
    /// <summary>Origine de la fenêtre des bas-côtés dans le plan du sol du moteur (m).</summary>
    [NativeExport("rg_host_copy_road_texture")]
    Vector2 VergeOriginMeters { get; }
    /// <summary>Révision de la carte des bas-côtés ; 0 sans carte.</summary>
    [NativeExport("rg_host_copy_road_texture")]
    uint VergeRevision { get; }
    /// <summary>Billes et débris posés par l'hôte (en-tête, pavés, transformations ; <c>rg_host_copy_road_texture</c> kind 6), valables depuis <c>FrameView.Scatter.Revision</c> ; vide sans révision.</summary>
    [NativeExport("rg_host_copy_road_texture")]
    ReadOnlySpan<byte> ScatterBlob { get; }
    /// <summary>Eau du pare-brise ; nul tant que le client n'a pas décrit sa vitre.</summary>
    [NativeExport("rg_host_windscreen_water")]
    IWindscreenBuffer? Windscreen { get; }
}

/// <summary>Eau du pare-brise publiée par l'hôte, lue par le client.</summary>
public interface IWindscreenBuffer
{
    [NativeExport("rg_host_windscreen_water")]
    int FilmCellsX { get; }
    [NativeExport("rg_host_windscreen_water")]
    int FilmCellsY { get; }
    /// <summary>La vitre porte de l'eau : sinon rien à dessiner.</summary>
    [NativeExport("rg_host_windscreen_water")]
    bool Wet { get; }
    [NativeExport("rg_host_windscreen_water")]
    ReadOnlySpan<WindscreenDropView> Drops { get; }
    /// <summary>Épaisseur du film (µm), première rangée en haut de la vitre.</summary>
    [NativeExport("rg_host_windscreen_water")]
    ReadOnlySpan<float> FilmMicrometers { get; }
    /// <summary>Couverture d'eau moyenne des secteurs balayés (balais x secteurs), 0 à 1 ; 0 sans balai.</summary>
    [NativeExport("rg_host_windscreen_water")]
    float SweptCoverage { get; }
    /// <summary>Couverture d'eau de la vitre hors balayage, 0 à 1.</summary>
    [NativeExport("rg_host_windscreen_water")]
    float UnsweptCoverage { get; }
    /// <summary>Volume d'eau du film (m³).</summary>
    [NativeExport("rg_host_windscreen_water")]
    float FilmVolumeM3 { get; }
}

/// <summary>File des événements de l'hôte vers le client.</summary>
public interface IHostEvents
{
    /// <summary>Lit le plus ancien événement ; faux si la file est vide.</summary>
    [NativeExport("rg_host_next_event")]
    bool TryDequeueEvent(out HostEvent e);
}

/// <summary>Entrées ponctuelles du client : actions, caméra, rejeu, fenêtre.</summary>
public interface IHostCommands
{
    [NativeExport("rg_host_send_action")]
    void Send(HostAction action);
    [NativeExport("rg_host_set_focused")]
    void SetFocused(bool focused);
    [NativeExport("rg_host_notify_key")]
    void NotifyKey(int physicalKeyCode, long timestamp);
    [NativeExport("rg_host_free_camera_dragging")]
    bool FreeCameraDragging { get; }
    [NativeExport("rg_host_set_free_camera")]
    void SetFreeCamera(in FreeCameraCommand command);
    [NativeExport("rg_host_set_viewer")]
    void SetViewer(in ViewerCommand command);
    [NativeExport("rg_host_set_anchors")]
    void SetAnchors(in AnchorsCommand command);
    [NativeExport("rg_host_set_keychain_contacts")]
    void SetKeychainContacts(in KeychainContactsCommand command);
    [NativeExport("rg_host_set_body_bounds")]
    void SetBodyBounds(Vector3 minMeters, Vector3 maxMeters);
    [NativeExport("rg_host_set_windscreen")]
    void SetWindscreen(WindscreenFrame frame);
    [NativeExport("rg_host_replay_command")]
    void Replay(in ReplayCommand command);
    [NativeExport("rg_host_tick")]
    CameraView CameraState { get; }
    [NativeExport("rg_host_present_free")]
    CameraView PresentFree(Vector3 carPosition, Quaternion carRotation, double delta);
    [NativeExport("rg_host_ground_height")]
    float GroundHeight(Vector3 position);
}
