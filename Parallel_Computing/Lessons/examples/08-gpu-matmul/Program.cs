using System;
using System.Diagnostics;
using System.Linq;
using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.OpenCL;

string mode = args.Length == 1 ? args[0] : "";
bool numericLesson = int.TryParse(mode, out int lastLesson) && lastLesson >= 8 && lastLesson <= 10;
if (!numericLesson && mode is not ("square" or "stride"))
{
    Console.Error.WriteLine("After -- choose square (3072 GPU chart), stride (K comparison), or a lesson number (8, 9, 10).");
    return 1;
}

using var context = Context.CreateDefault();
var backend = MultiplyOneOutput_CompiledKernel.GeneralAcceleratorType;
var gpu = context.Devices.FirstOrDefault(d => d.AcceleratorType == backend &&
    (d is not CLDevice cl || (cl.DeviceType & CLDeviceType.CL_DEVICE_TYPE_GPU) != 0))
    ?? throw new InvalidOperationException($"No {backend} GPU found. Check the Lesson 5 GPU setup.");
Console.WriteLine($"{gpu.Name} ({backend})");
using var accelerator = gpu.CreateAccelerator(context);

if (mode == "square")
{
    GpuComparisons.Square(accelerator);
    return 0;
}
if (mode == "stride")
{
    GpuComparisons.Stride(accelerator);
    return 0;
}

float[] a = [1, 2, 1, 0, 3, 4, 0, 1];
float[] b = [5, 6, 1, 7, 8, 2, 1, 2, 3, 3, 4, 5];
CheckCase(2, 4, 3, a, b, 2, Math.Min(lastLesson, 9), false);
if (lastLesson == 10)
    CheckCase(2, 4, 2, a, [5, 6, 7, 8, 1, 2, 3, 4], 2, 10, false);

const int M = 384, K = 256, N = 512;
var random = new Random(7);
CheckCase(M, K, N, GpuComparisons.Inputs(random, M * K), GpuComparisons.Inputs(random, K * N),
    16, lastLesson, true);
return 0;

void CheckCase(int M, int K, int N, float[] left, float[] right,
    int width, int through, bool measure)
{
    float[] expected = MatrixMath.Multiply(left, right, M, K, N);
    if (measure)
    {
        Report("CPU row, col, k", () => MatrixMath.Multiply(left, right, M, K, N), expected);
        Report("CPU row, k, col", () => MatrixMath.MultiplyAcrossColumns(left, right, M, K, N), expected);
        if (M > 50 && N > 87)
            Console.WriteLine($"C[50,87] = {expected[50 * N + 87]}");
    }
    var stream = accelerator.DefaultStream;
    using var da = stream.Allocate1D(left);
    using var db = stream.Allocate1D(right);
    for (int lesson = 8; lesson <= through; lesson++)
    {
        MatrixKernel kernel = lesson switch
        {
            8 => MatrixKernel.AcrossRow,
            9 => MatrixKernel.DownColumn,
            10 => MatrixKernel.Tiled,
            _ => throw new ArgumentOutOfRangeException(nameof(lesson))
        };
        string mapping = kernel switch
        {
            MatrixKernel.AcrossRow => "across a row",
            MatrixKernel.DownColumn => "down a column",
            _ => "shared tiles"
        };
        var unwritten = new float[expected.Length];
        Array.Fill(unwritten, float.NaN);
        using var dc = stream.Allocate1D(unwritten);
        void Run() => MatrixKernels.Launch(stream, kernel, width, M, K, N,
            da.View, db.View, dc.View);
        Run();
        stream.Synchronize();
        float[] actual = dc.GetAsArray1D();
        for (int i = 0; i < actual.Length; i++)
            if (actual[i] != expected[i])
                throw new Exception($"Lesson {lesson}, C[{i / N},{i % N}]: expected {expected[i]}, got {actual[i]}.");

        Console.WriteLine($"Lesson {lesson}: verified {M} x {N} outputs (K = {K}).");
        if (!measure)
        {
            for (int r = 0; r < M; r++)
                Console.WriteLine(string.Join("  ", actual.AsSpan(r * N, N).ToArray()));
            continue;
        }

        float[] HostToHost()
        {
            using var input = stream.Allocate1D(left);
            using var weights = stream.Allocate1D(right);
            using var output = stream.Allocate1D<float>(M * N);
            MatrixKernels.Launch(stream, kernel, width, M, K, N,
                input.View, weights.View, output.View);
            stream.Synchronize();
            return output.GetAsArray1D();
        }

        Report($"GPU lesson {lesson} ({mapping}), host to host", HostToHost, expected);
        double residentMs = MedianMilliseconds(() =>
        {
            Run();
            stream.Synchronize();
        });
        Console.WriteLine($"GPU lesson {lesson} ({mapping}), resident: {residentMs:F3} ms");
    }
}

static void Report(string label, Func<float[]> multiply, float[] expected)
{
    float[] result = [];
    double time = MedianMilliseconds(() => { result = multiply(); });
    if (!result.SequenceEqual(expected))
        throw new Exception($"{label}: product differs from serial reference.");
    Console.WriteLine($"{label}: {time:F3} ms");
}

static double MedianMilliseconds(Action operation)
{
    for (int warmup = 0; warmup < 3; warmup++)
        operation();
    var times = new double[15];
    for (int i = 0; i < times.Length; i++)
    {
        long start = Stopwatch.GetTimestamp();
        operation();
        times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
    Array.Sort(times);
    return times[times.Length / 2];
}
