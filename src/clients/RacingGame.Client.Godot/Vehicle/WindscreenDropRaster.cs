using Godot;
using RacingGame.Host.Presentation;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Height map of the simulated drops and thickness texture of the film (contract: docs/plans/archives/21-pluie-simulee/contrat-rendu.md). A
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
    private readonly float[] _instances, _filmMicrometers;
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
        _filmMicrometers = new float[_cellsX * _cellsY];
        _filmBytes = new byte[_filmMicrometers.Length * sizeof(float)];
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

    /// <summary>Sends the drops (one MultiMesh buffer) and the film (rows reversed: image row 0 is the top of the glass) for this frame.</summary>
    internal void Upload(WindscreenDrops drops)
    {
        int count = Math.Min(drops.Count, _multiMesh.InstanceCount);
        ReadOnlySpan<float> x = drops.X, y = drops.Y, radius = drops.ContactRadius;
        float pixelsPerMeter = _texW / _width;
        for (int i = 0; i < count; i++)
        {
            int o = i * FloatsPerInstance;
            float a = radius[i];
            float s = 2f * a * pixelsPerMeter;
            _instances[o] = s;
            _instances[o + 1] = 0f;
            _instances[o + 2] = 0f;
            _instances[o + 3] = x[i] * pixelsPerMeter;
            _instances[o + 4] = 0f;
            _instances[o + 5] = s;
            _instances[o + 6] = 0f;
            _instances[o + 7] = (1f - y[i] / _height) * _texH;
            _instances[o + 8] = 1000f * a;
            _instances[o + 9] = 0f;
            _instances[o + 10] = 0f;
            _instances[o + 11] = 0f;
        }
        _multiMesh.VisibleInstanceCount = count;
        RenderingServer.MultimeshSetBuffer(_multiMesh.GetRid(), _instances);

        ReadOnlySpan<float> thickness = drops.Film.Thickness;
        for (int j = 0; j < _cellsY; j++)
        {
            int source = (_cellsY - 1 - j) * _cellsX, target = j * _cellsX;
            for (int i = 0; i < _cellsX; i++) _filmMicrometers[target + i] = thickness[source + i] * 1e6f;
        }
        Buffer.BlockCopy(_filmMicrometers, 0, _filmBytes, 0, _filmBytes.Length);
        _filmImage.SetData(_cellsX, _cellsY, false, Image.Format.Rf, _filmBytes);
        _filmTexture.Update(_filmImage);
    }
}
