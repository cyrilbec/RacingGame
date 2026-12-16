using Godot;
using Godot.Collections;
using RacingGame.Client.Godot.Track;

namespace RacingGame.Client.Godot;

/// <summary>
/// Ombres de nuages et ombres lointaines : effet de compositeur qui assombrit la couleur de chaque pixel hors
/// ciel selon la couverture nuageuse partagée (<see cref="CloudField"/>) projetée vers le soleil, et, au-delà des cascades d'ombre de Godot,
/// selon une marche vers le soleil dans le champ de hauteur du circuit (<see cref="FarHeightField"/>) (CloudShadow.glsl). Les paramètres sont
/// poussés depuis le fil principal par <see cref="Present"/> ; aucune allocation par image.
/// </summary>
internal sealed partial class CloudShadowEffect : CompositorEffect
{
    private const string ShaderPath = "res://Gameplay/Post/CloudShadow.glsl";
    private const float MaxDarkening = 0.65f;
    private const float SunShare = 0.6f;
    private const float FarShadowK = 0.9f;
    private const float MinSunY = 0.05f;
    private const float FullSunY = 0.15f;

    private readonly CloudField _field;
    private readonly object _lock = new();
    private readonly float[] _shared = new float[10];
    private readonly float[] _push = new float[24];
    private readonly byte[] _bytes = new byte[24 * sizeof(float)];
    private readonly bool _clouds;
    private readonly FarHeightField? _far;
    private readonly int _farSteps;
    private float _farDebug;
    private Rid _farTexture;
    private readonly Array<RDUniform> _uniforms = [];
    private readonly RDUniform _colorUniform = new() { UniformType = RenderingDevice.UniformType.Image, Binding = 0 };
    private readonly RDUniform _depthUniform = new() { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 1 };
    private readonly RDUniform _coverageUniform = new() { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 2 };
    private readonly RDUniform _sceneUniform = new() { UniformType = RenderingDevice.UniformType.UniformBuffer, Binding = 3 };
    private readonly RDUniform _farUniform = new() { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 4 };
    private RenderingDevice? _device;
    private Rid _shader, _pipeline, _nearest, _linear, _linearClamp, _coverageTexture;
    private bool _ready;
    private RenderSceneBuffersRD? _buffers;
    private RenderSceneDataRD? _sceneData;

    internal CloudShadowEffect(CloudField field, bool clouds, FarHeightField? far, int farSteps)
    {
        _field = field;
        _clouds = clouds;
        _far = far;
        _farSteps = far is null ? 0 : farSteps;
        _shared[7] = 325f; _shared[8] = 0.8f;
        EffectCallbackType = EffectCallbackTypeEnum.PostTransparent;
        _uniforms.Add(_colorUniform);
        _uniforms.Add(_depthUniform);
        _uniforms.Add(_coverageUniform);
        _uniforms.Add(_sceneUniform);
        _uniforms.Add(_farUniform);
        _shared[3] = 1f; // direction du soleil par défaut : zénith
        RenderingServer.CallOnRenderThread(Callable.From(Initialize));
    }

    /// <summary>Diagnostic « lointain » : occlusion x fondu en niveaux de gris.</summary>
    internal void SetFarDebug(bool on) { lock (_lock) _farDebug = on ? 1f : 0f; }

    /// <summary>
    /// Publie l'état de l'image (fil principal) : direction vers le soleil, dérive, couverture lissée, pluie 0..1, distance maximale des ombres
    /// directionnelles et début de leur fondu (fraction de cette distance).
    /// </summary>
    internal void Present(Vector3 towardSun, Vector2 offset, float coverage, float rain01, float shadowDistance, float fadeStart)
    {
        float ramp = Mathf.Clamp((towardSun.Y - MinSunY) / (FullSunY - MinSunY), 0f, 1f);
        float strength = SunShare * (1f - Mathf.Clamp(rain01, 0f, 1f)) * ramp;
        lock (_lock)
        {
            _shared[0] = towardSun.X; _shared[1] = towardSun.Y; _shared[2] = towardSun.Z;
            _shared[3] = strength;
            _shared[4] = offset.X; _shared[5] = offset.Y; _shared[6] = coverage;
            _shared[7] = shadowDistance; _shared[8] = fadeStart;
        }
    }

