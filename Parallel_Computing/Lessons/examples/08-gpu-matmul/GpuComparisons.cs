using System;
using System.Diagnostics;
using ILGPU.Runtime;

static class GpuComparisons
{
    static readonly string[] KernelNames = ["Rows first", "Columns first", "Shared tiles"];

    public static float[] Inputs(Random random, int length)
    {
        var values = new float[length];
        for (int i = 0; i < length; i++)
            values[i] = random.Next(-3, 4);
        return values;
    }

    public static void Square(Accelerator accelerator)
    {
        const int size = 3072;
        var random = new Random(7);
        var a = Inputs(random, size * size);
        var b = Inputs(random, size * size);
        Measure(accelerator, size, size, size, a, b, kernelCount: 3);
    }

    public static void Stride(Accelerator accelerator)
    {
        const int m = 2048, n = 2048, shortK = 2048, longK = 2064;
        var random = new Random(7);
        var wideA = Inputs(random, m * longK);
        var tallB = Inputs(random, longK * n);

        // Pack the same first 2048 features of each example into shorter rows.
        var shortA = new float[m * shortK];
        for (int row = 0; row < m; row++)
            Array.Copy(wideA, row * longK, shortA, row * shortK, shortK);
        var shortB = tallB[..(shortK * n)];

        var before = Measure(accelerator, m, n, shortK, shortA, shortB, kernelCount: 2);
        var after = Measure(accelerator, m, n, longK, wideA, tallB, kernelCount: 2);
        Console.WriteLine("Time at K=2064 divided by time at K=2048 (above 1 means longer):");
        for (int i = 0; i < before.Length; i++)
            Console.WriteLine($"  {KernelNames[i],-14} {after[i] / before[i]:F2}x");
    }

    static double[] Measure(Accelerator accelerator, int m, int n, int K,
        float[] a, float[] b, int kernelCount)
    {
        const int width = 16, warmups = 3, rounds = 9;
        var stream = accelerator.DefaultStream;
        using var da = stream.Allocate1D(a);
        using var db = stream.Allocate1D(b);
        using var dc = stream.Allocate1D<float>(m * n);
        void Run(int kernel)
        {
            MatrixKernels.Launch(stream, 8 + kernel, width, m, n, K, da.View, db.View, dc.View);
            stream.Synchronize();
        }

        Console.WriteLine($"M={m}, N={n}, K={K}, tile={width} x {width}");
        var unwritten = new float[m * n];
        Array.Fill(unwritten, float.NaN);
        float[] baseline = [];
        for (int kernel = 0; kernel < kernelCount; kernel++)
        {
            dc.CopyFromCPU(unwritten);
            Run(kernel);
            var output = dc.GetAsArray1D();
            if (Array.Exists(output, float.IsNaN))
                throw new Exception($"{KernelNames[kernel]} left an unwritten or invalid output.");
            if (kernel == 0)
                baseline = output;
            else if (!output.AsSpan().SequenceEqual(baseline))
                throw new Exception($"{KernelNames[kernel]} differs from Rows first.");
        }

        // Check both corners and 64 reproducible samples without timing a full CPU multiply.
        var sample = new Random(29);
        for (int i = 0; i < 66; i++)
        {
            int offset = i switch
            {
                0 => 0,
                1 => baseline.Length - 1,
                _ => sample.Next(baseline.Length),
            };
            int row = offset / n, col = offset % n;
            float sum = 0;
            for (int k = 0; k < K; k++)
                sum += a[row * K + k] * b[k * n + col];
            if (baseline[offset] != sum)
                throw new Exception($"CPU check failed at C[{row},{col}].");
        }
        Console.WriteLine($"Kernels agree on {baseline.Length:N0} outputs; 66 CPU spot checks passed.");

        var samples = new double[kernelCount][];
        for (int kernel = 0; kernel < kernelCount; kernel++)
            samples[kernel] = new double[rounds];
        for (int round = 0; round < warmups + rounds; round++)
        {
            // Rotate the first kernel so one version does not always run first.
            for (int slot = 0; slot < kernelCount; slot++)
            {
                int kernel = (round + slot) % kernelCount;
                long start = Stopwatch.GetTimestamp();
                Run(kernel);
                double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (round >= warmups)
                    samples[kernel][round - warmups] = elapsed;
            }
        }

        var medians = new double[kernelCount];
        Console.WriteLine("GPU resident         Median ms    GFLOP/s    Speedup vs rows first");
        for (int kernel = 0; kernel < kernelCount; kernel++)
        {
            double[] times = samples[kernel];
            Array.Sort(times);
            double ms = times[rounds / 2];
            medians[kernel] = ms;
            double gflops = 2.0 * m * n * K / (ms * 1_000_000);
            Console.WriteLine($"{KernelNames[kernel],-18} {ms,10:F2} {gflops,10:F0} {medians[0] / ms,13:F2}x");
        }
        return medians;
    }
}
