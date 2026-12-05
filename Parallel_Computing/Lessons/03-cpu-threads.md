# 3. CPU Threads

Open `ParallelLab` and find the prediction in your Lesson 1 report. In [Lesson 2](02-processor-basics.md), you traced
one instruction stream.

Now we're going to give two software threads their own ranges of the same recording. Before you run anything, write
down which of the three Lesson 1 lengths you think will be the first to benefit, and why. We'll try a hand split,
then give .NET one sample at a time or a whole range. Lemme know how your guess holds up.

## What does a CPU thread own?

Threads exist within processes. When you run a program the OS creates a process with its own memory, and creates one
thread to run `main`. The arrays `x`, `y` and `z` live in that memory. Creating a second thread in the process lets two
sequences of instructions use the same arrays without making copies.

Each thread has its own execution context and its own stack. The OS tracks whether it is ready to run or is waiting, say
on IO, and swaps threads on and off cores as necessary via **context switching**. So you can have more threads than
cores and the OS takes care of attempting to run them fairly.

Each invocation of `TransformRange` can therefore have its own loop index `i` even though both invocations write into
the same `z`.

Two runnable threads can take turns on one core. With more available cores their loops can also advance at
the same time. Threads don't run at the same apparent speed and two threads doing the same amount of work may finish at
different times in any order.

Later, when you assign GPU work, you'll use this same reasoning to decide which output each worker owns and when it's
safe to use the result.

## Creating threads

