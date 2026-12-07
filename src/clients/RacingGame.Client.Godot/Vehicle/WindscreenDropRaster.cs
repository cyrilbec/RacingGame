using System.Runtime.InteropServices;
using RacingGame.Host;
using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Height map of the simulated drops and thickness texture of the film. A
/// <see cref="SubViewport"/> draws one quad per drop (<c>WindscreenDrops.gdshader</c>, MultiMesh); the film is an <see cref="ImageTexture"/>.
/// Everything is allocated once; <see cref="Upload"/> allocates nothing managed.
/// </summary>
internal sealed class WindscreenDropRaster
{
    private const int FloatsPerInstance = 12;
    private const string DropShaderPath = "res://Vehicle/WindscreenDrops.gdshader";

    private readonly SubViewport _viewport;
    private readonly MultiMesh _multiMesh;
    private readonly Image _filmImage;
    private readonly ImageTexture _filmTexture;
    private readonly float[] _instances;
    private readonly byte[] _filmBytes;
    private readonly int _texW, _texH, _cellsX, _cellsY;
    private readonly float _width, _height;
    private bool _active;

    internal WindscreenDropRaster(Node parent, float widthMeters, float heightMeters, int capacity, int texW, int filmCellsX, int filmCellsY)
    {
        _width = widthMeters;
        _height = heightMeters;
        _texW = texW;
        _texH = Math.Clamp((int)MathF.Round(texW * heightMeters / widthMeters), 64, 2048);
        _cellsX = filmCellsX;
        _cellsY = filmCellsY;
        _viewport = new SubViewport
        {
            Size = new Vector2I(_texW, _texH),
            TransparentBg = true,
            UseHdr2D = true,
            RenderTargetClearMode = SubViewport.ClearMode.Always,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        _multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
            UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One },
            InstanceCount = capacity,
            VisibleInstanceCount = 0
        };
        _viewport.AddChild(new MultiMeshInstance2D
        {
            Multimesh = _multiMesh,
            Material = new ShaderMaterial { Shader = GD.Load<Shader>(DropShaderPath) }
        });
        parent.AddChild(_viewport);
        _instances = new float[capacity * FloatsPerInstance];
        _filmBytes = new byte[_cellsX * _cellsY * sizeof(float)];
        _filmImage = Image.CreateFromData(_cellsX, _cellsY, false, Image.Format.Rf, _filmBytes);
        _filmTexture = ImageTexture.CreateFromImage(_filmImage);
    }

    internal Rid ViewportRid => _viewport.GetViewportRid();
    internal Texture2D DropTexture => _viewport.GetTexture();
    internal Texture2D FilmTexture => _filmTexture;
    internal Vector2 TexelSize => new(1f / _texW, 1f / _texH);
    internal Vector2 TexelMillimeters => new(1000f * _width / _texW, 1000f * _height / _texH);
    internal int InstanceCount => _multiMesh.VisibleInstanceCount;
    internal bool Active => _active;

    /// <summary>Renders the height map only while the glass is wet.</summary>
    internal void SetActive(bool active)
    {
        if (active == _active) return;
        _active = active;
        _viewport.RenderTargetUpdateMode = active ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    /// <summary>Sends the published drops (one MultiMesh buffer) and film (µm, first row at the top of the glass) of this frame.</summary>
    internal void Upload(IWindscreenBuffer water)
    {
        ReadOnlySpan<WindscreenDropView> drops = water.Drops;
        int count = Math.Min(drops.Length, _multiMesh.InstanceCount);
        float pixelsPerMeter = _texW / _width;
        for (int i = 0; i < count; i++)
        {
            int o = i * FloatsPerInstance;
            float a = drops[i].RadiusMeters;
            float s = 2f * a * pixelsPerMeter;
            _instances[o] = s;
            _instances[o + 1] = 0f;
            _instances[o + 2] = 0f;
            _instances[o + 3] = drops[i].X * pixelsPerMeter;
            _instances[o + 4] = 0f;
            _instances[o + 5] = s;
            _instances[o + 6] = 0f;
            _instances[o + 7] = (1f - drops[i].Y / _height) * _texH;
            _instances[o + 8] = 1000f * a;
            _instances[o + 9] = 0f;
            _instances[o + 10] = 0f;
            _instances[o + 11] = 0f;
        }
        _multiMesh.VisibleInstanceCount = count;
        RenderingServer.MultimeshSetBuffer(_multiMesh.GetRid(), _instances);

        MemoryMarshal.AsBytes(water.FilmMicrometers).CopyTo(_filmBytes);
        _filmImage.SetData(_cellsX, _cellsY, false, Image.Format.Rf, _filmBytes);
        _filmTexture.Update(_filmImage);
    }
}