    private void Initialize()
    {
        _device = RenderingServer.GetRenderingDevice();
        if (_device is null) return;
        RDShaderFile? file = GD.Load<RDShaderFile>(ShaderPath);
        if (file is null || !string.IsNullOrEmpty(file.BaseError))
        {
            GD.PushError($"CloudShadow.glsl : {file?.BaseError ?? "introuvable"}");
            return;
        }
        _shader = _device.ShaderCreateFromSpirV(file.GetSpirV());
        if (!_shader.IsValid) return;
        _pipeline = _device.ComputePipelineCreate(_shader);
        _nearest = _device.SamplerCreate(new RDSamplerState
        {
            MinFilter = RenderingDevice.SamplerFilter.Nearest,
            MagFilter = RenderingDevice.SamplerFilter.Nearest,
            RepeatU = RenderingDevice.SamplerRepeatMode.ClampToEdge,
            RepeatV = RenderingDevice.SamplerRepeatMode.ClampToEdge
        });
        _linear = _device.SamplerCreate(new RDSamplerState
        {
            MinFilter = RenderingDevice.SamplerFilter.Linear,
            MagFilter = RenderingDevice.SamplerFilter.Linear,
            RepeatU = RenderingDevice.SamplerRepeatMode.Repeat,
            RepeatV = RenderingDevice.SamplerRepeatMode.Repeat
        });
        _linearClamp = _device.SamplerCreate(new RDSamplerState
        {
            MinFilter = RenderingDevice.SamplerFilter.Linear,
            MagFilter = RenderingDevice.SamplerFilter.Linear,
            RepeatU = RenderingDevice.SamplerRepeatMode.ClampToEdge,
            RepeatV = RenderingDevice.SamplerRepeatMode.ClampToEdge
        });
        _ready = _pipeline.IsValid;
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        if (!_ready || _device is null || effectCallbackType != (int)EffectCallbackTypeEnum.PostTransparent) return;
        if (renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers || renderData.GetRenderSceneData() is not RenderSceneDataRD sceneData) return;
        // Enveloppes gardées : tant que le moteur rend le même objet natif, le même objet géré est rendu sans en créer un par image.
        _buffers = buffers;
        _sceneData = sceneData;
        if (!_coverageTexture.IsValid)
        {
            if (_field.CoverageTexture is not { } texture) return;
            _coverageTexture = RenderingServer.TextureGetRdTexture(texture.GetRid());
            if (!_coverageTexture.IsValid) return;
        }
        // Sans champ de hauteur, la texture de couverture sert de lecture factice (le terme lointain est alors désactivé par k = 0).
        if (_far is not null && !_farTexture.IsValid) _farTexture = RenderingServer.TextureGetRdTexture(_far.Texture.GetRid());
        bool farActive = _far is not null && _farTexture.IsValid && _farSteps > 0;
        Vector2I size = buffers.GetInternalSize();
        if (size.X <= 0 || size.Y <= 0) return;

        float strength;
        lock (_lock)
        {
            strength = _shared[3];
            _push[0] = _shared[0]; _push[1] = _shared[1]; _push[2] = _shared[2]; _push[3] = strength;
            _push[4] = _shared[4]; _push[5] = _shared[5]; _push[6] = _shared[6];
            _push[18] = _shared[7]; _push[19] = _shared[8]; _push[20] = _farDebug;
        }
        if (strength <= 0f) return;
        _push[7] = CloudField.BaseAltitudeMeters;
        _push[8] = CloudField.ThicknessMeters;
        _push[9] = _clouds ? MaxDarkening : 0f;
        _push[10] = farActive ? FarShadowK : 0f;
        _push[11] = farActive ? _farSteps : 0;
        if (farActive)
        {
            _push[12] = _far!.OriginX; _push[13] = _far.OriginZ; _push[14] = _far.Cell; _push[15] = _far.BaseY;
            _push[16] = _far.Width; _push[17] = _far.Height;
        }

        System.Buffer.BlockCopy(_push, 0, _bytes, 0, _bytes.Length);

        uint groupsX = (uint)((size.X + 7) / 8), groupsY = (uint)((size.Y + 7) / 8);
        uint views = buffers.GetViewCount();
        for (uint view = 0; view < views; view++)
        {
            _colorUniform.ClearIds();
            _colorUniform.AddId(buffers.GetColorLayer(view));
            _depthUniform.ClearIds();
            _depthUniform.AddId(_nearest);
            _depthUniform.AddId(buffers.GetDepthLayer(view));
            _coverageUniform.ClearIds();
            _coverageUniform.AddId(_linear);
            _coverageUniform.AddId(_coverageTexture);
            _sceneUniform.ClearIds();
            _sceneUniform.AddId(sceneData.GetUniformBuffer());
            _farUniform.ClearIds();
            _farUniform.AddId(_linearClamp);
            _farUniform.AddId(farActive ? _farTexture : _coverageTexture);
            Rid set = UniformSetCacheRD.GetCache(_shader, 0, _uniforms);
            long list = _device.ComputeListBegin();
            _device.ComputeListBindComputePipeline(list, _pipeline);
            _device.ComputeListBindUniformSet(list, set, 0);
            _device.ComputeListSetPushConstant(list, _bytes, (uint)_bytes.Length);
            _device.ComputeListDispatch(list, groupsX, groupsY, 1);
            _device.ComputeListEnd();
        }
    }

    public override void _Notification(int what)
    {
        if (what != (int)NotificationPredelete || _device is null) return;
        if (_shader.IsValid) _device.FreeRid(_shader);
        if (_nearest.IsValid) _device.FreeRid(_nearest);
        if (_linear.IsValid) _device.FreeRid(_linear);
        if (_linearClamp.IsValid) _device.FreeRid(_linearClamp);
    }
}
