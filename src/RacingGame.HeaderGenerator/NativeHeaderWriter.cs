using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using RacingGame.Host;

namespace RacingGame.HeaderGenerator;

/// <summary>
/// Génère <c>rg_frame_view.h</c> par réflexion à partir de <see cref="FrameView"/> et <see cref="HostEvent"/>.
/// Disposition séquentielle, Pack = 4 ; chaque taille est vérifiée par <see cref="Unsafe.SizeOf{T}"/>.
/// </summary>
public static class NativeHeaderWriter
{
    private const int Pack = 4;
    private const string RelativePath = "src/RacingGame.Host.Native/include/rg_frame_view.h";

    private static readonly Dictionary<Type, (string C, int Size, int Align)> Primitives = new()
    {
        [typeof(float)] = ("float", 4, 4), [typeof(double)] = ("double", 8, 8),
        [typeof(sbyte)] = ("int8_t", 1, 1), [typeof(byte)] = ("uint8_t", 1, 1),
        [typeof(short)] = ("int16_t", 2, 2), [typeof(ushort)] = ("uint16_t", 2, 2),
        [typeof(int)] = ("int32_t", 4, 4), [typeof(uint)] = ("uint32_t", 4, 4),
        [typeof(long)] = ("int64_t", 8, 8), [typeof(ulong)] = ("uint64_t", 8, 8),
        [typeof(bool)] = ("uint8_t", 1, 1),
    };

    private static readonly Dictionary<Type, (string C, int Size)> Vectors = new()
    {
        [typeof(Vector2)] = ("rg_vec2", 8), [typeof(Vector3)] = ("rg_vec3", 12),
        [typeof(Vector4)] = ("rg_vec4", 16), [typeof(Quaternion)] = ("rg_quat", 16),
    };

    private sealed record Field(string Name, string CType, int Offset, int Count);
    private sealed record Layout(string CName, int Size, int Align, List<Field> Fields, bool IsArray);

