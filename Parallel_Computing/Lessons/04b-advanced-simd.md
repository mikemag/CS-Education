# 4B. Advanced SIMD

## Find the largest of four samples

In [Lesson 4’s sensor loop](04-cpu-simd.md), you could follow one sample straight down its lane.
Now we have `[12, 3, 1, 18]` and want the largest sample in lane 0. The 18 starts in lane 3.
**How does it reach lane 0?**

Picture two vector registers, **A** and **B**, each with four lanes. We’ll keep the samples in A and
put a rearranged copy in B. In the four-sample trace below, read `B ← Shuffle(A, …)`
as “read A, shuffle its lanes, and write the result into B.” Each horizontal row shows a whole register.
At each `Max`, follow the long arrow from A and the short arrow from B in the same column.

<a id="four-sample-trace"></a>

![Shuffle copies A’s lane 3 into B’s lane 1. Max reads 3 from A and 18 from B, writing 18 into A’s lane 1. The next shuffle copies that winner into B’s lane 0. Max reads 12 from A and 18 from B, writing 18 into A’s lane 0.](figures/simd-four-sample-maximum.svg)

Pause after the first **shuffle** and put one finger on A’s 3 in lane 1. Put another on B’s 18 in
that same lane. Follow the two arrows down to `Max`. Which value does it write back into A?
Lane 1 gets 18. At the same time, lane 0 compares 12 with 1 and gets 12.

Now A holds the first round’s winners. The next shuffle copies A’s lane 1 into B’s lane 0.
Find the two arrows in lane 0 this time. A supplies 12, B supplies 18, and `Max` writes 18 back into A. Combining four samples into one answer
this way is called a **reduction**.

### Try the two shuffles in C#

In Lesson 4 we let .NET choose the width of `Vector<float>`. Here we use `Vector128<float>` so we get
exactly four lanes. The drawing shows one way to reuse two registers. The C# names identify the values,
and the JIT compiler chooses the physical registers on your machine. Here are the two rounds in [Program.cs](examples/04b-advanced-simd/Program.cs).

```csharp
var halvesSwapped = Vector128.Shuffle(samples, Vector128.Create(2, 3, 0, 1));
var winners = Vector128.Max(samples, halvesSwapped);

var neighborsSwapped = Vector128.Shuffle(winners, Vector128.Create(1, 0, 3, 2));
var finalWinners = Vector128.Max(winners, neighborsSwapped);
```

Read each index list from left to right. In the first shuffle the **second** index is 3, so output
lane 1 reads input lane 3. Which index in the second shuffle tells lane 0 where to find the 18?

Before you run the program, try eight samples on paper: `[12, 3, 1, 18, 5, 9, 2, 24]`.
Swap halves again. Lane 0 compares samples 0 and 4. Which lane should it read a winner from
in the next round? And in the last? Label each winner with the original sample indices it represents.

From the [Lesson 4B example directory](examples/04b-advanced-simd/), run your check.

```sh
dotnet run -c Release
```

Match the first two rounds to the [four-sample trace](#four-sample-trace). Then compare your eight-sample
prediction with the three rows of winners printed by `ReduceEightSamples`.

How else could we find the max? On Arm64, one instruction can find the largest of all four samples.
In C# it's called [
`AdvSimd.Arm64.MaxNumberAcross`](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.intrinsics.arm.advsimd.arm64.maxnumberacross?view=net-10.0).
Give it our vector and lane 0 of the result holds 18.
Some CPUs also have a *pairwise maximum*. One round picks 12 and 18 from neighboring pairs, and a second
picks 18. Or we could keep our shuffles, compare each pair, and use the true-or-false answer to select the winner.

Most of the C# you've written leaves the choice of CPU instructions to .NET. With SIMD, you sometimes
make that choice yourself because the instructions vary from one CPU to the next. For our four samples,
we could check `AdvSimd.Arm64.IsSupported`, use the Arm instruction if it's available, and use our shuffle
version otherwise. Getting creative with the operations a chip gives you, even writing two versions of
the same calculation, is a normal part of SIMD and GPU programming.

## Use a mask to replace faulty samples

Suppose a negative sample means the sensor had a fault. We have `[12, -3, 18, -1]` and we'd like to replace
the two faulty samples with zeros. A comparison can find them, and a select can replace them.

```csharp
var faulty = Vector128.LessThan(sensorSamples, zero);
var corrected = Vector128.ConditionalSelect(faulty, zero, sensorSamples);
```

