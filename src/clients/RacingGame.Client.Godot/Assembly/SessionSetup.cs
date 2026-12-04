using Godot;
using RacingGame.Client.Godot.Gameplay;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>
/// Nœud sans interface pour les scripts : règle les options du catalogue, lance une partie ou un rejeu. Seul point du client qui lit
/// le catalogue (<see cref="HostUserData.Open"/>) ; il le libère au lancement, le jeu étant seul écrivain tant qu'il tourne.
/// </summary>
public partial class SessionSetup : Node
{
    private const string DrivingScenePath = "res://Main.tscn";

    private HostUserData? _data;

    /// <summary>Texte de la dernière erreur de démarrage ; vide si aucune.</summary>
    public string Status { get; private set; } = "";

    private HostUserData Data => _data ??= HostUserData.Open(GodotContentStore.Instance, 0);

    /// <summary>Règle une option par son identifiant : nombre, booléen ou identifiant de choix (texte).</summary>
    public void SetOption(string id, Variant value)
    {
        OptionValue option = value.VariantType switch
        {
            Variant.Type.Bool => OptionValue.Of(value.AsBool()),
            Variant.Type.String or Variant.Type.StringName => OptionValue.Of(value.AsString()),
            _ => OptionValue.Of(value.AsDouble())
        };
        OptionSetResult result = Data.Options.Set(id, option);
        if (result.Status is OptionSetStatus.Rejected or OptionSetStatus.ReadOnly)
            GD.PushWarning($"Option {id} refusée ({result.Status}).");
    }

    /// <summary>Valeur courante d'une option : texte pour un choix, booléen pour un interrupteur, nombre sinon ; nul si l'option est inconnue.</summary>
    public Variant GetOptionValue(string id)
    {
        OptionDescriptor? descriptor = Data.Options.Descriptors.FirstOrDefault(d => d.Id == id);
        if (descriptor is null) return default;
        OptionValue value = Data.Options.GetState(id).Value;
        return descriptor.Kind switch
        {
            OptionKind.Choice => value.Choice ?? "",
            OptionKind.Toggle => value.AsBool,
            _ => value.Number
        };
    }

    /// <summary>Lance la partie décrite par les options ; rend vrai une fois la scène de course entrée, sinon <see cref="Status"/> dit pourquoi.</summary>
    public bool StartSession()
    {
        SessionRequest request;
        try
        {
            request = Data.Options.BuildRequest();
            request.Save(System.IO.Path.Combine(GodotContentStore.Instance.UserDataDirectory, SessionRequest.FileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Status = exception.Message;
            return false;
        }

        ReleaseData();
        RacingGameRoot game = GD.Load<PackedScene>(DrivingScenePath).Instantiate<RacingGameRoot>();
        Status = game.EnterWithRequest(GetTree(), request);
        if (Status.Length == 0) return true;
        game.Free();
        return false;
    }

    /// <summary>Rejoue un fichier <c>.rgreplay</c> avec le véhicule et la spéciale de son en-tête ; même contrat que <see cref="StartSession"/>.</summary>
    public bool StartReplay(string path)
    {
        if (!ReplayLauncher.TryPrepare(path, out ReplayPlayback? playback, out string error) || playback is null)
        {
            Status = error;
            return false;
        }

        ReleaseData();
        RacingGameRoot game = GD.Load<PackedScene>(DrivingScenePath).Instantiate<RacingGameRoot>();
        game.Replay = playback;
        try
        {
            Error result = game.EnterWithPackages(GetTree(), playback.ManifestPath, playback.StageId);
            Status = result == Error.Ok ? "" : $"Impossible de démarrer le rejeu ({result}).";
        }
        catch (Exception exception)
        {
            Status = exception.GetBaseException().Message;
        }

        if (Status.Length == 0) return true;
        game.Free();
        return false;
    }

    public override void _ExitTree() => ReleaseData();

    private void ReleaseData()
    {
        if (_data is null) return;
        _data.Flush();
        _data.Dispose();
        _data = null;
    }
}
