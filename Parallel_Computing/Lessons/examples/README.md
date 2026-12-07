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
| 7 | [Two CPU loop orders](07-matmul/Program.cs) | [Run the 3,072-square GPU chart](#run-the-square-gpu-benchmark) |
| 8–10 | [GPU matrix kernels](08-gpu-matmul/MatrixKernels.cs) | [Rectangular NN example](../08-gpu-matrix-product.md#run-the-comparison) · [Run the K-stride experiment](#change-the-length-of-a-row) |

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

## Run the square GPU benchmark

To reproduce Lesson 9’s timing comparison, use the `square` command from the [GPU matrix example directory](08-gpu-matmul/). The first two result rows show how long it takes to compute the same 3,072-square product with neighbors assigned down a column or across a row. The timer starts just before each launch and stops after the GPU finishes, with the buffers already on the device. The program reports the median of nine timed launches per kernel after three warm-ups.

| Backend | Rectangular check | 3,072-square benchmark |
|---|---|---|
| Metal | `dotnet run -c Release -- 9` | `dotnet run -c Release -- square` |
| CUDA | `dotnet run -c Release -p:ILGPUBackend=Cuda -- 9` | `dotnet run -c Release -p:ILGPUBackend=Cuda -- square` |
| OpenCL | `dotnet run -c Release -p:ILGPUBackend=OpenCL -- 9` | `dotnet run -c Release -p:ILGPUBackend=OpenCL -- square` |

Use the rectangular check to verify both mappings against the CPU for the layer in the drawings. Look for `C[50,87] = -100` and a successful check of all 384 × 512 outputs for each mapping.

## Change the length of a row

On the Apple M4 Max, adding 0.78% more work took about 10% more time for the down-column mapping. To explore that result, change the distance between the A values neighboring threads request. [Lesson 9’s down-column drawing](../figures/matmul-down-column.svg)

Keep the output at 2,048 rows × 2,048 columns. Run once with `K = 2048` features and again with `K = 2064`. The first 2,048 terms use the same inputs and weights. Sixteen extra terms add **0.78%** more arithmetic and move the start of each later row of A. A **row stride** is the distance from one row’s start to the next.

Watch threads 0 through 3 on the first multiply (`k = 0`). The table gives the indices in the flat A and B arrays, measured in floats. The down-column A load is the one whose spacing changes.

| Load | K = 2,048 | K = 2,064 |
|---|---|---|
| Down a column, A | 0, 2048, 4096, 6144 | 0, 2064, 4128, 6192 |
| Across a row, A | 0, 0, 0, 0 | 0, 0, 0, 0 |
| Down a column, B | 0, 0, 0, 0 | 0, 0, 0, 0 |
| Across a row, B | 0, 1, 2, 3 | 0, 1, 2, 3 |

From the [GPU matrix example directory](08-gpu-matmul/), run both sizes and both mappings with the command for your backend.

| Backend | Run the stride experiment |
|---|---|
| Metal | `dotnet run -c Release -- stride` |
| CUDA | `dotnet run -c Release -p:ILGPUBackend=Cuda -- stride` |
| OpenCL | `dotnet run -c Release -p:ILGPUBackend=OpenCL -- stride` |

The inputs and output buffer are already on the GPU. Each time below is the median of nine launches after three warm-ups, measured from launch through completion. The last column divides the time at `K = 2064` by the time at `K = 2048`.

| Apple M4 Max, Metal | K = 2,048 | K = 2,064 | Longer / shorter time |
|---|---:|---:|---:|
| Down a column | 41.02 ms | 45.30 ms | 1.10× |
| Across a row | 30.28 ms | 30.50 ms | 1.01× |

Down a column, the distance between neighboring A requests grew from 8,192 to 8,256 bytes. The longer product took about **10% more time** in that mapping and **1% more** across a row. The code tells us exactly which addresses changed. Measuring how many requests reached a particular cache or device memory would take hardware counters.
