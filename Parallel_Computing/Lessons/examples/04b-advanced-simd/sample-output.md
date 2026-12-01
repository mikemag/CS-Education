# Advanced SIMD sample output

Apple M4 Max (Arm64), .NET 10.0.11. The support flags near the end show which hardware paths ran on this CPU.

```console
$ dotnet run -c Release
Original samples             [12, 3, 1, 18]
Swap halves                  [1, 18, 12, 3]
Larger of each pair          [12, 18, 12, 18]

Winners from the first round [12, 18, 12, 18]
Swap neighbors               [18, 12, 18, 12]
Larger of each pair          [18, 18, 18, 18]
Maximum in lane 0 = 18

Eight samples                <12, 3, 1, 18, 5, 9, 2, 24>
Winners at distance 4        <12, 9, 2, 24, 12, 9, 2, 24>
Winners at distance 2        <12, 24, 12, 24, 12, 24, 12, 24>
Winners at distance 1        <24, 24, 24, 24, 24, 24, 24, 24>
Maximum of eight in lane 0 = 24

Sensor samples               [12, -3, 18, -1]
Faulty samples?              [false, true, false, true]
After select                 [12, 0, 18, 0]

Temperatures in recording    [18, 19.5, 21, 23, 22.5, 20, 19, 18.5]
First four samples           [18, 19.5, 21, 23]
Marked sample indices        [1, 3, 4, 7]
Gather using indexed reads
Gathered samples             [19.5, 23, 22.5, 18.5]

Byte sum, lane 0             200 + 100 wraps to 44
Average after wraparound     22
Widened sum, lane 0          300
Average stored as a byte     150

Avx.IsSupported = False
Eight-lane add               <11, 22, 33, 44, 11, 22, 33, 44>
Avx512F.IsSupported = False
All sums                     <11, 22, 33, 44, 11, 22, 33, 44, 11, 22, 33, 44, 11, 22, 33, 44>
Update where old value > 2   <1, 2, 33, 44, 1, 2, 33, 44, 1, 2, 33, 44, 1, 2, 33, 44>
```
