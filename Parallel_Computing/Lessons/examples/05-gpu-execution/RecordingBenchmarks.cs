extern alias ThreadsLesson;
extern alias SimdLesson;

using System;
using BenchmarkDotNet.Attributes;
using ILGPU;
using ILGPU.Runtime;

public partial class RecordingBenchmarks : IDisposable
{
    private readonly ThreadsLesson::SensorBenchmarks threads = new();
    private readonly SimdLesson::SensorBenchmarks simd = new();
    private Context context;
    private Accelerator accelerator;

    [GlobalSetup]
    public void SetUp()
    {
        x = ThreadsLesson::SensorMap.Samples(Length, 17);
        y = ThreadsLesson::SensorMap.Samples(Length, 7);
        output = new float[Length];
        threads.UseRecording(x, y, output);
        simd.UseRecording(x, y, output);

        context = Context.CreateDefault();
        var device = Program.SelectGpu(context);
        Console.WriteLine($"Benchmark device: {device.Name} ({device.AcceleratorType})");
        accelerator = device.CreateAccelerator(context);
        stream = accelerator.DefaultStream;
        dx = stream.Allocate1D(x);
        dy = stream.Allocate1D(y);
        dz = stream.Allocate1D<float>(Length);
        GpuResident();
        Verify(dz.GetAsArray1D(), "Warm-up launch");
    }

    // These are the methods used in the Lesson 3 and 4 benchmarks.
    [Benchmark(Baseline = true)] public void Serial() => threads.Serial();
    [Benchmark] public void TwoThreads() => threads.TwoThreads();
    [Benchmark] public void ParallelForOne() => threads.ParallelForOne();
    [Benchmark] public void ParallelForTwo() => threads.ParallelForTwo();
    [Benchmark] public void ParallelForAvailable() => threads.ParallelForAvailable();
    [Benchmark] public void Chunk1() => threads.Chunk1();
    [Benchmark] public void Chunk64() => threads.Chunk64();
    [Benchmark] public void Chunk4096() => threads.Chunk4096();
    [Benchmark] public void Chunk5Million() => threads.Chunk5Million();
    [Benchmark] public void Simd() => simd.Simd();
    [Benchmark] public void TwoThreadsSimd() => simd.TwoThreadsSimd();

    public void CheckResults()
    {
        Action[] cpuMethods = [Serial, TwoThreads, ParallelForOne, ParallelForTwo,
            ParallelForAvailable, Chunk1, Chunk64, Chunk4096, Chunk5Million, Simd, TwoThreadsSimd];
        foreach (var method in cpuMethods)
        {
            Array.Fill(output, float.NaN);
            method();
            Verify(output, method.Method.Name);
        }

        Array.Fill(output, float.NaN);
        dz.CopyFromCPU(output);
        GpuResident();
        Verify(dz.GetAsArray1D(), nameof(GpuResident));

        dx.CopyFromCPU(output);
        dy.CopyFromCPU(output);
        dz.CopyFromCPU(output);
        GpuUploadThroughReadback();
        Verify(output, nameof(GpuUploadThroughReadback));
    }

    private void Verify(float[] actual, string method)
    {
        for (int i = 0; i < Length; i++)
            if (actual[i] != 2 * x[i] + y[i])
                throw new InvalidOperationException($"{method} failed at sample {i} of {Length}.");
    }

    [GlobalCleanup]
    public void Dispose()
    {
        dz?.Dispose();
        dy?.Dispose();
        dx?.Dispose();
        accelerator?.Dispose();
        context?.Dispose();
    }
}
