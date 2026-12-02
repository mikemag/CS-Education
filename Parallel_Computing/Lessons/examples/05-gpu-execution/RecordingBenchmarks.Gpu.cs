using BenchmarkDotNet.Attributes;
using ILGPU;
using ILGPU.Runtime;
using static SensorKernels;

public partial class RecordingBenchmarks
{
    [Params(100, 100_000, 10_000_000)]
    public int Length { get; set; }

    private float[] x, y, output;
    private AcceleratorStream stream;
    private MemoryBuffer1D<float, Stride1D.Dense> dx, dy, dz;

    [Benchmark]
    public void GpuResident()
    {
        stream.Launch((Index1D)Length, index => Map(index, dx.View, dy.View, dz.View, 2f));
        stream.Synchronize();
    }

    [Benchmark]
    public void GpuUploadThroughReadback()
    {
        dx.CopyFromCPU(x);
        dy.CopyFromCPU(y);
        stream.Launch((Index1D)Length, index => Map(index, dx.View, dy.View, dz.View, 2f));
        stream.Synchronize();
        dz.CopyToCPU(output);
    }
}
