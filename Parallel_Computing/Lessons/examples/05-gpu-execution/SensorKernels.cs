using System;
using ILGPU;
using ILGPU.Runtime;

static class SensorKernels
{
    public static void RunRecording(Accelerator accelerator, int length)
    {
        var x = new float[length];
        var y = new float[length];
        for (int i = 0; i < length; i++)
        {
            x[i] = i % 17;
            y[i] = i % 7;
        }

        var stream = accelerator.DefaultStream;
        using var dx = stream.Allocate1D(x);
        using var dy = stream.Allocate1D(y);
        var unwritten = new float[length];
        Array.Fill(unwritten, float.NaN);
        using var dz = stream.Allocate1D(unwritten);

        const int threadsPerBlock = 64;
        int blocks = (length + threadsPerBlock - 1) / threadsPerBlock;
        var config = new KernelConfig(blocks, threadsPerBlock);
        Console.WriteLine($"{length} samples, {blocks} blocks of {threadsPerBlock} threads.");
        stream.Launch(in config, _ => MyMap(dx.View, dy.View, dz.View, length, 2f));
        stream.Synchronize();

        float[] result = dz.GetAsArray1D();
        for (int i = 0; i < length; i++)
        {
            float expected = 2 * x[i] + y[i];
            if (result[i] != expected)
                throw new Exception($"Sample {i}: expected {expected}, got {result[i]}.");
        }
        Console.WriteLine($"Verified {length} samples. Last result: {result[^1]}.");
    }

    static void MyMap(
        ArrayView1D<float, Stride1D.Dense> x,
        ArrayView1D<float, Stride1D.Dense> y,
        ArrayView1D<float, Stride1D.Dense> z, int length, float scale)
    {
        long i = Grid.Index * Group.Dimension + Group.Index;
        if (i < length)
            z[i] = scale * x[i] + y[i];
    }

    internal static void Map(
        Index1D index,
        ArrayView1D<float, Stride1D.Dense> x,
        ArrayView1D<float, Stride1D.Dense> y,
        ArrayView1D<float, Stride1D.Dense> z, float scale)
    {
        z[index] = scale * x[index] + y[index];
    }
}
