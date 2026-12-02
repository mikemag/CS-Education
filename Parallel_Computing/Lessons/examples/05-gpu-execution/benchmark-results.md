# Sensor recording benchmark on the Apple M4 Max

Lesson 5 ran on Metal with kernels compiled by Xcode at build time. I ran the full suite with

```sh
dotnet run -c Release -- --filter "*"
```

All 13 methods passed the per-sample check against `2 * x[i] + y[i]` at 100, 100,000, and 10,000,000 samples before timing. Each invocation processes one recording. The CPU methods reuse host arrays. Both GPU methods launch once and synchronize. `GpuResident` uses device-resident buffers. `GpuUploadThroughReadback` includes both uploads and the readback into a preallocated host array.

The serial loop is the baseline at each length. The CPU and Metal timings come from the same BenchmarkDotNet run.

```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.6.2 (25G83) [Darwin 25.6.0]
Apple M4 Max, 1 CPU, 16 logical and 16 physical cores
.NET SDK 10.0.400
  [Host]     : .NET 10.0.11 (10.0.11, 10.0.1126.37416), Arm64 RyuJIT armv8.0-a
  DefaultJob : .NET 10.0.11 (10.0.11, 10.0.1126.37416), Arm64 RyuJIT armv8.0-a


```
| Method                   | Length   | Mean             | Error          | StdDev         | Ratio    | RatioSD |
|------------------------- |--------- |-----------------:|---------------:|---------------:|---------:|--------:|
| **Serial**                   | **100**      |         **31.45 ns** |       **0.311 ns** |       **0.291 ns** |     **1.00** |    **0.01** |
| TwoThreads               | 100      |     33,625.51 ns |     647.816 ns |     605.967 ns | 1,069.31 |   20.95 |
| ParallelForOne           | 100      |        353.23 ns |       2.145 ns |       2.006 ns |    11.23 |    0.12 |
| ParallelForTwo           | 100      |      1,305.37 ns |      25.512 ns |      45.347 ns |    41.51 |    1.47 |
| ParallelForAvailable     | 100      |      2,859.01 ns |      34.653 ns |      28.937 ns |    90.92 |    1.20 |
| Chunk1                   | 100      |      1,318.19 ns |      24.724 ns |      23.127 ns |    41.92 |    0.80 |
| Chunk64                  | 100      |      1,298.30 ns |      24.517 ns |      21.734 ns |    41.29 |    0.76 |
| Chunk4096                | 100      |      1,309.84 ns |      25.208 ns |      25.886 ns |    41.65 |    0.88 |
| Chunk5Million            | 100      |      1,336.61 ns |      19.317 ns |      18.069 ns |    42.51 |    0.67 |
| Simd                     | 100      |         20.82 ns |       0.089 ns |       0.069 ns |     0.66 |    0.01 |
| TwoThreadsSimd           | 100      |     32,543.83 ns |     620.393 ns |     714.445 ns | 1,034.91 |   24.02 |
| GpuResident              | 100      |     95,002.32 ns |   1,840.659 ns |   2,191.174 ns | 3,021.13 |   73.24 |
| GpuUploadThroughReadback | 100      |     97,093.62 ns |   1,290.377 ns |   1,207.020 ns | 3,087.63 |   46.25 |
|                          |          |                  |                |                |          |         |
| **Serial**                   | **100000**   |     **25,413.79 ns** |      **31.420 ns** |      **27.853 ns** |     **1.00** |    **0.00** |
| TwoThreads               | 100000   |     45,183.28 ns |     310.635 ns |     290.568 ns |     1.78 |    0.01 |
| ParallelForOne           | 100000   |    148,956.13 ns |   1,075.250 ns |     897.882 ns |     5.86 |    0.03 |
| ParallelForTwo           | 100000   |     79,313.57 ns |     280.793 ns |     248.916 ns |     3.12 |    0.01 |
| ParallelForAvailable     | 100000   |     71,376.59 ns |   1,010.454 ns |     945.179 ns |     2.81 |    0.04 |
| Chunk1                   | 100000   |    123,485.01 ns |     370.304 ns |     328.265 ns |     4.86 |    0.01 |
| Chunk64                  | 100000   |     17,130.55 ns |      48.406 ns |      40.421 ns |     0.67 |    0.00 |
| Chunk4096                | 100000   |     14,196.62 ns |      75.471 ns |      66.903 ns |     0.56 |    0.00 |
| Chunk5Million            | 100000   |     28,832.94 ns |     105.432 ns |      98.621 ns |     1.13 |    0.00 |
| Simd                     | 100000   |     21,056.74 ns |     175.103 ns |     155.224 ns |     0.83 |    0.01 |
| TwoThreadsSimd           | 100000   |     41,634.47 ns |     388.970 ns |     363.843 ns |     1.64 |    0.01 |
| GpuResident              | 100000   |     94,406.27 ns |   1,544.665 ns |   1,369.305 ns |     3.71 |    0.05 |
| GpuUploadThroughReadback | 100000   |    272,934.30 ns |   5,270.455 ns |   5,176.291 ns |    10.74 |    0.20 |
|                          |          |                  |                |                |          |         |
| **Serial**                   | **10000000** |  **2,567,525.92 ns** |  **10,602.500 ns** |   **8,853.568 ns** |     **1.00** |    **0.00** |
| TwoThreads               | 10000000 |  1,336,447.28 ns |   8,446.656 ns |   7,901.007 ns |     0.52 |    0.00 |
| ParallelForOne           | 10000000 | 15,139,255.21 ns | 101,960.454 ns |  95,373.872 ns |     5.90 |    0.04 |
| ParallelForTwo           | 10000000 |  7,724,575.42 ns |  51,764.456 ns |  40,414.282 ns |     3.01 |    0.02 |
| ParallelForAvailable     | 10000000 |  4,196,226.50 ns |  78,707.243 ns |  73,622.804 ns |     1.63 |    0.03 |
| Chunk1                   | 10000000 | 11,914,022.79 ns |  64,521.229 ns |  60,353.198 ns |     4.64 |    0.03 |
| Chunk64                  | 10000000 |  1,626,056.36 ns |  10,037.837 ns |   9,389.399 ns |     0.63 |    0.00 |
| Chunk4096                | 10000000 |  1,320,913.31 ns |   6,519.331 ns |   6,098.186 ns |     0.51 |    0.00 |
| Chunk5Million            | 10000000 |  1,305,884.34 ns |   7,091.226 ns |   6,633.137 ns |     0.51 |    0.00 |
| Simd                     | 10000000 |  2,134,890.87 ns |  13,890.500 ns |  12,313.567 ns |     0.83 |    0.01 |
| TwoThreadsSimd           | 10000000 |  1,110,072.33 ns |   8,064.469 ns |   7,148.942 ns |     0.43 |    0.00 |
| GpuResident              | 10000000 |    353,073.25 ns |   2,135.234 ns |   1,997.299 ns |     0.14 |    0.00 |
| GpuUploadThroughReadback | 10000000 | 16,613,083.41 ns | 116,038.369 ns | 102,864.992 ns |     6.47 |    0.04 |
