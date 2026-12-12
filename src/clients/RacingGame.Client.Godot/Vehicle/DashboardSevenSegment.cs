using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Police <c>sevenSegment</c> des écrans de bord : chiffres italiques à sept segments dessinés en polygones (aucun fichier de police), segments
/// éteints faiblement visibles. Primitive de dessin seulement : le texte vient de l'hôte.
/// </summary>
internal static class DashboardSevenSegment
{
    private const float Slant = 0.12f;          // italique : décalage horizontal par unité de hauteur
    private const float CellWidth = 0.5f;       // largeur d'une cellule, × hauteur
    private const float Advance = 0.64f;        // pas d'un chiffre, × hauteur
    private const float NarrowAdvance = 0.26f;  // pas de « : » et « . », × hauteur
    private const float Thickness = 0.11f;      // épaisseur d'un segment, × hauteur
    private const float GhostAlpha = 0.08f;     // segments éteints

    /// <summary>
    /// Dessine <paramref name="text"/> en chiffres de <paramref name="height"/> de haut à partir de <paramref name="top"/>, réduit pour tenir dans
    /// <paramref name="maxWidth"/> (si positif) ; <paramref name="x"/> est le bord gauche, le centre ou le bord droit selon <paramref name="align"/>.
    /// </summary>
    public static void Draw(CanvasItem canvas, string text, float x, float top, float height, float maxWidth, HorizontalAlignment align, Color color)
    {
        if (text.Length == 0) return;
        float measured = 0f;
        foreach (char c in text) measured += IsNarrow(c) ? NarrowAdvance : Advance;
        measured = (measured - (Advance - CellWidth)) * height + height * Slant;
        if (maxWidth > 0f && measured > maxWidth)
        {
            top += height * (1f - maxWidth / measured) / 2f;
            height *= maxWidth / measured;
            measured = maxWidth;
        }
        x = align switch
        {
            HorizontalAlignment.Center => x - measured / 2f,
            HorizontalAlignment.Right => x - measured,
            _ => x
        };
        Color ghost = new(color, color.A * GhostAlpha);
        foreach (char c in text)
        {
            if (IsNarrow(c))
            {
                float dot = height * Thickness, dotX = x + (height * NarrowAdvance - dot) / 2f - height * 0.04f;
                if (c == ':')
                {
                    Dot(canvas, dotX, top, height, height * 0.3f, dot, color);
                    Dot(canvas, dotX, top, height, height * 0.7f, dot, color);
                }
                else Dot(canvas, dotX, top, height, height - dot / 2f, dot, color);
                x += height * NarrowAdvance;
                continue;
            }
            int mask = Mask(c);
            for (int segment = 0; segment < 7; segment++)
                canvas.DrawColoredPolygon(Segment(segment, x, top, height), (mask & (1 << segment)) != 0 ? color : ghost);
            if (c == '+')
                canvas.DrawColoredPolygon(SegmentBar(x, top, height, height * CellWidth / 2f, height * 0.22f, height * 0.78f, vertical: true), color);
            x += height * Advance;
        }
    }

    private static bool IsNarrow(char c) => c is ':' or '.';

    // Bits des segments : a (haut) = 1, b (haut droite) = 2, c (bas droite) = 4, d (bas) = 8, e (bas gauche) = 16,
    // f (haut gauche) = 32, g (milieu) = 64.
    private static int Mask(char c) => c switch
    {
        '0' => 63, '1' => 6, '2' => 91, '3' => 79, '4' => 102, '5' => 109, '6' => 125, '7' => 7, '8' => 127, '9' => 111,
        '-' or '+' => 64, 'P' => 115, 'r' => 80, 'E' => 121, 't' => 120, 'F' => 113, 'I' => 6, 'n' => 84,
        _ => 0
    };

    private static Vector2[] Segment(int segment, float x, float top, float height)
    {
        float w = height * CellWidth, t = height * Thickness, gap = t * 0.15f, mid = height / 2f;
        return segment switch
        {
            0 => SegmentBar(x, top, height, t / 2f, t / 2f + gap, w - t / 2f - gap, vertical: false),
            1 => SegmentBar(x, top, height, w - t / 2f, t / 2f + gap, mid - gap, vertical: true),
            2 => SegmentBar(x, top, height, w - t / 2f, mid + gap, height - t / 2f - gap, vertical: true),
            3 => SegmentBar(x, top, height, height - t / 2f, t / 2f + gap, w - t / 2f - gap, vertical: false),
            4 => SegmentBar(x, top, height, t / 2f, mid + gap, height - t / 2f - gap, vertical: true),
            5 => SegmentBar(x, top, height, t / 2f, t / 2f + gap, mid - gap, vertical: true),
            _ => SegmentBar(x, top, height, mid, t / 2f + gap, w - t / 2f - gap, vertical: false),
        };
    }

    /// <summary>Segment hexagonal centré sur <paramref name="axis"/>, de <paramref name="from"/> à <paramref name="to"/> dans la cellule, incliné.</summary>
    private static Vector2[] SegmentBar(float x, float top, float height, float axis, float from, float to, bool vertical)
    {
        float h = height * Thickness / 2f;
        Span<Vector2> local = vertical
            ? [new(axis, from), new(axis + h, from + h), new(axis + h, to - h), new(axis, to), new(axis - h, to - h), new(axis - h, from + h)]
            : [new(from, axis), new(from + h, axis - h), new(to - h, axis - h), new(to, axis), new(to - h, axis + h), new(from + h, axis + h)];
        var points = new Vector2[6];
        for (int i = 0; i < 6; i++) points[i] = Sheared(x, top, height, local[i]);
        return points;
    }

    private static void Dot(CanvasItem canvas, float x, float top, float height, float centerY, float size, Color color)
    {
        Vector2[] square =
        [
            Sheared(x, top, height, new(0f, centerY - size / 2f)), Sheared(x, top, height, new(size, centerY - size / 2f)),
            Sheared(x, top, height, new(size, centerY + size / 2f)), Sheared(x, top, height, new(0f, centerY + size / 2f))
        ];
        canvas.DrawColoredPolygon(square, color);
    }

    private static Vector2 Sheared(float x, float top, float height, Vector2 local) =>
        new(x + local.X + (height - local.Y) * Slant, top + local.Y);
}
