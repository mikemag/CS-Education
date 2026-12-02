using System;
using System.Linq;
using BenchmarkDotNet.Running;
using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.OpenCL;

if (args.Contains("--cpu"))
{
    Console.Error.WriteLine("Lesson 5 requires a GPU. Use the GPU verifier for a CPU check.");
    return 1;
}

using var context = Context.CreateDefault();
var gpu = SelectGpu(context);
Console.WriteLine($"Running on {gpu.Name} ({gpu.AcceleratorType})");
using (var accelerator = gpu.CreateAccelerator(context))
{
    SensorKernels.RunRecording(accelerator, 67);
    SensorKernels.RunRecording(accelerator, 1_000_000);
}

if (args.Length == 0)
    return 0;

foreach (int length in new[] { 100, 100_000, 10_000_000 })
{
    using var check = new RecordingBenchmarks { Length = length };
    check.SetUp();
    check.CheckResults();
    Console.WriteLine($"Verified {length:N0} samples for every method.");
}

// BenchmarkDotNet rebuilds the lesson in a worker process. Use the same backend there.
Environment.SetEnvironmentVariable("ILGPUBackend", gpu.AcceleratorType.ToString());
var summaries = BenchmarkSwitcher.FromTypes([typeof(RecordingBenchmarks)]).Run(args);
return summaries.Any(s => s.HasCriticalValidationErrors || s.Reports.Any(r => !r.Success)) ? 1 : 0;

partial class Program
{
    internal static Device SelectGpu(Context context)
    {
        // ILGPUC records the target in the generated kernel.
        var backend = MyMap_CompiledKernel.GeneralAcceleratorType;
        return context.Devices.FirstOrDefault(d => d.AcceleratorType == backend &&
            (d is not CLDevice cl || (cl.DeviceType & CLDeviceType.CL_DEVICE_TYPE_GPU) != 0))
            ?? throw new InvalidOperationException(
                $"No {backend} GPU found. Run the GPU verifier to identify a working backend, then build Lesson 5 for that backend.");
    }
}
