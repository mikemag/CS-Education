# Basics of Parallel Computing

"Parallel computing" refers to using multiple cores at the same time (*concurrently*, or *in parallel*) to get something
done more quickly than we can with one core. Although I said "core" here, I really want to be much more general. It
could be a core in a CPU or GPU, or it could be special instructions that allow you to do things to many pieces of data
at the same time all on one core.

## But why?

Every computer these days has multiple cores, and GPUs have thousands. You'll notice that clock speeds have stabilized
in recent years, and at this point it's really the only way to squeeze more speed out of our hardware.

But just "adding parallelism" doesn't mean "it goes faster". *Often, it's quite the opposite!!*

So we will **require** that whenever we add parallelism to our programs that we **increase efficiency**. What is
efficiency? For our purposes, let's call it the time it takes us to produce a result.

We want results faster, and if adding parallelism doesn't do that then we don't add it. Period.

We'll go a little further along the way too. If we speed up our program, *but it costs way more energy to run*, we might
not call that very efficient either.

Parallelism always brings extra complexity, always. And that must be justified by better efficiency, or it's just not
worth it.

## Stanford CS149

Stanford has generously put
their [2023 lectures for CS149 Parallel Computing](https://www.youtube.com/playlist?list=PLoROMvodv4rMp7MTFr4hQsDEcX7Bx6Odp)
online. The course is excellent, as are the professors. I will link to portions of lectures frequently.

CS149 assumes you already know a lot about threads, C++, and programming in general. But that's okay. Their explanations
are excellent. You can watch them all if you want, but it's a lot, so I'd start with the bits I reference. Watching em
at 2x is pretty reasonable.

To start, see [Lecture 1, 30:50 - 33:32 on efficiency](https://youtu.be/V1tINV2-9p4?si=uAg_Xb9XoSTFVPw9&t=1851) which
will hopefully drive home my point above.

## What are we gonna learn?

* Something about hardware, both CPUs and GPUs -- what are cores, registers, caches, and how instructions are executed.
* Basic threading -- using more than one "thread of execution" to take advantage of more cores on the system.
* SIMD -- using special instructions on a single core to process chunks of data at once. We'll see what the heck AVX is
  and why you even care about those extra processor features.
* GPU -- using thousands of cores in today's GPUs, along with GPU hardware architecture and why it matters. We'll even
  combine GPUs and SIMD.

## Getting started

We're going to get started by doing nothing with parallelism! We're going to get ready by creating a basic project to do
work over some large amount of data, and we'll build on this in the rest of the lessons.

## Embarrassingly Parallel Work

We will focus largely on work we call "[embarrassingly parallel](https://en.wikipedia.org/wiki/Embarrassingly_parallel)
". This is work you can very easily and obviously separate and spread across multiple cores, and the cores don't really
have to coordinate while do the work. We might coordinate a little bit at the start and the end, but in the middle no
one has to talk to each other.

This is a big simplification, and you might think that only toy programs are like this, but in reality it's very, very
common to have real, complex work like this. Almost all image processing and AI is like this.

We will coordinate more towards the end of this, in limited ways on the GPU only. That will come later.

But you will not learn about locks, lock-free programming, and a whole host of specialized thread coordination
mechanisms on CPUs. *There be dragons...* big, scary, largely unnecessary dragons!

## Build the serial reference

Suppose two sensors each take one measurement per second. Each measurement is a *sample*.
We'll call the full set of samples from both sensors a *recording*. For each index `i`,
compute `z[i] = 2 * x[i] + y[i]`. We'll call this operation *mapping*, where we transform independent elements of inputs
to produce a new output. This is a common pattern we'll see over and over. One core will process the whole
recording today. In Lesson 3 you'll hand different ranges of the same recording to different workers. Later we may hand
individual elements to cores in a GPU.

Create a console project with a .NET 9 or newer SDK and add BenchmarkDotNet. We'll be benchmarking from the start,
because again efficiency is the only reason to do this!

```sh
dotnet new console -n ParallelLab
cd ParallelLab
dotnet add package BenchmarkDotNet --version 0.15.8
```

Use the following `Program.cs`. The two generated streams repeat at different periods, so you can reproduce any
expected sample from its index. The first pass checks a whole recording before the benchmarks start.

```csharp
using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

const int sampleLength = 100_003;
float[] x = SensorMap.Samples(sampleLength, 17);
float[] y = SensorMap.Samples(sampleLength, 7);
float[] z = new float[sampleLength];
Array.Fill(z, float.NaN);
SensorMap.TransformRange(x, y, z, 2, 0, sampleLength);
for (int i = 0; i < sampleLength; i++)
    if (z[i] != 2 * (i % 17) + i % 7)
        throw new Exception($"Incorrect sample at index {i}.");
Console.WriteLine($"Verified {sampleLength:N0} samples.");

BenchmarkSwitcher.FromTypes([typeof(SensorBenchmarks)]).Run(args);

public static class SensorMap
{
    public static float[] Samples(int length, int period)
    {
        var samples = new float[length];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = i % period;
        return samples;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void TransformRange(float[] x, float[] y, float[] z,
                                      float a, int start, int end)
    {
        for (int i = start; i < end; i++)
            z[i] = a * x[i] + y[i];
    }
}

public class SensorBenchmarks
{
    [Params(100, 100_000, 10_000_000)]
    public int Length { get; set; }

    private float[] x = [];
    private float[] y = [];
    private float[] z = [];
    private const float a = 2;

    [GlobalSetup]
    public void SetUp()
    {
        x = SensorMap.Samples(Length, 17);
        y = SensorMap.Samples(Length, 7);
        z = new float[Length];
    }

    [Benchmark(Baseline = true)]
    public void Serial() => SensorMap.TransformRange(x, y, z, a, 0, Length);
}
```

## Measure one complete transform

Predict how **time per sample** will change across 100, 100,000 and 10,000,000 samples. The three float arrays
span about 120 MB in the largest case.

@TODO: we were asking "How might that change the cost of a pass compared with inputs that fit in cache?" but we haven't
said what a "cache" is yet. We can refer to the CS149 lecture, I think the first one. Need to check, and figure out
where to introduce that. I feel like it's not right here.

BenchmarkDotNet calls `SetUp` to generate the inputs and allocate the output before measurement. Each timed call to
`Serial` is one complete pass over those arrays. Keep that boundary when you compare implementations later.

### Choose a benchmark run

Run from the project directory in Release mode, outside a debugger or IDE. The first `--` passes the remaining arguments
to`BenchmarkSwitcher`. The quoted `"*"` selects every benchmark in this
project. [BenchmarkDotNet command-line guide](https://benchmarkdotnet.org/articles/guides/console-args.html)

| When                                     | Command                                             | What to look for                                                                                                |
|------------------------------------------|-----------------------------------------------------|-----------------------------------------------------------------------------------------------------------------|
| **Dry** — after writing or changing code | `dotnet run -c Release -- --job Dry --filter "*"`   | One measured invocation per method and input size. Did the checks pass, and did every case run?                 |
| **Short** — while exploring a prediction | `dotnet run -c Release -- --job Short --filter "*"` | A few warmups and measurements give a rough sense of the differences. Close results can change later.           |
| **Full** — for your lab report           | `dotnet run -c Release -- --filter "*"`             | Omitting `--job` uses the default warmup and measurement strategy. Use these stats to support your conclusions. |

Do a dry run now. Once all three lengths work, collect a full run under comparable machine load. Save its environment
header and Markdown summary from `BenchmarkDotNet.Artifacts/results/` with your report before starting another
experiment.

## Write the lab report

This one is gonna seem pretty simplistic, but it's good to get off to a good start. Use this format throughout the
course. A short report should give a classmate enough information to repeat your experiment and decide whether your
conclusion follows from the numbers.

1. **Question and prediction.** What did you vary? What did you expect, and why? For this run the variable is array
   length.
2. **Method and correctness.** Record the command you ran and copy the environment header, which lists the OS, .NET and
   BenchmarkDotNet versions. Include your CPU model from system settings if the header says `Unknown processor`.
   Describe the inputs, the work inside one timed call and the checks that passed. Explain how you verified every output
   from its index.
3. **Results.** Include the three rows with their units. **Mean** estimates elapsed time per full transform. **StdDev**
   describes the spread of the measured times. **Error** is the half-width of BenchmarkDotNet's default 99.9% confidence
   interval for the mean. Add an **ns per sample** column by converting each mean to nanoseconds and dividing by its
   own length. For example, a hypothetical 40 µs for 100,000 samples gives 40,000 / 100,000 = 0.40 ns per sample.
4. **Interpretation and next test.** Cite two rows and say whether time per sample changed as you predicted. Convert
   StdDev to ns per sample the same way. Is the change large relative to the spread within each row? If the pattern is
   unclear or BenchmarkDotNet flags noisy measurements, repeat under comparable conditions and keep both summaries.
   Distinguish what you observed from a possible cause you could test.

Finish by predicting which of your three lengths is most likely to benefit from splitting the loop between two CPU
threads. Keep that prediction for the threading lab. In [Lesson 2](02-processor-basics.md), bring your three benchmark
rows and inspect the instructions your CPU ran for the serial loop.

<details>
<summary>Complete working example</summary>

Read the [complete program](examples/01-intro/Program.cs). Run it from
the [example directory](examples/01-intro/).

```sh
dotnet run -c Release -- --job Dry --filter "*"
```

</details>
