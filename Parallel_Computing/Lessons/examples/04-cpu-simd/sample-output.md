# SIMD sample output

Run the startup checks and list the benchmark methods in this project. This takes no timing measurements.

```console
$ dotnet run -c Release -- --list flat
Floats per vector: 4. Hardware acceleration: True.
Range and benchmark checks passed.
<11, 22, 33, 44>
SensorBenchmarks.Serial
SensorBenchmarks.Simd
SensorBenchmarks.TwoThreads
SensorBenchmarks.TwoThreadsSimd
```

## Full benchmark run

```sh
dotnet run -c Release -- --filter "*"
```

The [BenchmarkDotNet report](benchmark-results.md) contains all 12 cases and the machine and runtime details.

## Scalar and SIMD assembly

In the [ARM64 assembly listing](sample-simd-asm.txt), compare `fadd v17.4s, v17.4s, v18.4s` in `VectorRange` with `fadd s16, s16, s17` in `TransformRange`. The first adds four pairs of floats at once.

Follow the [disassembly commands](../../04-cpu-simd.md#what-did-the-cpu-actually-execute) to generate the listing on your own CPU. The terminal prints the same checks and method names shown above.

<details>
<summary>Release build output (project-relative paths)</summary>

```console
$ dotnet build -c Release
Determining projects to restore...
  All projects are up-to-date for restore.
  Lesson04 -> bin/Release/net10.0/Lesson04.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:00.44
```

</details>
