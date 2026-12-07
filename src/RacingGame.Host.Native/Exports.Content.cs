using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Exports de description de scène (API 15) : sans hôte, JSON UTF-8.</summary>
internal static unsafe partial class Exports
{
    /// <summary>Miroir de <c>rg_blob</c> (rg_host.h).</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct RgBlob
    {
        public byte* Data;
        public int Length;
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_content_describe_stage", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ContentDescribeStage(byte* contentDir, byte* stageId, RgBlob* output) =>
        Describe(contentDir, stageId, output, (descriptions, root, id) => SceneDescriptionJson.Stage(descriptions.Stage(root, id), descriptions.FamilyName));

    [UnmanagedCallersOnly(EntryPoint = "rg_content_describe_vehicle", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ContentDescribeVehicle(byte* contentDir, byte* vehicleId, RgBlob* output) =>
        Describe(contentDir, vehicleId, output, (descriptions, root, id) => SceneDescriptionJson.Vehicle(descriptions.Vehicle(root, id)));

    [UnmanagedCallersOnly(EntryPoint = "rg_content_free", CallConvs = [typeof(CallConvCdecl)])]
    internal static void ContentFree(RgBlob* blob)
    {
        if (blob == null) return;
        NativeMemory.Free(blob->Data);
        blob->Data = null;
        blob->Length = 0;
    }

    /// <summary>Sans hôte : ni verrou du dossier utilisateur, ni thread ; la sortie reste vide en cas d'échec.</summary>
    private static int Describe(byte* contentDir, byte* id, RgBlob* output, Func<IHostDescriptions, string, string, byte[]> describe)
    {
        try
        {
            if (contentDir == null || id == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "argument nul.");
            *output = default;
            IHostFactory factory = NativeHostFactory.Current;
            byte[] json = describe(factory.Descriptions, Marshal.PtrToStringUTF8((nint)contentDir)!, Marshal.PtrToStringUTF8((nint)id)!);
            byte* data = (byte*)NativeMemory.Alloc((nuint)Math.Max(json.Length, 1));
            Marshal.Copy(json, 0, (nint)data, json.Length);
            output->Data = data;
            output->Length = json.Length;
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
