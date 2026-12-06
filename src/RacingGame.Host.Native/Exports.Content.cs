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
        Describe(contentDir, stageId, output, (descriptions, content, id) => SceneDescriptionJson.Stage(descriptions.Stage(content, id), descriptions.FamilyName));

    [UnmanagedCallersOnly(EntryPoint = "rg_content_describe_vehicle", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ContentDescribeVehicle(byte* contentDir, byte* vehicleId, RgBlob* output) =>
        Describe(contentDir, vehicleId, output, (descriptions, content, id) => SceneDescriptionJson.Vehicle(descriptions.Vehicle(content, id)));

    [UnmanagedCallersOnly(EntryPoint = "rg_content_free", CallConvs = [typeof(CallConvCdecl)])]
    internal static void ContentFree(RgBlob* blob)
    {
        if (blob == null) return;
        NativeMemory.Free(blob->Data);
        blob->Data = null;
        blob->Length = 0;
    }

    /// <summary>Sans hôte : ni verrou du dossier utilisateur, ni thread ; la sortie reste vide en cas d'échec.</summary>
    private static int Describe(byte* contentDir, byte* id, RgBlob* output, Func<IHostDescriptions, IContentSource, string, byte[]> describe)
    {
        try
        {
            if (contentDir == null || id == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "argument nul.");
            *output = default;
            IHostFactory factory = NativeHostFactory.Current;
            IContentSource content = factory.UserData.OpenDiskContent(Marshal.PtrToStringUTF8((nint)contentDir)!, Path.GetTempPath(), HostEngine.Godot);
            byte[] json = describe(factory.Descriptions, content, Marshal.PtrToStringUTF8((nint)id)!);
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
