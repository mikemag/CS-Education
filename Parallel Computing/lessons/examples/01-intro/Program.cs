using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

const int sampleLength = 100_003;
float[] x = SensorMap.Readings(sampleLength, 17);
float[] y = SensorMap.Readings(sampleLength, 7);
float[] z = new float[sampleLength];
Array.Fill(z, float.NaN);
SensorMap.TransformRange(x, y, z, 2, 0, sampleLength);
for (int i = 0; i < sampleLength; i++)
    if (z[i] != 2 * (i % 17) + i % 7)
        throw new Exception($"Incorrect reading at index {i}.");
Console.WriteLine($"Verified {sampleLength:N0} readings.");

BenchmarkSwitcher.FromTypes([typeof(SensorBenchmarks)]).Run(args);

public static class SensorMap
{
    public static float[] Readings(int length, int period)
    {
        var readings = new float[length];
        for (int i = 0; i < readings.Length; i++)
            readings[i] = i % period;
        return readings;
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
        x = SensorMap.Readings(Length, 17);
        y = SensorMap.Readings(Length, 7);
        z = new float[Length];
    }

    [Benchmark(Baseline = true)]
    public void Serial() => SensorMap.TransformRange(x, y, z, a, 0, Length);
}
