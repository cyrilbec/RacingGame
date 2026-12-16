using Godot;
using Godot.Collections;

namespace RacingGame.Client.Godot;

/// <summary>
/// Mirage de chaleur : effet de compositeur (HeatHaze.glsl), deuxiÃ¨me de <see cref="PostChain"/>. Au ras de la route au loin,
/// quand il fait chaud et sec, ondulation verticale de la couleur et lÃ©ger reflet du ciel. La chaleur (0..1) est publiÃ©e par <see cref="Present"/> ;
/// Ã  zÃ©ro, l'effet n'Ã©met aucune commande. La couleur est copiÃ©e par un premier passage (la couche de couleur n'accepte pas TextureCopy).
/// </summary>
internal sealed partial class HeatHazeEffect : CompositorEffect
{
    private const string ShaderPath = "res://Gameplay/Post/HeatHaze.glsl";
    private const string Context = "heat_haze";
    private const string CopyName = "color_copy";
    private const float MaxShiftPixels = 6f;
    private const float SkyShare = 0.6f;
    private const float MinDistanceMeters = 40f;
    private const float MaxHeightMeters = 1.5f;
    private const float CameraHeightMeters = 1.1f;
    // Environ 2,5 % de la hauteur d'image sous l'horizon, en pente de vue (0,012 = 1 % pour un champ vertical de 65Â°).
    private const float SkyZoneSlope = 0.03f;
    private const int PassHaze = 0, PassCopy = 1;
    private const int PushFloats = 12, PushInts = 4;

    // Noms en StringName conservés : la conversion d'une chaîne à chaque image allouerait un objet par appel.
    private static readonly StringName ContextName = Context, CopyTextureName = CopyName;

    private readonly float[] _push = new float[PushFloats];
    private readonly int[] _setup = new int[PushInts];
    private readonly byte[] _bytes = new byte[(PushFloats + PushInts) * sizeof(float)];
    private readonly Array<RDUniform> _uniforms = [];
    private readonly RDUniform _colorUniform = new() { UniformType = RenderingDevice.UniformType.Image, Binding = 0 };
    private readonly RDUniform _depthUniform = new() { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 1 };
    private readonly RDUniform _copyUniform = new() { UniformType = RenderingDevice.UniformType.Image, Binding = 2 };
    private readonly RDUniform _sceneUniform = new() { UniformType = RenderingDevice.UniformType.UniformBuffer, Binding = 3 };
    private RenderingDevice? _device;
    private Rid _shader, _pipeline, _nearest;
    private volatile float _heat;
    private bool _ready;
    private RenderSceneBuffersRD? _buffers;
    private RenderSceneDataRD? _sceneData;

    internal HeatHazeEffect()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PostTransparent;
        _uniforms.Add(_colorUniform);
        _uniforms.Add(_depthUniform);
        _uniforms.Add(_copyUniform);
        _uniforms.Add(_sceneUniform);
        RenderingServer.CallOnRenderThread(Callable.From(Initialize));
    }

    /// <summary>Publie la chaleur de l'image (fil principal), de 0 Ã  1.</summary>
    internal void Present(float heat01) => _heat = Mathf.Clamp(heat01, 0f, 1f);

    private void Initialize()
    {
        _device = RenderingServer.GetRenderingDevice();
        if (_device is null) return;
        RDShaderFile? file = GD.Load<RDShaderFile>(ShaderPath);
        if (file is null || !string.IsNullOrEmpty(file.BaseError))
        {
            GD.PushError($"HeatHaze.glsl : {file?.BaseError ?? "introuvable"}");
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
        _ready = _pipeline.IsValid;
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        float heat = _heat;
        if (!_ready || _device is null || heat <= 0f || effectCallbackType != (int)EffectCallbackTypeEnum.PostTransparent) return;
        if (renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers || renderData.GetRenderSceneData() is not RenderSceneDataRD sceneData) return;
        // Enveloppes gardées : tant que le moteur rend le même objet natif, le même objet géré est rendu sans en créer un par image.
        _buffers = buffers;
        _sceneData = sceneData;
        Vector2I size = buffers.GetInternalSize();
        if (size.X <= 0 || size.Y <= 0) return;

        Projection projection = sceneData.GetCamProjection();
        _push[0] = heat;
        _push[1] = (float)(Time.GetTicksMsec() % 1_000_000UL / 1000.0);
        _push[2] = MaxShiftPixels;
        _push[3] = SkyShare;
        _push[4] = MinDistanceMeters;
        _push[5] = MaxHeightMeters;
        _push[6] = CameraHeightMeters;
        _push[7] = SkyZoneSlope;
        _push[8] = projection.Z.Z;
        _push[9] = projection.W.Z;

        if (!buffers.HasTexture(ContextName, CopyTextureName))
        {
            buffers.CreateTexture(ContextName, CopyTextureName, RenderingDevice.DataFormat.R16G16B16A16Sfloat,
                (uint)RenderingDevice.TextureUsageBits.StorageBit, RenderingDevice.TextureSamples.Samples1, size, 1, 1, false, false);
        }
        Rid copy = buffers.GetTexture(ContextName, CopyTextureName);

        uint groupsX = (uint)((size.X + 7) / 8), groupsY = (uint)((size.Y + 7) / 8);
        uint views = buffers.GetViewCount();
        for (uint view = 0; view < views; view++)
        {
            _colorUniform.ClearIds();
            _colorUniform.AddId(buffers.GetColorLayer(view));
            _depthUniform.ClearIds();
            _depthUniform.AddId(_nearest);
            _depthUniform.AddId(buffers.GetDepthLayer(view));
            _copyUniform.ClearIds();
            _copyUniform.AddId(copy);
            _sceneUniform.ClearIds();
            _sceneUniform.AddId(sceneData.GetUniformBuffer());
            Rid set = UniformSetCacheRD.GetCache(_shader, 0, _uniforms);
            Dispatch(set, PassCopy, groupsX, groupsY);
            Dispatch(set, PassHaze, groupsX, groupsY);
        }
    }

    private void Dispatch(Rid set, int pass, uint groupsX, uint groupsY)
    {
        _setup[0] = pass;
        System.Buffer.BlockCopy(_push, 0, _bytes, 0, PushFloats * sizeof(float));
        System.Buffer.BlockCopy(_setup, 0, _bytes, PushFloats * sizeof(float), PushInts * sizeof(int));
        long list = _device!.ComputeListBegin();
        _device.ComputeListBindComputePipeline(list, _pipeline);
        _device.ComputeListBindUniformSet(list, set, 0);
        _device.ComputeListSetPushConstant(list, _bytes, (uint)_bytes.Length);
        _device.ComputeListDispatch(list, groupsX, groupsY, 1);
        _device.ComputeListEnd();
    }

    public override void _Notification(int what)
    {
        if (what != (int)NotificationPredelete || _device is null) return;
        if (_shader.IsValid) _device.FreeRid(_shader);
        if (_nearest.IsValid) _device.FreeRid(_nearest);
    }
}
