```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.6.2 (25G83) [Darwin 25.6.0]
Apple M4 Max, 1 CPU, 16 logical and 16 physical cores
.NET SDK 10.0.400
  [Host]     : .NET 9.0.0 (9.0.0, 9.0.24.52809), Arm64 RyuJIT armv8.0-a
  DefaultJob : .NET 9.0.0 (9.0.0, 9.0.24.52809), Arm64 RyuJIT armv8.0-a


```
| Method | Length   | Mean            | Error         | StdDev        | Ratio | RatioSD |
|------- |--------- |----------------:|--------------:|--------------:|------:|--------:|
| **Serial** | **100**      |        **29.41 ns** |      **0.456 ns** |      **0.404 ns** |  **1.00** |    **0.02** |
|        |          |                 |               |               |       |         |
| **Serial** | **100000**   |    **24,599.09 ns** |     **76.027 ns** |     **71.116 ns** |  **1.00** |    **0.00** |
|        |          |                 |               |               |       |         |
| **Serial** | **10000000** | **2,530,503.15 ns** | **11,120.435 ns** | **10,402.062 ns** |  **1.00** |    **0.01** |
