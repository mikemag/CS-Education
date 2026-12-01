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

foreach (int length in new[] { 0, 1, 5, 63, 64, 65, 1_003, 4_097, 5_000_001 })
{
    var check = new SensorBenchmarks { Length = length };
    check.SetUp();
    check.CheckResults();
}
Console.WriteLine($"Checks passed. Available logical processors: {Environment.ProcessorCount}");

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

    // Ask what "no inlining" is and why it is here!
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
        UseRecording(SensorMap.Samples(Length, 17), SensorMap.Samples(Length, 7), new float[Length]);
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
    public void TwoThreads()
    {
        void TransformRange(int start, int end) =>
            SensorMap.TransformRange(x, y, z, a, start, end);

        int middle = z.Length / 2;
        var worker = new Thread(() => TransformRange(0, middle));
        worker.Start();
        TransformRange(middle, z.Length);
        worker.Join();
    }

    private readonly ParallelOptions one = new() { MaxDegreeOfParallelism = 1 };
    private readonly ParallelOptions two = new() { MaxDegreeOfParallelism = 2 };
    private readonly ParallelOptions available = new()
    {
        MaxDegreeOfParallelism = Environment.ProcessorCount
    };

    private void TransformWith(ParallelOptions options)
    {
        Parallel.For(0, z.Length, options, i => z[i] = a * x[i] + y[i]);
    }

    [Benchmark] public void ParallelForOne() => TransformWith(one);
    [Benchmark] public void ParallelForTwo() => TransformWith(two);
    [Benchmark] public void ParallelForAvailable() => TransformWith(available);

    private void TransformInChunks(int chunkSize)
    {
        int chunkCount = z.Length / chunkSize;
        if (z.Length % chunkSize != 0)
            chunkCount++;

        Parallel.For(0, chunkCount, two, chunk =>
        {
            int start = chunk * chunkSize;
            int count = Math.Min(chunkSize, z.Length - start);
            SensorMap.TransformRange(x, y, z, a, start, start + count);
        });
    }

    [Benchmark] public void Chunk1() => TransformInChunks(1);
    [Benchmark] public void Chunk64() => TransformInChunks(64);
    [Benchmark] public void Chunk4096() => TransformInChunks(4_096);
    [Benchmark] public void Chunk5Million() => TransformInChunks(5_000_000);

    public void CheckResults()
    {
        Serial();
        float[] expected = (float[])z.Clone();
        Action[] candidates = [
            TwoThreads, ParallelForOne, ParallelForTwo, ParallelForAvailable,
            Chunk1, Chunk64, Chunk4096, Chunk5Million
        ];
        foreach (Action candidate in candidates)
        {
            Array.Fill(z, float.NaN);
            candidate();
            for (int i = 0; i < z.Length; i++)
                if (z[i] != expected[i])
                    throw new Exception($"{candidate.Method.Name} failed at index {i} of {Length}.");
        }
    }
}