There are lots of ways to create threads, and it varies by language. For C# we can create them explicitly, or use one of
many built-in libraries to create and manage them. We'll do two ways here: explicit, and via the Task Parallel Library
(TPL) described
in [Microsoft's guide to data parallelism](https://learn.microsoft.com/en-us/dotnet/standard/parallel-programming/data-parallelism-task-parallel-library).

If you want to learn more ways consider googling these: C# thread pool, C# Task.Run, C# plinq.

## Split the recording by hand

Keep `Serial`, `SetUp` and the three `Length` values from Lesson 1. Add this method inside `SensorBenchmarks`. The
caller already has a thread, so creating **one** new thread gives you two workers for this operation.

```csharp
[Benchmark]
public void TwoThreads()
{
    void TransformRange(int start, int end) =>
        SensorMap.TransformRange(x, y, z, a, start, end);

    int middle = z.Length / 2;
    var worker = new Thread(() => TransformRange(0, middle));
    worker.Start();
    TransformRange(middle, z.Length);
    worker.Join();
}
```

We've done something seemingly obvious and easy here, but it's critical: **each thread operates on a different piece of
the output**. We're going to stay embarrassingly parallel here, and this is one easy way to do it. We've given each
thread **ownership** of a piece of the output, and we'll make it a rule that we maintain.

Let's trace five elements ove two threads. If the caller has written 12 to `z[4]`, could `z[1]` still hold `NaN`? Follow
`worker.Start()` down both sides of the [five-sample split](#five-sample-join). This is one possible order for the two
threads.

<a id="five-sample-join"></a>

![For five samples the new thread owns indices 0 and 1, and the caller owns 2 through 4. While the caller waits at Join, the shared output can be 0, NaN, 6, 9, 12. The new thread writes 3 at index 1 and finishes before Join returns.](figures/thread-join.svg)

Find the last write to the new thread's half. What guarantees that `z[1]` holds its expected value of 3 when
`TwoThreads` returns? If you move `Join()` immediately after `Start()`, can the two halves overlap? What if you remove
`Join()` instead?

## Check the result before you time it

We've been assuming there are no bugs in our code. That's usually a bold assumption, but as you work on parallelizing an
algorithm it's easy to introduce even more bugs. What if we get the bounds wrong here and there? You might end up with a
wicked-fast impl that's only fast because it does half the work!

Add this ordinary method inside `SensorBenchmarks`. Save a copy of the serial answer, then fill the destination with
`NaN` before each candidate runs. If a candidate skips the last sample of an odd-length array, the last slot will still
hold `NaN` and the check will fail.

```csharp
public void CheckResults()
{
    Serial();
    float[] expected = (float[])z.Clone();
    Action[] candidates = [TwoThreads];
    foreach (Action candidate in candidates)
    {
        Array.Fill(z, float.NaN);
        candidate();
        for (int i = 0; i < z.Length; i++)
            if (z[i] != expected[i])
                throw new Exception($"{candidate.Method.Name} failed at index {i} of {Length}.");
    }
}
```

In `Program.cs`, insert these lines just before your existing `BenchmarkSwitcher` call. The odd lengths test the hand
split. Later, 63, 64 and 65 will test a partial chunk, an exact chunk and a one-sample tail. Keep Lesson 1's
generated-data check as an independent check on the serial range method.

```csharp
foreach (int length in new[] { 0, 1, 5, 63, 64, 65, 1_003, 4_097, 5_000_001 })
{
    var check = new SensorBenchmarks { Length = length };
    check.SetUp();
    check.CheckResults();
}
Console.WriteLine($"Checks passed. Available logical processors: {Environment.ProcessorCount}");
```

Run `dotnet run -c Release -- --job Short --filter "*Serial" "*TwoThreads"` for a first look. How did your guess hold
up?

## Give the same work to `Parallel.For`

Instead of using threads manually we'll go ahead and let TPL take over for us, and instead of picking a midpoint we'll
tell it what to do for one index. TPL partitions iterations among workers and can reuse threads in something called a
*thread pool* which lets it have a bunch of threads without creating and destroying them over and over. A worker can
process many indices, and the calling thread can participate. `Parallel.For` returns after all iterations finish.

Add the following members to `SensorBenchmarks`. Creating the options once keeps configuration outside the timed
methods. Each parallelism cap gets a name in the results table, so you can compare the caps without repeating the serial
benchmark for each one.

```csharp
private readonly ParallelOptions one = new() { MaxDegreeOfParallelism = 1 };
private readonly ParallelOptions two = new() { MaxDegreeOfParallelism = 2 };
private readonly ParallelOptions available = new() { MaxDegreeOfParallelism = Environment.ProcessorCount };

private void TransformWith(ParallelOptions options)
{
    Parallel.For(0, z.Length, options, i => z[i] = a * x[i] + y[i]);
}

[Benchmark] public void ParallelForOne() => TransformWith(one);
[Benchmark] public void ParallelForTwo() => TransformWith(two);
[Benchmark] public void ParallelForAvailable() => TransformWith(available);
```

`MaxDegreeOfParallelism` is an upper bound on how many threads are used, not a guarantee. At one you can compare with
the serial version and get a feel for the overhead of TPL. At two, compare to `TwoThreads` which starts and joins a
fresh thread per recording. TPL has a thread pool and reuse threads. `Environment.ProcessorCount` gives the number of
logical processors available to the process. Check it against your hardware.

Suppose we run `ParallelForAvailable` on 15 samples with at least three logical processors available.
In [one possible run](#parallel-for-samples), two pool threads help the caller. Read down each column.
Where do you see one thread picking up more samples while the others are still working?

<a id="parallel-for-samples"></a>

![Time flows downward through three staggered columns. The caller handles 0–2 and later 5–6, pool thread 1 handles 3–4 and later 7–9, and pool thread 2 handles 10–11 and later 12–14. Each number is one call for one sample.](figures/parallel-for-samples.svg)

Each number is a separate call to the loop body. Seeing three indices together tells us that one thread handled
them in succession. How TPL handed out those indices internally is up to it. On another run, a different number
of threads could take different portions of the recording. Every sample still gets its own answer in `z`.

Add the three `ParallelFor` methods to `candidates` so we can make sure they work! For another quick comparison, use the
Short run above with `--filter "*Serial" "*ParallelFor*"`. Surprising?

## How much work belongs in one `Parallel.For` iteration?

`ParallelForTwo` gives the loop body one sample per call. What would happen if it received, I don't know, 64 samples
per call? At length 130, that would take three calls to `TransformRange`, covering indices `[0, 64)`, `[64, 128)` and
`[128, 130)`. Those are three **chunks**. With the cap still set to two, a worker can process several chunks over the
course of the loop.

Add these members to `SensorBenchmarks`. This time the `Parallel.For` index is a **chunk number**. Multiplying it by the
chunk size gives the first sample in that chunk. Work out the bounds of the last chunk by hand before you run the code.

```csharp
private void TransformInChunks(int chunkSize)
{
    int chunkCount = z.Length / chunkSize;
    if (z.Length % chunkSize != 0)
        chunkCount++;

    Parallel.For(0, chunkCount, two, chunk =>
    {
        int start = chunk * chunkSize;
        int count = Math.Min(chunkSize, z.Length - start);
        SensorMap.TransformRange(x, y, z, a, start, start + count);
    });
}

[Benchmark] public void Chunk1() => TransformInChunks(1);
[Benchmark] public void Chunk64() => TransformInChunks(64);
[Benchmark] public void Chunk4096() => TransformInChunks(4_096);
[Benchmark] public void Chunk5Million() => TransformInChunks(5_000_000);
```

Check your last chunk against the [three calls to `TransformRange`](#parallel-for-chunks). With the cap at two,
the caller and one pool thread share the recording in this run. Read down each column. This time each card is
a whole chunk. Which thread writes sample 129?

<a id="parallel-for-chunks"></a>

![Time flows downward. The caller’s chunk 0 shows sample cells 0, 1, …, 63. The pool thread’s chunk 1 shows 64, 65, …, 127. Below it, chunk 2 fits just two cells, 128 and 129.](figures/parallel-for-chunks.svg)

After the pool thread finishes chunk 1, it picks up chunk 2. Its loop starts at `2 * 64 = 128`, with two samples left.
That thread processes both before the call returns. Another run could give chunk 2 to the caller. We chose how many
samples belong to each call, and TPL still chooses which thread makes it.

Add the four chunk methods to `candidates`. Predict which sizes will leave enough chunks for two workers at each
recording length. A larger chunk spreads the cost of each loop-body call across more samples, but leaves fewer chunks
to share. At 100,000 samples, `Chunk5Million` puts the entire recording in one chunk. At 10,000,000 it produces two
equal ranges, exactly the split in `TwoThreads`. The TPL can group iterations internally in either version. The chunk
size here controls how many samples *your loop body* processes per call.

What if we had to do different work for each index, and what if we get unlucky and end up with all the data which takes
longer to process in the same chunk?

## Find where threading pays off

At this point it should be clear that threading has a cost. It takes time to make and join threads, it may take
time to split up work or recombine it, etc. They're by no means free.

*And we only do this for efficiency, right?* So, for this problem, where do threads help and are they helping enough?

For each version, what work happens once per recording, once per chunk, and once per sample?

1. **Collect a full run for the report** -- run `dotnet run -c Release -- --filter "*"` from `ParallelLab` outside a
   debugger.
   Save the Markdown summary from `BenchmarkDotNet.Artifacts/results/` with your Lesson 3 report.

2. **Compare like sizes** -- for each threaded row, calculate **speedup = serial mean / threaded mean**, using the same
   length, run and time units. For example, if serial took 60 µs and two threads took 40 µs, speedup would be 1.5×. A
   speedup below 1 means you waited longer. BenchmarkDotNet's `Ratio` column uses the opposite direction, with the
   baseline in the denominator.

3. **Narrow the boundary** -- choose one implementation which lost at one length and won at the next and add a length
   between them to `[Params]` and run again. If it never crossed, test another length near its closest result or report
   that you found no crossover in the tested range. Repeat a close result under comparable load. Keep both summaries and
   use `Error` and `StdDev` to judge how confidently you can call a winner.

4. **Try different worker caps.** try different worker caps with the loop in `TransformInChunks` beyond 1, 2, and all
   available. Which cap works best on your machine?

5. **Try different chunk sizes.** switch back to `two` and keep the recording length fixed. That's a pretty big jump
   from 4,096 to 5,000,000. What happens somewhere in between? How would you decide on a value?

6. **Why no inlining?** -- we have `NoInlining` on `TransformRange`? Why? What if you take it off?

## Write the lab report

Use the [Lesson 1 report format](01-intro.md#write-the-lab-report). Include your prediction, correctness checks,
environment, processor limit and results table with units. Finish by answering one question. **For a recording of each
tested length on your machine, which implementation would you use, and how much time would it save or cost?**

Justify your answer with results of your experiments above. Tell us what other measurements could help you better
understand the pros/cons of threads. Also, a result that's too close to call or no win at any tested size is
valid!

**How much did chunk size matter?** For each length, compare the four chunk means with `ParallelForTwo`. Divide the
per-element mean by each chunk mean to get speedup over the per-element loop at the same cap. `Chunk1` shows what the
range calculation and call to a one-sample loop cost together. Which chunk sizes gave a measurable improvement? Use the
chunk counts to explain where a larger chunk left too little work for a second worker. At 10,000,000 samples, compare
`Chunk5Million` with `TwoThreads` as well. Both give the same two ranges to the same scalar loop. Is the timing
difference large relative to the measured spread?

Keep the range method. In [Lesson 4](04-cpu-simd.md), you'll try to make one worker process several samples per
instruction, then combine that change with the two-thread split.

<details>
<summary>Complete working example</summary>

Read the [complete program](examples/03-cpu-threads/Program.cs). Run it from
the [example directory](examples/03-cpu-threads/).

```sh
dotnet run -c Release -- --job Dry --filter "*"
```

</details>
