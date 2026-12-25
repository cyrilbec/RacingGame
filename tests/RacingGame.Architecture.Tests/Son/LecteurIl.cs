using System.Reflection;
using System.Reflection.Emit;

namespace RacingGame.Architecture.Tests;

/// <summary>Membres cités par le code compilé : ce qu'une méthode lit, écrit, appelle ou crée, sans dépendre de la mise en forme des sources.</summary>
internal static class LecteurIl
{
    private const BindingFlags Declares = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<int, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => (int)(ushort)c.Value);

    public static IEnumerable<MethodBase> Methodes(Type type) =>
        type.GetMethods(Declares).Cast<MethodBase>().Concat(type.GetConstructors(Declares));

    /// <summary>Le type et tous ceux qu'il contient, fermetures et machines à états comprises.</summary>
    public static IEnumerable<Type> AvecImbriques(Type type) =>
        type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).SelectMany(AvecImbriques).Prepend(type);

    public static IEnumerable<(OpCode Code, MemberInfo Membre)> Citations(MethodBase methode)
    {
        if (methode.GetMethodBody()?.GetILAsByteArray() is not { } il) yield break;
        Type[]? duType = methode.DeclaringType is { IsGenericType: true } t ? t.GetGenericArguments() : null;
        Type[]? deLaMethode = methode.IsGenericMethod ? methode.GetGenericArguments() : null;
        for (int i = 0; i < il.Length;)
        {
            int valeur = il[i++];
            if (valeur == 0xFE) valeur = 0xFE00 | il[i++];
            OpCode code = Codes[valeur];
            if (code.OperandType is OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineType or OperandType.InlineTok &&
                methode.Module.ResolveMember(BitConverter.ToInt32(il, i), duType, deLaMethode) is { } membre)
                yield return (code, membre);
            i += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i),
                _ => 4,
            };
        }
    }

    /// <summary>Types cités par une méthode : membres, signature et variables locales.</summary>
    public static IEnumerable<Type> TypesCites(MethodBase methode) =>
        Citations(methode).Select(c => c.Membre as Type ?? c.Membre.DeclaringType)
            .Concat(methode.GetParameters().Select(p => p.ParameterType))
            .Concat(methode.GetMethodBody()?.LocalVariables.Select(v => v.LocalType) ?? [])
            .OfType<Type>().SelectMany(Defaits);

    public static IEnumerable<Type> Defaits(Type type) =>
        type.HasElementType ? Defaits(type.GetElementType()!)
        : type.IsGenericType ? type.GetGenericArguments().SelectMany(Defaits).Prepend(type.GetGenericTypeDefinition()) : [type];
}
