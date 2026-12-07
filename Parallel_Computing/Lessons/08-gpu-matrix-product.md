# 8. One GPU thread per output

**32.362 ms on one CPU thread. 1.750 ms on the GPU.** Both computed the rectangular layer from Lesson 7 on an Apple M4 Max. We started with the input arrays on the CPU and stopped when the caller had the output array back. Even with the copies, the GPU ran the familiar dot-product loop about **18.5× faster**.

## Which output does a thread own?

In Lesson 5, thread `i` wrote sample `i`. We can use exactly that rule here. Lesson 7 already stores the output matrix in one long array, one row after another. **Give thread `i` the job of writing `c[i]`.** [Lesson 5’s thread numbering](05-gpu-your-first-kernel.md#gpu-launch-grid)

Take `C[50,87]`, the answer we know is −100. Each row has `N = 512` entries. The first 50 rows occupy `50 × 512 = 25,600` entries, so row 50 starts at offset 25,600. Move 87 places along it. **Thread 25,687 owns that answer.** The next thread, 25,688, owns the cell immediately to its right.

![A zoom into row 50 of the rectangular output shows columns 87 and 88 at flat offsets 25,687 and 25,688. In block 401, local threads 23 and 24 have those global IDs and write those two cells.](figures/matmul-flat-output.svg)

Read the drawing back the way the kernel does. We use Lesson 5’s 64 threads per block. ILGPU supplies `Grid.Index` (the block number), `Group.Dimension` (threads per block), and `Group.Index` (the thread number within its block). For thread 23 in block 401, `401 × 64 + 23 = 25,687` gives its output index. Dividing that index by 512 tells us how many complete rows came before it. The quotient is **row 50** and the remainder is **column 87**. Those are the row of A and the column of B this thread needs.

## The CPU loop and the GPU kernel

Read across the listings. On the left, Lesson 7’s outer loops choose `row` and `col`. On the right, a GPU thread recovers them from `outputIndex`. Follow both listings from `float sum = 0` to the store in `c`.

The host supplies `a`, `b`, and `c` as views of flat GPU buffers. Here `M = 384` is the number of input examples, `K = 256` is the number of features in each dot product, and `N = 512` is the number of output columns. The host uses `M` to size the output and the launch. The kernel needs just `K` and `N` to find its operands.

<table>
<tr><th>CPU · one call for all outputs</th><th>GPU · one thread per output</th></tr>
<tr>
<td valign="top"><pre><code>public static float[] Multiply(
    float[] a, float[] b,
    int M, int K, int N)
{
    var c = new float[M * N];
    for (int row = 0; row &lt; M; row++)
    {
        for (int col = 0; col &lt; N; col++)
        {</code></pre></td>
<td valign="top"><pre><code>internal static void MultiplyOneOutput(
    View a, View b, View c, int K, int N)
{
    long outputIndex = Grid.Index
        * Group.Dimension + Group.Index;
    if (outputIndex &gt;= c.Length)
        return;
    long row = outputIndex / N;
    long col = outputIndex % N;</code></pre></td>
</tr>
<tr>
<td valign="top"><pre><code>            float sum = 0;
            for (int k = 0; k &lt; K; k++)
                sum += a[row * K + k]
                     * b[k * N + col];
            c[row * N + col] = sum;
        }
    }
    return c;
}</code></pre></td>
<td valign="top"><pre><code>    float sum = 0;
    for (int k = 0; k &lt; K; k++)
        sum += a[row * K + k]
             * b[k * N + col];
    c[outputIndex] = sum;
}</code></pre></td>
</tr>
</table>

At `k = 37`, thread 25,687 reads `A[50,37]` and `B[37,87]`, just as the CPU did. Thread 25,688 uses that same input and the next weight, `B[37,88]`. Each thread accumulates all 256 terms in its own `sum` and writes its output once. [Runnable kernel](examples/08-gpu-matmul/MatrixKernels.cs)

## The host chooses the launch

Our layer has `384 × 512 = 196,608` outputs. With 64 threads per block that takes exactly **3,072 blocks**. We chose 64 to reuse Lesson 5’s launch. The matrix dimensions determine how many outputs we need. Here’s the launch with the counts for this layer filled in. The host has uploaded the inputs, allocated `c`, and obtained `stream` from the accelerator.

```csharp
const int threadsPerBlock = 64;
int blockCount = 3072;
var flatConfig = new KernelConfig(blockCount, threadsPerBlock);
stream.Launch(in flatConfig, _ => MultiplyOneOutput(a, b, c, K, N));
```

## Run the comparison

From [the GPU example directory](examples/08-gpu-matmul/), use the .NET 10 SDK and the backend you set up for [Lesson 5](examples/README.md#run-lesson-5-on-your-gpu).

Start with the rectangular layer and this lesson’s kernel. Choose the command for your backend.

| Backend | Run Lesson 8 |
|---|---|
| Metal | `dotnet run -c Release -- 8` |
| CUDA | `dotnet run -c Release -p:ILGPUBackend=Cuda -- 8` |
| OpenCL | `dotnet run -c Release -p:ILGPUBackend=OpenCL -- 8` |

Look for `C[50,87] = -100` in the CPU reference and `Lesson 8: verified 384 x 512 outputs (K = 256).` when the GPU check passes. The `-- 8` run times both CPU loops and this GPU kernel. To include the GPU kernels from Lessons 9 and 10 in the same rectangular comparison, replace `8` with `10`. Use `square` for Lesson 7’s 3,072-square benchmark. Its first two bars compare the two thread assignments we’ll study in Lesson 9.

## How much time goes into getting the answer back?

In the M4 Max run below, the Lesson 8 kernel took **0.318 ms** with the inputs and output buffer already on the GPU. That timer covers launch through completion. Starting with CPU arrays and returning a CPU array took **1.750 ms**, including allocation, upload, and readback. Compare that second time with the CPU bars. All five bars start and end with the data in the same place. Each is the median of 15 calls after three warm-ups. [Timing code](examples/08-gpu-matmul/Program.cs)

![End-to-end times for the rectangular layer. The CPU loop orders took 32.362 and 26.577 ms. The across-row GPU kernel took 1.750 ms, the down-column kernel 0.789 ms, and the shared-tile kernel 0.533 ms. The lower panel enlarges the three GPU bars.](figures/matmul-end-to-end.svg)

For the two flat mappings, the order depends on what we time. Down a column finished first in the end-to-end chart. With the buffers already on the GPU, across a row finished first on the same inputs (0.318 ms versus 0.368 ms). In [Lesson 9](09-gpu-neighboring-threads.md) we’ll use the resident timer and follow neighboring threads through one load to see which addresses they request together.
