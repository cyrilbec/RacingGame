using System.Reflection;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Surface de l'hôte (plan 22, prompt 18) : par réflexion, aucun type public ni membre public ou protégé de <c>RacingGame.Host</c> ne porte,
/// dans sa signature (champ, propriété, paramètre, retour, base, interface), un type de <c>Physics</c>, <c>Session</c> ou <c>Frontend</c>.
/// Exception unique, « plan 23 » : <see cref="ControlsService"/>, qui sort de la surface avec <c>HostControls</c>.
/// </summary>
internal static class FrontiereSurfaceScenarios
{
    private static readonly string[] Forbidden = ["RacingGame.Physics", "RacingGame.Session", "RacingGame.Frontend"];
    private static readonly Type[] Plan23 = [typeof(ControlsService)];
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    public static void Verify()
    {
        List<string> violations = [];
        foreach (Type type in typeof(GameHost).Assembly.GetExportedTypes())
        {
            if (Plan23.Contains(type)) continue;
            Check(type, "base", type.BaseType, violations);
            foreach (Type face in type.GetInterfaces()) Check(type, "interface", face, violations);
            foreach (FieldInfo f in type.GetFields(Declared).Where(f => f.IsPublic || f.IsFamily)) Check(type, f.Name, f.FieldType, violations);
            foreach (PropertyInfo p in type.GetProperties(Declared).Where(p => p.GetAccessors(true).Any(a => a.IsPublic || a.IsFamily)))
                Check(type, p.Name, p.PropertyType, violations);
            foreach (EventInfo e in type.GetEvents(Declared)) Check(type, e.Name, e.EventHandlerType, violations);
            foreach (MethodBase m in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)).Where(m => m.IsPublic || m.IsFamily))
            {
                if (m is MethodInfo info) Check(type, m.Name, info.ReturnType, violations);
                foreach (ParameterInfo parameter in m.GetParameters()) Check(type, $"{m.Name}({parameter.Name})", parameter.ParameterType, violations);
            }
        }
        if (violations.Count > 0)
            throw new InvalidOperationException($"{violations.Count} signature(s) publique(s) exposent Physics, Session ou Frontend : {string.Join(" ; ", violations.Distinct().Order(StringComparer.Ordinal).Take(60))}");
    }

    private static void Check(Type owner, string member, Type? type, List<string> violations)
    {
        if (type is null) return;
        string? leak = Leak(type);
        if (leak is not null) violations.Add($"{owner.Name}.{member} : {leak}");
    }

    private static string? Leak(Type type)
    {
        if (type.HasElementType) return Leak(type.GetElementType()!);
        if (Forbidden.Contains(type.Assembly.GetName().Name)) return type.FullName ?? type.Name;
        return type.IsGenericType ? type.GetGenericArguments().Select(Leak).FirstOrDefault(l => l is not null) : null;
    }
}