The comparison asks “Is this sample below zero?” in all four lanes. Its four answers form a **mask**,
shown in the program as `[false, true, false, true]`. The **select** uses each answer to pick a value.
Where does the zero in corrected lane 1 come from? Follow that column in the [mask and select figure](#mask-select-figure).

<a id="mask-select-figure"></a>

![The mask is false, true, false, true. Select reads 12 and 18 from sensorSamples in lanes 0 and 2 and zeros from the zero register in lanes 1 and 3.](figures/simd-mask-select.svg)

Lane 1’s sample is -3, so the mask is true and `ConditionalSelect` reads lane 1 of `zero`.
In lane 0 the mask is false, so it reads lane 0 of `sensorSamples` and keeps 12. The result is `[12, 0, 18, 0]`, all without a branch per sample.

In the [Lesson 4B example program](examples/04b-advanced-simd/Program.cs), try changing the last value in
`sensorSamples` from `-1f` to `7f`. What do you expect the mask and the corrected sample to be in that lane?
Run the program and check your prediction against the `Faulty samples?` and `After select` rows in the output.

## Gather samples from different places in a recording

Say a temperature sensor takes one sample per second. Here are eight seconds of temperatures in degrees Celsius.

```csharp
float[] recording = [18, 19.5f, 21, 23, 22.5f, 20, 19, 18.5f];
```

If we want the first four temperatures, one vector load starting at index 0 gives us
`[18, 19.5, 21, 23]`. Now suppose someone marked samples 1, 3, 4, and 7 to look at later.
How do we get *those* four temperatures into a vector?

A **gather** takes a vector of indices. Give it `[1, 3, 4, 7]`. Recording index 3 holds 23 °C.
So why does output lane 3 get 18.5 °C? Start at lane 3 of `indices` in the [gather figure](#gather-figure).

<a id="gather-figure"></a>

![Index lanes 0 through 3 point to recording indices 1, 3, 4, and 7. The four temperatures returned to those lanes are 19.5, 23, 22.5, and 18.5 degrees Celsius.](figures/simd-gather.svg)

Lane 3 holds index 7. Follow its first arrow to `recording[7]` and its second arrow back to lane 3
of the result. Can you trace where the 23 °C sample went? Think back to the shuffle we used for the
maximum. Its indices picked values already in a register. These indices reach into the recording in memory.

You can see both loads in `GatherMarkedSamples` in the [example program](examples/04b-advanced-simd/Program.cs).
On CPUs with AVX2, the gather can be one instruction. The code also shows how to build the same vector
from four ordinary array accesses.

## Make room for an intermediate result

Suppose we're logging light levels with two sensors that each report a byte per sample. A byte holds
values from 0 to 255. We'd like to average the two sensors at each instant and save one byte per result.
If one sensor reports 200 and the other reports 100, the average is 150. That fits just fine.
It's the step *before* the division that gets us into trouble.

In a SIMD byte add, 200 + 100 wraps around to 44. Divide that by two and we'd save 22. We lost part of the
sum before we ever got to the average! We can **widen** each byte to 16 bits first. Now the sum fits, even
in the worst case of 255 + 255. For our two samples we get 300, then 150, and we can **narrow** that
answer back to a byte. For odd sums we'll round down to a whole number.

Where does sample 8 go when each lane gets twice as wide? Find its hatched cell in the
[widening figure](#widening-figure). The cell labels let you follow the same sample even when its value changes.

<a id="widening-figure"></a>

![A 128-bit register of sixteen byte samples widens into two registers of eight 16-bit lanes each. Sample 8 occupies lane 0 of the high register. Its sum is 300, its average is 150, and Narrow returns it to byte lane 8.](figures/simd-widen-narrow.svg)

Samples 0–7 fill `firstLow`. Sample 8 is the first value in `firstHigh`, so it occupies lane 0 there.
Widen the second sensor the same way and the two readings for sample 8 line up again. After we
average each pair, `Narrow` packs the low eight averages followed by the high eight. Sample 8
lands back in byte lane 8. The example program’s `AverageByteSamples` prints the arithmetic for
lane 0, which also starts with readings of 200 and 100.

## How closely does a .NET intrinsic match the processor manual?

A [hardware intrinsic](https://devblogs.microsoft.com/dotnet/hardware-intrinsics-in-net-core/) lets us ask
for a particular CPU operation from C#. Let's see what that means for an eight-lane add.

Look up `_mm256_add_ps` in
the [Intel Intrinsics Guide](https://www.intel.com/content/www/us/en/docs/intrinsics-guide/index.html)
and compare it with the .NET 10 entry for [
`Avx.Add`](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.intrinsics.x86.avx.add?view=net-10.0)
on two `Vector256<float>` values. Both point to `VADDPS`, the instruction that `AddEight` in
the [example program](examples/04b-advanced-simd/Program.cs)
asks for on a CPU with AVX. The C# call takes two vectors. The instruction can get its last input from a register or
directly from memory. The assembly listing shows which form the JIT chose.

AVX-512 even has a masked add that updates just the lanes you pick. Look at the two-vector float overload of
[`Avx512F.Add`](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.intrinsics.x86.avx512f.add?view=net-10.0).
Where would you pass a mask? Both arguments are inputs to the sum. To get the effect we want, the program
adds all sixteen pairs and then uses the same select we used for faulty samples. This time a true lane
keeps its new sum and a false lane keeps its old value. Look for that choice in the last two rows of output.

So far, one CPU thread has done the work of filling a vector and choosing an operation for its lanes.
In [Lesson 5](05-gpu-your-first-kernel.md) we'll give each sample its own GPU thread. See if you can spot the lanes again once
those threads start working.
