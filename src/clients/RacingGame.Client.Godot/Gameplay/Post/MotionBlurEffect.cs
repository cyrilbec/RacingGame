using Godot;
using Godot.Collections;

namespace RacingGame.Client.Godot;

/// <summary>
/// Flou de mouvement (plan 37, prompt 13) : effet de compositeur (MotionBlur.glsl). Callback PostTransparent : la couche de vitesse de FSR2
/// (<c>GetVelocityLayer</c>, UV écran, précédent moins courant) est alors à la taille interne, avant l'upscaler, mais elle ne porte que le mouvement
/// des objets mobiles ; le mouvement de la caméra est reconstruit depuis la profondeur et la matrice projection * vue de l'image précédente, conservée ici et poussée par un tampon.
/// Obturateur à 180° corrigé par le temps d'image, segment limité à 32 px, pixel immobile intact. La couleur est copiée par un premier passage
/// (la couche de couleur n'accepte pas TextureCopy) pour que le second lise des voisins non modifiés.
/// </summary>
internal sealed partial class MotionBlurEffect : CompositorEffect
{
    private const string ShaderPath = "res://Gameplay/Post/MotionBlur.glsl";
    private const string Context = "motion_blur";
    private const string CopyName = "color_copy";
    private const float Shutter = 0.5f;
    private const float ReferenceStep = 1f / 120f;
    private const float MaxLengthPixels = 32f;
    private const float MinLengthPixels = 0.5f;
    private const int PassBlur = 0, PassCopy = 1;
    private const int PushFloats = 8, PushInts = 4;

    private readonly int _samples;
    private readonly float[] _push = new float[PushFloats];
    private readonly int[] _setup = new int[PushInts];
    private readonly byte[] _bytes = new byte[(PushFloats + PushInts) * sizeof(float)];
    private readonly Array<RDUniform> _uniforms = [];
    private readonly RDUniform _colorUniform = new() { UniformType = RenderingDevice.UniformType.Image, Binding = 0 };
    private readonly RDUniform _depthUniform = new() { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 1 };
    private readonly RDUniform _velocityUniform = new() { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 2 };
    private readonly RDUniform _copyUniform = new() { UniformType = RenderingDevice.UniformType.Image, Binding = 3 };
    private readonly RDUniform _camerasUniform = new() { UniformType = RenderingDevice.UniformType.StorageBuffer, Binding = 4 };
    private readonly float[] _cameras = new float[32];
    private readonly byte[] _cameraBytes = new byte[32 * sizeof(float)];
    private RenderingDevice? _device;
    private Rid _shader, _pipeline, _nearest, _camerasBuffer;
    private Projection _previousViewProjection = Projection.Identity;
    private ulong _lastTicks;
    private int _frame;
    private bool _ready;

    internal MotionBlurEffect(int samples)
    {
        _samples = samples;
        EffectCallbackType = EffectCallbackTypeEnum.PostTransparent;
        _uniforms.Add(_colorUniform);
        _uniforms.Add(_depthUniform);
        _uniforms.Add(_velocityUniform);
        _uniforms.Add(_copyUniform);
        _uniforms.Add(_camerasUniform);
        RenderingServer.CallOnRenderThread(Callable.From(Initialize));
    }