    /// <summary>Texte complet du fichier (fins de ligne \n, sans horodatage).</summary>
    public static string Generate()
    {
        Dictionary<Type, Layout> layouts = [];
        List<Type> order = [];
        Dictionary<string, Type> names = [];
        List<(string Define, int Value)> enumDefines = [];
        HashSet<Type> enumsSeen = [];
        Visit(typeof(FrameView));
        Visit(typeof(HostEvent));
        // Tampon variable (rg_host_birds), hors de l'image.
        Visit(typeof(BirdInstanceView));
        // Absentes des structures : constantes demandées par les clients natifs.
        Visit(typeof(HostRenderSetting));
        Visit(typeof(HostRenderEffect));

        StringBuilder text = new();
        void Line(string value = "") => text.Append(value).Append('\n');
        Line("/* Fichier genere par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`. Ne pas modifier. */");
        Line("#pragma once");
        Line("#include <stdint.h>");
        Line("#include <stddef.h>");
        Line();
        Line("#ifdef __cplusplus");
        Line("#  define RG_STATIC_ASSERT(cond, msg) static_assert(cond, msg)");
        Line("#else");
        Line("#  define RG_STATIC_ASSERT(cond, msg) _Static_assert(cond, msg)");
        Line("#endif");
        Line();
        Line($"#define RG_FRAME_VIEW_VERSION {typeof(FrameView).GetField(nameof(FrameView.CurrentVersion))!.GetRawConstantValue()}");
        foreach ((string define, int value) in enumDefines) Line($"#define {define} {value}");
        Line();
        Line("#pragma pack(push, 4)");
        Line();
        Line("typedef struct rg_vec2 { float x, y; } rg_vec2;");
        Line("typedef struct rg_vec3 { float x, y, z; } rg_vec3;");
        Line("typedef struct rg_vec4 { float x, y, z, w; } rg_vec4;");
        Line("typedef struct rg_quat { float x, y, z, w; } rg_quat;");
        foreach (Type type in order)
        {
            Layout layout = layouts[type];
            Line();
            Line($"typedef struct {layout.CName} {{");
            foreach (Field field in layout.Fields)
                Line(field.Count > 0 ? $"    {field.CType} {field.Name}[{field.Count}];" : $"    {field.CType} {field.Name};");
            Line($"}} {layout.CName};");
        }
        Line();
        Line("#pragma pack(pop)");
        Line();
        Line("RG_STATIC_ASSERT(sizeof(rg_vec2) == 8, \"rg_vec2\");");
        Line("RG_STATIC_ASSERT(sizeof(rg_vec3) == 12, \"rg_vec3\");");
        Line("RG_STATIC_ASSERT(sizeof(rg_vec4) == 16, \"rg_vec4\");");
        Line("RG_STATIC_ASSERT(sizeof(rg_quat) == 16, \"rg_quat\");");
        foreach (Type type in order)
        {
            Layout layout = layouts[type];
            Line($"RG_STATIC_ASSERT(sizeof({layout.CName}) == {layout.Size}, \"{layout.CName}\");");
            foreach (Field field in layout.Fields)
                Line($"RG_STATIC_ASSERT(offsetof({layout.CName}, {field.Name}) == {field.Offset}, \"{layout.CName}.{field.Name}\");");
        }
        return text.ToString();

        (string C, int Size, int Align) Visit(Type type)
        {
            if (Primitives.TryGetValue(type, out var primitive))
            {
                if (type == typeof(bool) && Unsafe.SizeOf<bool>() != 1) throw new InvalidOperationException("bool : taille différente de 1 octet.");
                return primitive;
            }
            if (Vectors.TryGetValue(type, out var vector)) return (vector.C, vector.Size, 4);
            if (type.IsEnum)
            {
                Type underlying = Enum.GetUnderlyingType(type);
                if (enumsSeen.Add(type))
                    foreach (string member in Enum.GetNames(type))
                        enumDefines.Add(($"RG_{Snake(type.Name).ToUpperInvariant()}_{Snake(member).ToUpperInvariant()}",
                            Convert.ToInt32(Enum.Parse(type, member))));
                return Primitives[underlying];
            }
            if (!type.IsValueType || type.IsPrimitive || type.IsPointer)
                throw new InvalidOperationException($"Type non pris en charge : {type}.");
            if (layouts.TryGetValue(type, out Layout? done)) return (done.CName, done.Size, done.Align);

            string cName = type == typeof(BirdInstanceView) ? "rg_bird" : "rg_" + Snake(type.Name);
            if (names.TryGetValue(cName, out Type? other) && other != type)
                throw new InvalidOperationException($"Nom C en double {cName} : {other} et {type}.");
            names[cName] = type;

            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fields.Length == 0) throw new InvalidOperationException($"Struct sans champ : {type}.");
            List<Field> result = [];
            int offset = 0, align = 1;
            InlineArrayAttribute? inline = type.GetCustomAttribute<InlineArrayAttribute>();
            if (inline is not null)
            {
                (string elementC, int elementSize, int elementAlign) = Visit(fields[0].FieldType);
                result.Add(new Field("items", elementC, 0, inline.Length));
                offset = elementSize * inline.Length;
                align = elementAlign;
            }
            else
            {
                foreach (FieldInfo field in fields)
                {
                    (string fieldC, int fieldSize, int fieldAlign) = Visit(field.FieldType);
                    int fieldAlignment = Math.Min(Pack, fieldAlign);
                    offset = Round(offset, fieldAlignment);
                    result.Add(new Field(FieldName(field), fieldC, offset, 0));
                    offset += fieldSize;
                    align = Math.Max(align, fieldAlignment);
                }
            }
            int size = Round(offset, align);
            int actual = (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;
            if (actual != size)
                throw new InvalidOperationException($"Taille de {type.Name} : calculée {size}, Unsafe.SizeOf {actual}.");
            Layout layout = new(cName, size, align, result, inline is not null);
            layouts[type] = layout;
            order.Add(type);
            return (cName, size, align);
        }
    }

    private static int Round(int value, int alignment) => (value + alignment - 1) / alignment * alignment;

    private static string FieldName(FieldInfo field)
    {
        string name = field.Name;
        if (name.StartsWith('<') && name.EndsWith(">k__BackingField", StringComparison.Ordinal)) name = name[1..name.IndexOf('>')];
        return Snake(name);
    }

    /// <summary>FrameView → frame_view ; HubWheels4 → hub_wheels4 ; Utf8Text64 → utf8_text64.</summary>
    public static string Snake(string name)
    {
        StringBuilder result = new();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                bool previousLowerOrDigit = char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1]);
                bool acronymEnd = char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1]);
                if (previousLowerOrDigit || acronymEnd) result.Append('_');
            }
            result.Append(char.ToLowerInvariant(c));
        }
        return result.ToString();
    }

    /// <summary>Dossier racine du dépôt : premier parent (depuis le dossier courant, puis celui de l'exécutable) qui contient l'en-tête.</summary>
    public static string HeaderPath()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
            {
                string include = Path.Combine(dir.FullName, "src", "RacingGame.Host.Native", "include");
                if (Directory.Exists(include)) return Path.Combine(dir.FullName, RelativePath.Replace('/', Path.DirectorySeparatorChar));
            }
        throw new DirectoryNotFoundException("Dossier src/RacingGame.Host.Native/include introuvable.");
    }

    public static void Write() => File.WriteAllText(HeaderPath(), Generate(), new UTF8Encoding(false));

    /// <summary>Vrai si le fichier suivi est celui que produit le générateur (fins de ligne ignorées).</summary>
    public static bool IsCurrent(string path) => File.Exists(path) && File.ReadAllText(path).Replace("\r\n", "\n") == Generate();
}
