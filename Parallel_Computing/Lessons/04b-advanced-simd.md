# 4B. Advanced SIMD

In [Lesson 4](04-cpu-simd.md) every lane did the same math on its own sample. What if we want to work *across* lanes?
Let's say we want the largest sample in a vector. To find it, we'll need to compare
samples that started in different lanes.

SIMD gives us a way to move values between lanes. A **shuffle** (or **permute**) makes a new vector by
choosing which input lane each output lane gets its value from. We can swap two neighbors that way, or
even swap the two halves of a vector.

We can also compare two vectors lane by lane. A greater-than comparison gives us a true or false for
each pair. For this problem we'll use `Max`, which gives us the larger *value* in each pair.

## Find the largest of four samples

Let's try `[12, 3, 1, 18]` and get the answer into lane 0. First, shuffle a copy so the two halves
trade places. Look down the lane 0 column. It has 12 from the original and 1 from the copy.
`Max` keeps 12 there. At the same time, lane 1 gets to compare 3 with 18.

|                     | Lane 0 | Lane 1 | Lane 2 | Lane 3 |
|---------------------|-------:|-------:|-------:|-------:|
| Original samples    |     12 |      3 |      1 |     18 |
| Swap halves         |      1 |     18 |     12 |      3 |
| Larger of each pair |     12 |     18 |     12 |     18 |

Follow the 18. The shuffle brought it from lane 3 to lane 1, where it beat the 3. Now lane 0 holds
the winner from samples 0 and 2, and lane 1 holds the winner from samples 1 and 3. This time, swap neighbors so lane 0
can compare its winner with lane 1's.

|                              | Lane 0 | Lane 1 | Lane 2 | Lane 3 |
|------------------------------|-------:|-------:|-------:|-------:|
| Winners from the first round |     12 |     18 |     12 |     18 |
| Swap neighbors               |     18 |     12 |     18 |     12 |
| Larger of each pair          |     18 |     18 |     18 |     18 |

There's our 18 in lane 0. Each shuffle chose the partners. Each maximum did its usual work within a lane.
Together those instructions combined four samples into one answer, an operation called a **reduction**.

### Try the two shuffles in C#

From the [Lesson 4B example directory](examples/04b-advanced-simd/), run the program.

```sh
dotnet run -c Release
```

The output follows the two tables row for row. In Lesson 4 we let .NET choose the width of `Vector<float>`.
Here we want exactly four floats so the shuffle indices match our drawing. That's why we're using
`Vector128<float>` for the samples. Look at the first shuffle in [Program.cs](examples/04b-advanced-simd/Program.cs).

```csharp
var halvesSwapped = Vector128.Shuffle(samples, Vector128.Create(2, 3, 0, 1));
```

Read `2, 3, 0, 1` left to right. Each number tells that output lane where to get its sample.
The first 2 means lane 0 gets the sample from lane 2. Find the second shuffle and check its four
indices against your “Swap neighbors” row.

Try eight samples on paper. Swap halves again. This time lane 0 compares samples 0 and 4.
Which lane should it get a winner from in the next round? And in the last? Label each winner with the
sample indices it represents so you can tell when lane 0 has accounted for all eight. Then compare your
rounds with `ReduceEightSamples` in the program.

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
Look at lane 1. Its sample is -3, so the mask is true there and it takes the zero. Lane 0 gets to keep
its 12. The result is `[12, 0, 18, 0]`, all without a branch per sample.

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

A **gather** takes a vector of indices. Give it `[1, 3, 4, 7]` and lane 0 gets `recording[1]`,
which is 19.5. Lane 1 gets `recording[3]`, which is 23. The full result is `[19.5, 23, 22.5, 18.5]`,
ready to use or store. Think back to the shuffle we used for the maximum. Its indices picked values
already in a register. These indices reach into the recording in memory.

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

There's a cost in register space. One 128-bit register holds sixteen bytes. Widen those sixteen samples
and we get two registers of eight 16-bit values each. Add the corresponding halves from the two sensors and divide each
lane by two. All sixteen averages fit back into one register of bytes. The example program's `AverageByteSamples` prints
what happens to the first pair both ways.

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
