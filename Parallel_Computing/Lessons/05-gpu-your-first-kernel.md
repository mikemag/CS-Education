# 5. GPU: your first kernel

In [Lesson 4B](04b-advanced-simd.md#use-a-mask-to-replace-faulty-samples), one CPU thread held four sensor samples in a
vector. When we asked “is this sample below zero?”, we got four answers at once. Today we'll write our familiar sensor
map from the point of view of **one GPU thread**.

Back in Lesson 3 we gave each CPU worker a range and a loop. On the GPU we can ask for a million threads in one
**launch**. We give them all the same method, called a **kernel**. Each thread runs the method once and handles at most
one sample with no looping. Here's the whole kernel.

```csharp
static void MyMap(
    ArrayView1D<float, Stride1D.Dense> x,
    ArrayView1D<float, Stride1D.Dense> y,
    ArrayView1D<float, Stride1D.Dense> z, int length, float scale)
{
    long i = Grid.Index * Group.Dimension + Group.Index;
    if (i < length)
        z[i] = scale * x[i] + y[i];
}
```

This is a classic example of a very simple GPU kernel. You'll see it repeated anywhere you read about GPUs.

You know the last line. The three `ArrayView1D` arguments let a thread read the two recordings and write its answer
using familiar array syntax. In our CPU loop, `i` started at zero and went up by one each time through the loop.
There's no loop in our kernel, so how does each thread get its own `i`?

## Give every sample a thread

Let's run the kernel on 67 samples and ask for threads in groups of 64. CUDA calls each group a **block**, and all the
blocks in one launch make up a **grid**. We need two blocks. The first has enough threads for samples 0 through 63,
and the second can take care of the last three.

The CPU (the **host**) starts with two C# arrays. Many GPUs have their own memory, so our program copies the inputs
into buffers the GPU (the **device**) can use. After the kernel finishes, it copies the result back to a C# array.
Those copies take extra time and code which we won't show here. You can find it in the example code.

Here's how the host queues the launch on a **stream**, passing in views of the three GPU buffers, the recording length
and our usual scale of 2.

```csharp
const int length = 67;
const int threadsPerBlock = 64;
int blocks = (length + threadsPerBlock - 1) / threadsPerBlock;
var config = new KernelConfig(blocks, threadsPerBlock);
stream.Launch(in config, _ => MyMap(dx.View, dy.View, dz.View, length, 2f));
```

Here's the grid we just launched. Each box is a block. Read down a column to follow one thread.

```text
                      Block 0 (Grid.Index = 0)     Block 1 (Grid.Index = 1)
                     ┌─────────────────────────┐  ┌─────────────────────────┐
Thread (Group.Index) │   0   1   2   3   …  63 │  │   0   1   2   3   …  63 │
Computed index i     │   0   1   2   3   …  63 │  │  64  65  66  67   … 127 │
Write to z[i]?       │ yes yes yes yes   … yes │  │ yes yes yes  no   …  no │
                     └─────────────────────────┘  └─────────────────────────┘
```

Look at block 0 first. Each thread can read `Grid.Index` to get its block number, so all 64 threads in this box get 0.
Each can also read `Group.Index` to get its own position in the block. Those positions run from 0 to 63. In block 0
the positions happen to match the sample indices exactly.

Now follow the recording from sample 63 to sample 64. We've crossed into block 1. Its first thread has `Group.Index`
0, just like the first thread of block 0. How far into the recording should it start? One whole block of 64 samples.
That's the multiplication in our kernel. `Grid.Index * Group.Dimension` gives the start of the block, because
`Group.Dimension` is the number of threads per block. Adding `Group.Index` moves us to this thread's sample.

For the last sample, thread 2 in block 1 gets `i = 1 * 64 + 2 = 66`. Its neighbor gets 67. Both threads run the kernel,
but only the first passes `i < length`. All the remaining threads in that block skip the reads and the write.
The `_` in our launch can stay unused because each thread computes `i` for itself.

**Try it.** In your copy of [SensorKernels.cs](examples/05-gpu-execution/SensorKernels.cs), write the body of `MyMap`
using the kernel above. [Program.cs](examples/05-gpu-execution/Program.cs) selects the GPU and runs the example on both
recordings. Use the [run command for your GPU](examples/README.md#run-lesson-5-on-your-gpu) from the project directory.
On macOS with Metal, that's

```sh
dotnet run -c Release
```

Here’s what I saw on my M4 Max laptop.

```text
Running on Apple M4 Max (Metal)
67 samples, 2 blocks of 64 threads.
Verified 67 samples. Last result: 33.
```

Where did 33 come from? The host filled the inputs with `x[i] = i % 17` and `y[i] = i % 7`. At index 66 those values are
15 and 3. So the last thread with work wrote `2 * 15 + 3`. The host checked all 67 answers. Your `Running on` line tells
you which GPU did the work. If the program can't find one, use
the [GPU verifier](../GPU/examples/csharp/ILGPU_Verify/README.md) to find a working backend on your machine.

If you opened a CUDA C++ program now, you'd recognize our kernel. Here it is with CUDA's names.

```cpp
__global__ void map(const float* x, const float* y, float* z, int length, float scale)
{
    int i = blockIdx.x * blockDim.x + threadIdx.x;
    if (i < length)
        z[i] = scale * x[i] + y[i];
}
```

Read the first line inside the braces as “my block, times threads per block, plus my thread within the block.”
NVIDIA's [vector-add example](https://docs.nvidia.com/cuda/cuda-programming-guide/02-basics/intro-to-cuda-cpp.html#thread-and-grid-index-intrinsics)
uses those same three quantities. Its launch, `vecAdd<<<4, 256>>>`, asks for four blocks of 256 threads each. Our launch
would put `2, 64` between the chevrons. A thread can also ask how many blocks there are using `gridDim.x` in CUDA or
`Grid.Dimension` in ILGPU.

## That's it?

Yup, that's it. You made it, and you now know what GPU kernels look like and can run them.

I mean, yes, it's trivial work for each thread. Real kernels do more work per thread, but it'll still boil down to this
same pattern. You split your data into small pieces, give one piece to one thread, and then launch a ton of threads in
groups. Those threads each tend to do the same amount of work then end.

Now, go find the GPU song from Astro's Playroom and listen to it on a loop for a
while. [Youtube](https://www.youtube.com/watch?v=R2Ekz-Q7Ww0), [Apple Music](https://music.apple.com/us/song/im-your-gpu/1557546711), [Spotify](https://open.spotify.com/track/062dM8PV1qTh14i6Z2lK0O),
I'm sure there are others :)

## Where did our SIMD lanes go?

Our kernel reads like ordinary scalar C#. A thread with a sample to process doubles `x[i]`, adds `y[i]` and writes one
answer. So where's the SIMD we spent the last two lessons learning?

On an NVIDIA GPU, the first 32 threads of a block form a **warp**. The next 32 form another. Each thread occupies one
**lane** in its warp. When the GPU issues an instruction for the warp, each active lane carries it out on its own
values. That applies to the index calculation and the comparison as well as the multiply and add. In Lesson 4 we chose
where to use a vector type in a loop. Here the GPU gets parallel work from threads running the same kernel, and **all**
of the work is parallel. That's **SIMT**, *single instruction, multiple threads*.

We chose 64 threads per block. The hardware determines the warp width. Other GPU families use the term *subgroup* or
*SIMD group*, and the width can differ. Let's use NVIDIA's 32 lanes to see what happens at the end of our 67-sample
recording.

Both warps in block 0 have 32 samples to work on. The first warp in block 1 reaches the same `if` with only three
samples left. Follow it through the last answer we just checked.

| First warp of block 1 |     Lane 0 |     Lane 1 |     Lane 2 | Lanes 3–31 |
|-----------------------|-----------:|-----------:|-----------:|-----------:|
| Index `i`             |         64 |         65 |         66 |      67–95 |
| `i < 67`              |       true |       true |       true |      false |
| `2 * x[i] + y[i]`     | 2 × 13 + 1 | 2 × 14 + 2 | 2 × 15 + 3 |    skipped |
| Value written         |         27 |         30 |         33 |   no write |

In [4B's faulty-sample example](04b-advanced-simd.md#use-a-mask-to-replace-faulty-samples), we built a mask and used it
to choose a value in each lane. Here we wrote an ordinary `if`. Its condition tells us which lanes execute the store.
When threads in a warp take different paths through the code, we call that **divergence**. In our last block's *second*
warp, every thread skips the calculation. Does that warp diverge at this `if`?

Check your reasoning
against [NVIDIA's drawing of active warp lanes](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#active-warp-lanes).
For our second warp, you'd leave every lane unshaded inside the `if`. All 32 threads agree on the path.

## Where do a million threads fit?

The second recording in the same run has a million samples. At 64 threads per block, that launch asks for **15,625
blocks**. The kernel code is exactly the same, and the host checks a million answers this time. Where do all those
blocks run?

Start
with [NVIDIA's drawing of the grid](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#thread-hierarchy-grid-of-thread-blocks).
Each arrow represents a thread. Those are the workers our program asked for. Now look inside one box labeled **SM**
in [the hardware diagram](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#gpu-cpu-system-diagram).
That's a *streaming multiprocessor*. Like a CPU core, it has registers and units that do arithmetic. It can keep the
state of multiple warps handy. While one warp is waiting for data, the SM can issue an instruction from another ready
warp.

NVIDIA's [block scheduling figure](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#thread-block-scheduling)
connects those two pictures. Each block's warps run on one SM. An SM can have several blocks in progress and take on
more as resources become available. Our blocks can run in any order because each writes to its own part of the
recording. We can size the grid to cover the data and let the GPU assign blocks to the SMs it has.

## Did we save the caller any time?

We've checked a million answers. Now suppose you're the caller. You have two C# arrays and you want the result back.
What should we time? The answer changes if those recordings already live on the GPU because another kernel just produced
them.

Let's measure both cases with the same kernel. We've worked out a global sample index by hand. This time we'll let ILGPU
hand one to each thread.

```csharp
static void Map(
    Index1D index,
    ArrayView1D<float, Stride1D.Dense> x,
    ArrayView1D<float, Stride1D.Dense> y,
    ArrayView1D<float, Stride1D.Dense> z, float scale)
{
    z[index] = scale * x[index] + y[index];
}
```

For `MyMap` we chose the number and size of the blocks and calculated the index ourselves. ILGPU calls that an
**explicitly grouped** launch. We could also have used `Grid.GlobalThreadIndex` as shorthand for our calculation. For
`Map`, the host gives ILGPU the recording length and passes the supplied `index` straight to the kernel.

```csharp
stream.Launch((Index1D)Length, index => Map(index, dx.View, dy.View, dz.View, 2f));
```

ILGPU chooses a group size and supplies a global `Index1D` from 0 through `length - 1`. That's an **implicitly grouped**
launch. Either way, we get one answer per sample.

We'll put the CPU methods from Lessons 3 and 4 in the same BenchmarkDotNet run as the GPU. All get the same inputs and a
scale of 2. Before timing, the program checks every answer from every method. Benchmark setup allocates the buffers and
warms up the GPU with one launch.

First, suppose the inputs already live on the GPU and the next kernel can use the result there. What does one completed
map cost? `stream.Launch` queues the kernel, and `Synchronize` waits for the stream to finish. The GPU runs it
asynchronously, and if you want to you could do other work on the CPU while that happens. In this simple example our CPU
just sits around and waits.

```csharp
[Benchmark]
public void GpuResident()
{
    stream.Launch((Index1D)Length, index => Map(index, dx.View, dy.View, dz.View, 2f));
    stream.Synchronize();
}
```

Without the `Synchronize` line, the host could return from the method while the GPU was still working. Keeping the wait
inside the benchmark lets us time the completed recording. You can spot the corresponding wait
in [NVIDIA's CPU and GPU synchronization example](https://docs.nvidia.com/cuda/cuda-programming-guide/02-basics/intro-to-cuda-cpp.html#synchronizing-cpu-and-gpu).

Now put the caller's two C# arrays back in the picture. We have to copy both inputs to the device and copy the result
back. The arrays and device buffers were allocated during setup, so this method measures just those copies, the launch
and the wait.

```csharp
[Benchmark]
public void GpuUploadThroughReadback()
{
    dx.CopyFromCPU(x);
    dy.CopyFromCPU(y);
    stream.Launch((Index1D)Length, index => Map(index, dx.View, dy.View, dz.View, 2f));
    stream.Synchronize();
    dz.CopyToCPU(output);
}
```

Stay in the [Lesson 5 project](examples/05-gpu-execution/). Append the same BenchmarkDotNet arguments you used in the
CPU lessons to your GPU run command. On macOS with Metal, run

```sh
dotnet run -c Release -- --filter "*"
```

The [full BenchmarkDotNet report](examples/05-gpu-execution/benchmark-results.md) has all 39 cases at the same three
recording sizes as the CPU lessons. The full run took about 12 minutes on my M4 Max. For a quick check that all the
cases run, add `--job Dry`. The times below are means per completed recording from the full run.

| Method                       | 100 samples | 100,000 samples | 10,000,000 samples |
|------------------------------|------------:|----------------:|-------------------:|
| Serial loop                  |    0.031 µs |         25.4 µs |           2,568 µs |
| Two explicit threads         |     33.6 µs |         45.2 µs |           1,336 µs |
| Two workers, chunks of 4,096 |      1.3 µs |         14.2 µs |           1,321 µs |
| SIMD, one thread             |    0.021 µs |         21.1 µs |           2,135 µs |
| SIMD, two threads            |     32.5 µs |         41.6 µs |           1,110 µs |
| GPU, resident buffers        |     95.0 µs |         94.4 µs |             353 µs |
| GPU, upload through readback |     97.1 µs |          273 µs |          16,613 µs |

At 100 samples, the serial loop finished in 0.031 µs. Even with the inputs already on the GPU, launching and waiting for
the result took 95 µs. There's very little arithmetic in that recording to pay for a launch.

At ten million samples, the two-thread SIMD version took 1,110 µs. The GPU took 353 µs with the data on the device, or
16,613 µs when we included the copies. Which time answers our caller's question?

Now suppose the caller only wants the **largest** value in the output. In 4B we combined four lanes into one maximum.
Suppose we leave this recording on the GPU and find its maximum there, too. How many values would we finally need to
copy back?
