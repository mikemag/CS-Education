# 4. SIMD

In [Lesson 3](03-cpu-threads.md) we gave half a recording to a second thread. Let's give that thread the day off.
Our original loop computes `z[i] = 2 * x[i] + y[i]` one sample at a time. What if the CPU had registers that could each
hold four floats at once? One multiply instruction could double four samples from `x`, and one add instruction could add
the four matching samples from `y`. We'd have four answers, all on one thread.

CPUs have those registers and instructions. We call this **SIMD**, short for *single instruction, multiple data*.
Pick one recording length from your Lesson 3 report and jot down a guess. If we can do the arithmetic four samples
at a time, how much faster do you think the *whole loop* will run?

## Where do four samples fit?

A **vector register** can hold several values side by side. Four 32-bit floats fit in a 128-bit register.
Each position is a **lane**. A *packed add* pairs up the lanes of two registers and adds all four pairs with
one instruction. That's an **element-wise** operation because each answer uses the inputs from its own lane.
The loop index can stay in a general-purpose register.

Here's what that looks like for samples 4 through 7. Each box is a vector register, with lane 0 on the left.
We've put a 2 in every lane of `v0` so all four samples get the same scale.

```text
1. Load four adjacent floats from each input array

   Array in memory                         Vector register
   x[4] through x[7]:  4, 5, 6, 7  ──load──►  v1  [  4 |  5 |  6 |  7 ]
   y[4] through y[7]:  4, 5, 6, 0  ──load──►  v2  [  4 |  5 |  6 |  0 ]

2. Multiply v0 and v1                 3. Add the product in v3 to v2

   v0  [  2 |  2 |  2 |  2 ]             v3  [  8 | 10 | 12 | 14 ]
 × v1  [  4 |  5 |  6 |  7 ]           + v2  [  4 |  5 |  6 |  0 ]
       ---------------------                 ---------------------
   v3  [  8 | 10 | 12 | 14 ]             v3  [ 12 | 15 | 18 | 14 ]

4. Store four adjacent floats in the output array

   Vector register                         Array in memory
   v3  [ 12 | 15 | 18 | 14 ]  ──store──►  z[4] through z[7]:  12, 15, 18, 14
```

Look down lane 3. The loads put `x[7]` and `y[7]` in that position in two different registers. The multiply
leaves its product in lane 3 of `v3`, and the add reuses that lane for the sum. One store writes all four
answers back to memory. Which register can we leave alone when we move on to samples 8 through 11?

## How wide is a vector on your machine?

We drew four lanes. How many will your loop actually get? Add `using System.Numerics;` to `ParallelLab`
and print `Vector<float>.Count` before the benchmarks. That's the number of floats in one vector on your
setup. Print `Vector.IsHardwareAccelerated` too. It tells you whether .NET can accelerate these vector operations.

The instructions a CPU supports come in families called **instruction-set extensions**. On x86, SSE can add
four pairs of floats in 128 bits. AVX takes that to eight pairs in 256 bits, and AVX2 adds more operations
at that width, including integer arithmetic. On a CPU with AVX-512, one 512-bit add can add **sixteen pairs
of floats**. Picture the four lanes in our drawing stretching across the page! Arm CPUs such as Apple Silicon
can add four pairs with Advanced SIMD (Neon).

So which family do we ask for in C#? With `Vector<float>`, we can leave that choice to .NET. The C# compiler
produces *intermediate language* (IL). At run time, .NET's *just-in-time compiler* (JIT) picks the width and
generates instructions for the machine we're on. That's why we'll use the count your program printed as the
step size in the loop.

