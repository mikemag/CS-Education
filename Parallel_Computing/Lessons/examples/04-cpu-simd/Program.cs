using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;
using System.Runtime.Intrinsics;

int width = Vector<float>.Count;
Console.WriteLine($"Floats per vector: {width}. Hardware acceleration: {Vector.IsHardwareAccelerated}.");
// Give one worker an interior range. A neighboring worker could otherwise hide an extra store.
int start = 2;
int end = start + width + 1;
float[] x = new float[4 * width];
float[] y = new float[4 * width];
float[] z = new float[4 * width];
Array.Fill(z, float.NaN);
for (int i = 0; i < x.Length; i++)
{
    x[i] = i;
    y[i] = 1;
}
SensorMap.VectorRange(x, y, z, 2, start, end);
for (int i = 0; i < z.Length; i++)
{
    if (i >= start && i < end)
    {
        if (z[i] != 2 * i + 1)
            throw new Exception($"Wrong result at index {i} in [{start}, {end}).");
    }
    else if (!float.IsNaN(z[i]))
        throw new Exception($"Wrote outside [{start}, {end}) at index {i}.");
}

foreach (int length in new[] { 0, 1, width - 1, width, width + 1, 2 * width + 2, 1_003 })
{
    var check = new SensorBenchmarks { Length = length };
    check.SetUp();
    check.CheckResults();
}
Console.WriteLine("Range and benchmark checks passed.");

var left = Vector128.Create(1f, 2f, 3f, 4f);
var right = Vector128.Create(10f, 20f, 30f, 40f);
var sum = AddFour(left, right);
if (sum != Vector128.Create(11f, 22f, 33f, 44f))
    throw new Exception("Four-lane addition failed.");
Console.WriteLine(sum);
BenchmarkSwitcher.FromTypes([typeof(SensorBenchmarks)]).Run(args);

static Vector128<float> AddFour(Vector128<float> left, Vector128<float> right)
{
    if (Sse.IsSupported)
        return Sse.Add(left, right);
    if (AdvSimd.IsSupported)
        return AdvSimd.Add(left, right);
    return left + right;
}

public static class SensorMap
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void TransformRange(float[] x, float[] y, float[] z,
                                      float a, int start, int end)
    {
        for (int i = start; i < end; i++)
            z[i] = a * x[i] + y[i];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void VectorRange(float[] x, float[] y, float[] z,
                                   float a, int start, int end)
    {
        int width = Vector<float>.Count;
        var scale = new Vector<float>(a);
        int i = start;
        for (; i <= end - width; i += width)
        {
            var vx = new Vector<float>(x, i);
            var vy = new Vector<float>(y, i);
            (scale * vx + vy).CopyTo(z, i);
        }
        for (; i < end; i++)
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
        UseRecording(new float[Length], new float[Length], new float[Length]);
        for (int i = 0; i < Length; i++)
        {
            x[i] = i % 17;
            y[i] = i % 7;
        }
    }

    public void UseRecording(float[] first, float[] second, float[] output)
    {
        x = first;
        y = second;
        z = output;
        Length = output.Length;
    }

    [Benchmark(Baseline = true)]
    public void Serial() => SensorMap.TransformRange(x, y, z, a, 0, Length);

    [Benchmark]
    public void Simd() => SensorMap.VectorRange(x, y, z, a, 0, Length);

    [Benchmark]
    public void TwoThreads()
    {
        int middle = Length / 2;
        var worker = new Thread(() => SensorMap.TransformRange(x, y, z, a, 0, middle));
        worker.Start();
        SensorMap.TransformRange(x, y, z, a, middle, Length);
        worker.Join();
    }

    [Benchmark]
    public void TwoThreadsSimd()
    {
        int middle = Length / 2;
        var worker = new Thread(() => SensorMap.VectorRange(x, y, z, a, 0, middle));
        worker.Start();
        SensorMap.VectorRange(x, y, z, a, middle, Length);
        worker.Join();
    }

    public void CheckResults()
    {
        Serial();
        float[] expected = (float[])z.Clone();
        foreach (Action run in new Action[] { Simd, TwoThreads, TwoThreadsSimd })
        {
            Array.Fill(z, float.NaN);
            run();
            for (int i = 0; i < z.Length; i++)
                if (z[i] != expected[i])
                    throw new Exception($"{run.Method.Name} failed at index {i} of {Length}.");
        }
    }
}
