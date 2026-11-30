# CPU threads sample output

Run the startup checks and list the benchmark methods in this project. This takes no timing measurements.

```console
$ dotnet run -c Release -- --list flat
Verified 100,003 samples.
Checks passed. Available logical processors: 16
SensorBenchmarks.Serial
SensorBenchmarks.TwoThreads
SensorBenchmarks.ParallelForOne
SensorBenchmarks.ParallelForTwo
SensorBenchmarks.ParallelForAvailable
SensorBenchmarks.Chunk1
SensorBenchmarks.Chunk64
SensorBenchmarks.Chunk4096
SensorBenchmarks.Chunk5Million
```

## Full benchmark run

```sh
dotnet run -c Release -- --filter "*"
```

The [BenchmarkDotNet report](benchmark-results.md) contains all 27 cases and the machine and runtime details.