Curious what else you can do with those lanes? Look for comparisons, minimums, and maximums in
[Microsoft's table of common SIMD operations](https://learn.microsoft.com/en-us/dotnet/standard/simd#common-operations).

## Give one worker a vector loop

Add `VectorRange` beside `SensorMap.TransformRange` so we can compare them. Keep
`using System.Runtime.CompilerServices;` for `NoInlining`. We'll look for both methods in the assembly later.

```csharp
[MethodImpl(MethodImplOptions.NoInlining)]
public static void VectorRange(float[] x, float[] y, float[] z,
                               float a, int start, int end)
{
    int width = Vector<float>.Count;
    var scale = new Vector<float>(a);
    int i = start;
    for (; i <= end - width; i += width)
    {
        var vx = new Vector<float>(x, i);
        var vy = new Vector<float>(y, i);
        (scale * vx + vy).CopyTo(z, i);
    }
    for (; i < end; i++)
        z[i] = a * x[i] + y[i];
}
```

There are two ways we're filling a vector here. `new Vector<float>(a)` repeats one value in every lane.
That's called a **broadcast**. It gives us our register full of 2s, and we only need to make it once.
Inside the loop, `new Vector<float>(x, i)` loads a different sample into each lane, starting at `x[i]`. After the
multiply and add, `CopyTo(z, i)` stores a full vector, so the next group starts at `i + width`.

What happens near the end? Suppose four floats fit and the range is `[5, 11)`. A store at 5 covers indices
5 through 8. A store at 9 would reach index 12. We have just two samples left, so the second loop handles
9 and 10 one at a time. Those leftovers are the **scalar tail**. A range shorter than one vector is all tail.

Try changing `<=` to `<` on paper for a range exactly one vector wide. You'll still get the right answers.
Which loop did the work?

## What happens to the tail when we split the recording?

Add these methods to `SensorBenchmarks` alongside `Serial` and `TwoThreads`. Both two-worker versions use the
Lesson 3 split, including thread startup and `Join` in the timing.

```csharp
[Benchmark]
public void Simd() => SensorMap.VectorRange(x, y, z, a, 0, Length);

[Benchmark]
public void TwoThreadsSimd()
{
    int middle = Length / 2;
    var worker = new Thread(() => SensorMap.VectorRange(x, y, z, a, 0, middle));
    worker.Start();
    SensorMap.VectorRange(x, y, z, a, middle, Length);
    worker.Join();
}
```

With four lanes, 14 samples give us three full vectors and two leftovers. Now split at index 7 as
`TwoThreadsSimd` does. Each half gets one full vector and *three* leftovers. Just moving the boundary
took us from two scalar samples to six.

Count full vectors and leftovers **per worker**. For a range of length `n` and a width of `w`, those counts
are `n / w` (integer division) and `n % w`. Try it for the two workers at length 1,003 using your machine's width.

## Can the right answer hide a bug?

One extra vector store can land in the other worker's range. Since both workers would write the same values
there, the finished recording could pass every check. Try one call to `VectorRange` on its own so you can
catch any store that crosses its boundary.

1. Make `x`, `y`, and `z` each `4 * width` floats long. Fill `x` with its indices, `y` with ones, and `z` with
   `float.NaN`. Use `start = 2` and `end = start + width + 1`.
2. Call `SensorMap.VectorRange(x, y, z, 2, start, end)`. Every owned index should contain `2 * i + 1`.
   Everywhere else, `float.IsNaN(z[i])` should still be true.

   Say `width = 4`. The arrays have 16 slots, and `end = 2 + 4 + 1 = 7`. The bars mark the worker's range.

   ```text
   index   0   1 |   2   3   4   5   6 |   7   8   9  10  11  12  13  14  15
   z     NaN NaN |   5   7   9  11  13 | NaN NaN NaN NaN NaN NaN NaN NaN NaN
   ```

   The vector store fills indices 2 through 5. That leaves just index 6 for the scalar tail. If we let a second
   vector store start at 6, it writes indices 6 through 9. Its first lane still belongs to this worker.
   Its next lane writes 15 into `z[7]`. That's the right value for sample 7, but this worker should have left it
   at `NaN`. That's the first write past the boundary.

3. Give the check a bug to catch. In the vector loop bound, temporarily replace `end` with `z.Length`.
   See which index your check flags first, then restore `end`.

Add `Simd` and `TwoThreadsSimd` to the candidates in Lesson 3's `CheckResults`. Try lengths 0, 1,
`width - 1`, `width`, `width + 1`, and 1,003. Also try `2 * width + 2`. That gives each worker exactly one
full vector and a one-sample tail.

## What did the CPU actually execute?

A compiler can sometimes turn an ordinary loop into vector instructions on its own. That's called *auto-vectorization*.
Check the arithmetic in both `TransformRange` and `VectorRange` to see what your JIT did.

Run the Lesson 2 disassembly commands below from your project directory. The startup checks exercise both
methods. Turning off tiered compilation gives us optimized code right away, and `--list flat` skips the timings.

**macOS or Linux**

```sh
dotnet build -c Release
DOTNET_TieredCompilation=0 DOTNET_JitDisasm='SensorMap:*Range' DOTNET_JitStdOutFile=simd-asm.txt dotnet run -c Release --no-build -- --list flat
```

**Windows PowerShell**

```powershell
dotnet build -c Release
$env:DOTNET_TieredCompilation = '0'
$env:DOTNET_JitDisasm = 'SensorMap:*Range'
$env:DOTNET_JitStdOutFile = 'simd-asm.txt'
dotnet run -c Release --no-build -- --list flat
Remove-Item Env:DOTNET_JitDisasm, Env:DOTNET_JitStdOutFile, Env:DOTNET_TieredCompilation
```

The JIT appends to `simd-asm.txt`. Use a fresh filename for another capture. [Sample ARM64 listing](examples/04-cpu-simd/sample-simd-asm.txt)

In `simd-asm.txt`, look for the arithmetic inside the loops. Here are two adds from one ARM64 run.

```asm
fadd    s16, s16, s17
fadd    v17.4s, v17.4s, v18.4s
```

Both lines say `fadd`. The operands tell you the width. The first uses the `s` registers to add one pair of
floats. In the second, `.4s` means four 32-bit lanes. On x64, look for `vaddss` (one pair) or `vaddps`
(packed floats). Some x86 instructions can take an input straight from memory, so one of the loads in our
drawing might be part of the add itself.

Save one arithmetic instruction from each method and mark how many samples it handles. In `VectorRange`,
see if you can find where the packed arithmetic ends and the scalar tail begins.

## When does SIMD pay off?

Run the four benchmarks at your three Lesson 3 lengths. From `ParallelLab`, add `--job Dry` for a quick
setup check, then run the command as written outside the debugger. Save the summary from
`BenchmarkDotNet.Artifacts/results/`.

```sh
dotnet run -c Release -- --filter "*Serial" "*TwoThreads" "*Simd"
```

Compare the mean times at each length.

| What do you want to know?                                | Speedup                       |
|----------------------------------------------------------|-------------------------------|
| What did SIMD buy one worker?                            | `Serial / Simd`               |
| What did SIMD buy two workers?                           | `TwoThreads / TwoThreadsSimd` |
| Once we had SIMD, did it still pay to start that thread? | `Simd / TwoThreadsSimd`       |

How did the one-worker speedup compare with your guess? A four-lane store writes four answers at once,
but those answers still take up 16 bytes. At ten million samples, how many bytes does the loop load from
`x` and `y` and store in `z` altogether? If moving data takes up much of the time, wider arithmetic can
only buy us so much. Your timings might give you a reason to test that idea.

Use the [Lesson 1 report format](01-intro.md#write-the-lab-report). Include your prediction, vector width,
boundary check, annotated instructions, and timings. Which method would you use at each length? If the times
are close, use the spread to decide whether you can call a winner.

So far each lane has looked after its own sample. What if we want the *largest sample value* in the vector?
That's where we'll start in [Lesson 4B, Advanced SIMD](04b-advanced-simd.md).

<details>
<summary>Complete working example</summary>

Read the [complete program](examples/04-cpu-simd/Program.cs) or run it from
the [example directory](examples/04-cpu-simd/).

```sh
dotnet run -c Release -- --job Dry --filter "*"
```

</details>

## Further learning

- SIMD segment of [Stanford CS149 Lecture 2, 44:25–53:05](https://youtu.be/CKmNpAO5rS4?t=2665)
- [Microsoft’s full guide to SIMD in .NET](https://learn.microsoft.com/en-us/dotnet/standard/simd)
