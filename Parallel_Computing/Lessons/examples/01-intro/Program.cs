using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

const int sampleLength = 100_003;
float[] x = SensorMap.Samples(sampleLength, 17);
float[] y = SensorMap.Samples(sampleLength, 7);
float[] z = new float[sampleLength];
Array.Fill(z, float.NaN);
SensorMap.TransformRange(x, y, z, 2, 0, sampleLength);
for (int i = 0; i < sampleLength; i++)
    if (z[i] != 2 * (i % 17) + i % 7)
        throw new Exception($"Incorrect sample at index {i}.");
Console.WriteLine($"Verified {sampleLength:N0} samples.");

BenchmarkSwitcher.FromTypes([typeof(SensorBenchmarks)]).Run(args);

public static class SensorMap
{
    public static float[] Samples(int length, int period)
    {
        var samples = new float[length];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = i % period;
        return samples;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void TransformRange(float[] x, float[] y, float[] z,
                                      float a, int start, int end)
    {
        for (int i = start; i < end; i++)
            z[i] = a * x[i] + y[i];
    }
}

public class SensorBenchmarks
{
    [Params(100, 100_000, 10_000_000)]
    public int Length { get; set; }

    private float[] x = [];
    private float[] y = [];
    private float[] z = [];
    private const float a = 2;

    [GlobalSetup]
    public void SetUp()
    {
        x = SensorMap.Samples(Length, 17);
        y = SensorMap.Samples(Length, 7);
        z = new float[Length];
    }

    [Benchmark(Baseline = true)]
    public void Serial() => SensorMap.TransformRange(x, y, z, a, 0, Length);
}
