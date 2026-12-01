using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using ILGPU.Runtime.ROCm;

namespace ROCm;

internal sealed partial class Stamp_CompiledKernel
{
    internal static string Processor(ROCmDevice device) =>
        ROCmAcceleratorCapabilities.GetProcessorName(device.Architecture);

    internal static bool HasImage(ROCmDevice device) =>
        typeof(Stamp_CompiledKernel).Assembly.GetManifestResourceInfo(
            $"ROCm.{Processor(device)}.hsaco") != null;

    public override ReadOnlyMemory<byte> GetCompiledBinary()
    {
        var name = $"ROCm.{TargetArchitecture}.hsaco";
        using var image = typeof(Stamp_CompiledKernel).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException("Missing AMD code object", name);
        byte[] bytes = new byte[checked((int)image.Length)];
        image.ReadExactly(bytes);
        return bytes;
    }
}

// Some driver installations expose HIP only under a versioned library name.
internal static class HipRuntime
{
    internal static void EnableVersionedLibraries()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            return;

        var driver = new Lazy<IntPtr>(LoadDriver);
        AssemblyLoadContext.Default.ResolvingUnmanagedDll += (assembly, name) =>
            assembly == typeof(ROCmDevice).Assembly && name == "amdhip64"
                ? driver.Value : IntPtr.Zero;
    }

    private static IntPtr LoadDriver()
    {
        foreach (var major in new[] { 7, 6 })
        {
            string library = OperatingSystem.IsWindows()
                ? Path.Combine(Environment.SystemDirectory, $"amdhip64_{major}.dll")
                : $"libamdhip64.so.{major}";
            if (NativeLibrary.TryLoad(library, out var handle))
                return handle;
        }
        return IntPtr.Zero;
    }
}