    private void Initialize()
    {
        _device = RenderingServer.GetRenderingDevice();
        if (_device is null) return;
        RDShaderFile? file = GD.Load<RDShaderFile>(ShaderPath);
        if (file is null || !string.IsNullOrEmpty(file.BaseError))
        {
            GD.PushError($"MotionBlur.glsl : {file?.BaseError ?? "introuvable"}");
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
        _camerasBuffer = _device.StorageBufferCreate((uint)_cameraBytes.Length);
        _ready = _pipeline.IsValid && _camerasBuffer.IsValid;
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        if (!_ready || _device is null || effectCallbackType != (int)EffectCallbackTypeEnum.PostTransparent) return;
        if (renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers || renderData.GetRenderSceneData() is not RenderSceneDataRD sceneData) return;
        Vector2I size = buffers.GetInternalSize();
        if (size.X <= 0 || size.Y <= 0) return;

        ulong now = Time.GetTicksUsec();
        float step = _lastTicks == 0 ? ReferenceStep * 2f : (now - _lastTicks) / 1e6f;
        _lastTicks = now;
        Projection projection = sceneData.GetCamProjection();
        Projection viewProjection = projection * new Projection(sceneData.GetCamTransform().AffineInverse());
        // Première image : pas de vue précédente, donc aucun mouvement.
        Projection previous = _frame == 0 ? viewProjection : _previousViewProjection;
        _previousViewProjection = viewProjection;
        PackMatrix(viewProjection.Inverse(), 0);
        PackMatrix(previous, 16);
        _device.BufferUpdate(_camerasBuffer, 0, (uint)_cameraBytes.Length, _cameraBytes);
        _push[4] = projection.Z.Z;
        _push[5] = projection.W.Z;
        _push[0] = Shutter * Mathf.Clamp(ReferenceStep / Mathf.Max(step, 1e-4f), 0.5f, 2f);
        _push[1] = MaxLengthPixels;
        _push[2] = MinLengthPixels;
        _push[3] = _frame++ % 64;
        _setup[0] = _samples;

        if (!buffers.HasTexture(Context, CopyName))
        {
            buffers.CreateTexture(Context, CopyName, RenderingDevice.DataFormat.R16G16B16A16Sfloat,
                (uint)RenderingDevice.TextureUsageBits.StorageBit, RenderingDevice.TextureSamples.Samples1, size, 1, 1, false, false);
        }
        Rid copy = buffers.GetTexture(Context, CopyName);

        uint groupsX = (uint)((size.X + 7) / 8), groupsY = (uint)((size.Y + 7) / 8);
        uint views = buffers.GetViewCount();
        for (uint view = 0; view < views; view++)
        {
            Rid velocity = buffers.GetVelocityLayer(view);
            if (!velocity.IsValid) return; // sans FSR2 ni TAA : pas de vitesse
            _colorUniform.ClearIds();
            _colorUniform.AddId(buffers.GetColorLayer(view));
            _depthUniform.ClearIds();
            _depthUniform.AddId(_nearest);
            _depthUniform.AddId(buffers.GetDepthLayer(view));
            _velocityUniform.ClearIds();
            _velocityUniform.AddId(_nearest);
            _velocityUniform.AddId(velocity);
            _copyUniform.ClearIds();
            _copyUniform.AddId(copy);
            _camerasUniform.ClearIds();
            _camerasUniform.AddId(_camerasBuffer);
            Rid set = UniformSetCacheRD.GetCache(_shader, 0, _uniforms);
            Dispatch(set, PassCopy, groupsX, groupsY);
            Dispatch(set, PassBlur, groupsX, groupsY);
        }
    }

    /// <summary>Colonnes X, Y, Z, W de Godot, dans l'ordre d'un mat4 GLSL ; écrit aussi les octets du tampon à la même position.</summary>
    private void PackMatrix(Projection m, int offset)
    {
        _cameras[offset] = m.X.X; _cameras[offset + 1] = m.X.Y; _cameras[offset + 2] = m.X.Z; _cameras[offset + 3] = m.X.W;
        _cameras[offset + 4] = m.Y.X; _cameras[offset + 5] = m.Y.Y; _cameras[offset + 6] = m.Y.Z; _cameras[offset + 7] = m.Y.W;
        _cameras[offset + 8] = m.Z.X; _cameras[offset + 9] = m.Z.Y; _cameras[offset + 10] = m.Z.Z; _cameras[offset + 11] = m.Z.W;
        _cameras[offset + 12] = m.W.X; _cameras[offset + 13] = m.W.Y; _cameras[offset + 14] = m.W.Z; _cameras[offset + 15] = m.W.W;
        System.Buffer.BlockCopy(_cameras, offset * sizeof(float), _cameraBytes, offset * sizeof(float), 16 * sizeof(float));
    }

    private void Dispatch(Rid set, int pass, uint groupsX, uint groupsY)
    {
        _setup[1] = pass;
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
        if (_camerasBuffer.IsValid) _device.FreeRid(_camerasBuffer);
    }
}
