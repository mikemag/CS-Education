# Lesson programs

Each directory is a complete console project. Open its `Program.cs` to read the solution. Use the .NET 10 SDK to build
the whole solution and run commands from the example's own directory so it can find its project file.

When extending an example, use ordinary loops for data generation, transforms and result checks so each pass over the
data is visible.

In Rider, choose **File → Open** and select [LessonExamples.sln](LessonExamples.sln) to load all the lesson projects.
Choose **Debug** to step through the examples or **Release** to run the benchmarks.

| Lesson | Program                                                                                                                                  | Sample output                                                   |
|--------|------------------------------------------------------------------------------------------------------------------------------------------|-----------------------------------------------------------------|
| 1      | [Serial sensor map and benchmark](01-intro/Program.cs)                                                                                   | [Checks and benchmark results](01-intro/sample-output.md)       |
| 2      | Reuse Lesson 1 to [inspect the serial loop’s assembly](../02-processor-basics.md#get-the-assembly-on-your-machine)                       | [Serial assembly](01-intro/sample-serial-asm.txt)               |
| 3      | [CPU threads, per-element loops and chunks](03-cpu-threads/Program.cs)                                                                   | [Checks and benchmark results](03-cpu-threads/sample-output.md) |
| 4      | [SIMD, scalar tails and two-worker ranges](04-cpu-simd/Program.cs)                                                                       | [Checks and benchmark results](04-cpu-simd/sample-output.md)    |
| 4B     | [Trace reductions, masks, gathers, and widening](04b-advanced-simd/Program.cs)                                                           | [Console output](04b-advanced-simd/sample-output.md)            |
| 5      | [Write a GPU kernel](05-gpu-execution/Program.cs) and [compare it with the CPU implementations](05-gpu-execution/RecordingBenchmarks.cs) | [All 39 benchmark cases](05-gpu-execution/benchmark-results.md) |
| 7 | [Two CPU loop orders](07-matmul/Program.cs) | [Run the 3,072-square GPU chart](../07-matrix-multiplication.md) |
| 8–10 | [Three GPU matrix kernels](08-gpu-matmul/MatrixKernels.cs) | [Rectangular NN example](../08-gpu-matrix-product.md#run-the-comparison) · [Run the K-stride experiment](../09-gpu-neighboring-threads.md#change-the-length-of-a-row) |

The sample reports come from full .NET 10 Release runs on an Apple M4 Max. The benchmark projects ran one at a time at
normal process priority.

For Lessons 1, 3 and 4, try `dotnet run -c Release -- --job Dry --filter "*"` to check every case. Choose a Short or
full run according to the question you're asking. [Lesson 1 benchmark guide](../01-intro.md#choose-a-benchmark-run)

For Lesson 4B, run `dotnet run -c Release` to follow the sample reductions, gather marked temperatures, and average
byte-sized samples. The hardware examples print support flags for your CPU.

## Run Lesson 5 on your GPU

Open [Program.cs](05-gpu-execution/Program.cs) to follow the exercise from device selection to the answer
check. [SensorKernels.cs](05-gpu-execution/SensorKernels.cs) contains both kernels and the 67-sample and million-sample
exercise. The two [GPU benchmark methods](05-gpu-execution/RecordingBenchmarks.Gpu.cs) show exactly what each timing
includes. From that directory, use the .NET 10 SDK and build for one backend.

| GPU backend              | Local tools                                                                                                                                                                                                                                                                   | Run the exercise                               |
|--------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------------------------------------------|
| Metal on macOS (default) | Xcode with the [Metal toolchain](https://developer.apple.com/documentation/xcode/downloading-and-installing-additional-xcode-components). Check that `xcrun -sdk macosx metal --version` and `xcrun -sdk macosx --find metallib` work.                                        | `dotnet run -c Release`                        |
| CUDA on NVIDIA           | CUDA Toolkit with `nvcc` and its supported host compiler. See NVIDIA’s installation guide for [Windows](https://docs.nvidia.com/cuda/cuda-installation-guide-microsoft-windows/index.html) or [Linux](https://docs.nvidia.com/cuda/cuda-installation-guide-linux/index.html). | `dotnet run -c Release -p:ILGPUBackend=Cuda`   |
| OpenCL on a GPU          | Vendor GPU driver with an OpenCL 1.2 compiler. The driver compiles the kernel at load time.                                                                                                                                                                                   | `dotnet run -c Release -p:ILGPUBackend=OpenCL` |

The build compiles only the chosen backend. On Windows and Linux, specify the backend on the command line or set the
`ILGPUBackend` environment variable before opening the solution. If you need to identify your GPU, run
the [GPU verifier](../../GPU/examples/csharp/ILGPU_Verify/README.md) and look for a passing GPU check.

For a BenchmarkDotNet smoke test, append `-- --job Dry --filter "*"` to the same run command. The dry job exercises all
39 cases. The [recorded M4 Max results](05-gpu-execution/benchmark-results.md) include both the GPU timings and the CPU
baselines.

On the M4 Max the Metal exercise checked 67 and 1,000,000 outputs, with final values of 33 and 16. The benchmark checks
compare all 13 methods with the serial formula at 100, 100,000, and 10,000,000 samples.
