using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

var samples = Vector128.Create(12f, 3f, 1f, 18f);
Show("Original samples", samples);

var halvesSwapped = Vector128.Shuffle(samples, Vector128.Create(2, 3, 0, 1));
Show("Swap halves", halvesSwapped);
var winners = Vector128.Max(samples, halvesSwapped);
Show("Larger of each pair", winners);

Console.WriteLine();
Show("Winners from the first round", winners);
var neighborsSwapped = Vector128.Shuffle(winners, Vector128.Create(1, 0, 3, 2));
Show("Swap neighbors", neighborsSwapped);
var finalWinners = Vector128.Max(winners, neighborsSwapped);
Show("Larger of each pair", finalWinners);

Console.WriteLine($"Maximum in lane 0 = {finalWinners[0]}");

ReduceEightSamples();

Console.WriteLine();
var sensorSamples = Vector128.Create(12f, -3f, 18f, -1f);
Show("Sensor samples", sensorSamples);
var zero = Vector128<float>.Zero;
var faulty = Vector128.LessThan(sensorSamples, zero);
ShowMask("Faulty samples?", faulty);
var corrected = Vector128.ConditionalSelect(faulty, zero, sensorSamples);
Show("After select", corrected);

GatherMarkedSamples();
AverageByteSamples();
CompareAddInstructions();

static void Show<T>(string label, Vector128<T> lanes) where T : struct
{
    Console.WriteLine($"{label,-28} [{lanes[0]}, {lanes[1]}, {lanes[2]}, {lanes[3]}]");
}

static void ShowMask(string label, Vector128<float> mask)
{
    // A true lane has all its bits set. Show those bits as true or false.
    var bits = mask.AsInt32();
    var labels = new string[Vector128<int>.Count];
    for (int lane = 0; lane < labels.Length; lane++)
        labels[lane] = bits[lane] == 0 ? "false" : "true";
    Console.WriteLine($"{label,-28} [{string.Join(", ", labels)}]");
}

static void ReduceEightSamples()
{
    Console.WriteLine();
    var samples = Vector256.Create(12f, 3f, 1f, 18f, 5f, 9f, 2f, 24f);
    Console.WriteLine($"Eight samples                {samples}");
    var halvesSwapped = Vector256.Shuffle(samples, Vector256.Create(4, 5, 6, 7, 0, 1, 2, 3));
    var pairWinners = Vector256.Max(samples, halvesSwapped);
    Console.WriteLine($"Winners at distance 4        {pairWinners}");
    var quartersSwapped = Vector256.Shuffle(pairWinners, Vector256.Create(2, 3, 0, 1, 6, 7, 4, 5));
    var fourSampleWinners = Vector256.Max(pairWinners, quartersSwapped);
    Console.WriteLine($"Winners at distance 2        {fourSampleWinners}");
    var neighborsSwapped = Vector256.Shuffle(fourSampleWinners, Vector256.Create(1, 0, 3, 2, 5, 4, 7, 6));
    var allEight = Vector256.Max(fourSampleWinners, neighborsSwapped);
    Console.WriteLine($"Winners at distance 1        {allEight}");
    Console.WriteLine($"Maximum of eight in lane 0 = {allEight[0]}");
}

static void GatherMarkedSamples()
{
    Console.WriteLine();
    float[] recording = [18, 19.5f, 21, 23, 22.5f, 20, 19, 18.5f];
    Console.WriteLine($"Temperatures in recording    [{string.Join(", ", recording)}]");
    Show("First four samples", Vector128.Create(recording, 0));

    var indices = Vector128.Create(1, 3, 4, 7);
    Show("Marked sample indices", indices);
    Console.WriteLine(Avx2.IsSupported ? "Gather using AVX2" : "Gather using indexed reads");
    var gathered = GatherFour(recording, indices);
    float[] markedSamples = new float[4];
    gathered.CopyTo(markedSamples);
    Console.WriteLine($"Gathered samples             [{string.Join(", ", markedSamples)}]");
}

static unsafe Vector128<float> GatherFour(float[] recording, Vector128<int> indices)
{
    if (Avx2.IsSupported)
    {
        // A hardware gather uses a pointer, so check the indices before it reads memory.
        for (int lane = 0; lane < Vector128<int>.Count; lane++)
            if (indices[lane] < 0 || indices[lane] >= recording.Length)
                throw new ArgumentOutOfRangeException(nameof(indices));
        // Scale each array index by the size of a float to get a byte offset.
        fixed (float* start = recording)
            return Avx2.GatherVector128(start, indices, sizeof(float));
    }
    return Vector128.Create(recording[indices[0]], recording[indices[1]], recording[indices[2]], recording[indices[3]]);
}

static void AverageByteSamples()
{
    Console.WriteLine();
    var firstSensor = Vector128.Create((byte)200);
    var secondSensor = Vector128.Create((byte)100);
    var byteSums = firstSensor + secondSensor;
    Console.WriteLine($"Byte sum, lane 0             {firstSensor[0]} + {secondSensor[0]} wraps to {byteSums[0]}");
    Console.WriteLine($"Average after wraparound     {byteSums[0] / 2}");

    var (firstLow, firstHigh) = Vector128.Widen(firstSensor);
    var (secondLow, secondHigh) = Vector128.Widen(secondSensor);
    var lowSums = firstLow + secondLow;
    var highSums = firstHigh + secondHigh;
    Console.WriteLine($"Widened sum, lane 0          {lowSums[0]}");
    // Shift unsigned sums right by one to divide by two and round down.
    var averages = Vector128.Narrow(lowSums >> 1, highSums >> 1);
    Console.WriteLine($"Average stored as a byte     {averages[0]}");
}

static void CompareAddInstructions()
{
    Console.WriteLine();
    var leftEight = Vector256.Create(1f, 2f, 3f, 4f, 1f, 2f, 3f, 4f);
    var rightEight = Vector256.Create(10f, 20f, 30f, 40f, 10f, 20f, 30f, 40f);
    Console.WriteLine($"Avx.IsSupported = {Avx.IsSupported}");
    Console.WriteLine($"Eight-lane add               {AddEight(leftEight, rightEight)}");

    var oldValues = Vector512.Create(leftEight, leftEight);
    var increments = Vector512.Create(rightEight, rightEight);
    var sums = Avx512F.IsSupported ? Avx512F.Add(oldValues, increments) : oldValues + increments;
    var update = Vector512.GreaterThan(oldValues, Vector512.Create(2f));
    var selected = Vector512.ConditionalSelect(update, sums, oldValues);
    Console.WriteLine($"Avx512F.IsSupported = {Avx512F.IsSupported}");
    Console.WriteLine($"All sums                     {sums}");
    Console.WriteLine($"Update where old value > 2   {selected}");
}

// Keep the add visible as its own method in a JIT disassembly listing.
[MethodImpl(MethodImplOptions.NoInlining)]
static Vector256<float> AddEight(Vector256<float> left, Vector256<float> right)
{
    if (Avx.IsSupported)
        return Avx.Add(left, right);
    return left + right;
}
