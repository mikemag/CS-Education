# 8. One GPU thread per output

The first bar in Lesson 7 used the simplest GPU kernel. Here’s how it assigns work in our rectangular dense layer. Take the three CPU loops and give each thread a `(row, col)` pair. The launch now does the work of the two outer loops. Each thread still does all 256 iterations of the dot product and writes one answer. Let's locate the thread that writes `C[50,87]`.

![The 384 by 512 output contains 24 by 32 blocks. An enlargement of block 101 shows the thread at local row 2 and column 7 writing global row 50 and column 87.](figures/matmul-edge-block.svg)

On the left, the grid lines group blocks four across and four down so the whole output fits on the page. The amber square is **one block's 16 × 16 patch**. Inside the enlargement each square is **one thread's output**. This first version numbers threads *down* each column of the patch. Local thread 114 is seven full columns and two rows into the eighth: `114 / 16 = 7`, `114 % 16 = 2`. Here `/` is integer division and `%` gives the remainder.

## The host chooses the launch

The caller passes `m = 384`, `n = 512`, `K = 256` and chooses `width = 16`. It uploads the inputs and supplies `a`, `b` and `c` as views of the device buffers. `stream` is the accelerator stream that queues the work. Here are the host lines for the first kernel:

```csharp
int blockRows = (m + width - 1) / width;
int blockCols = (n + width - 1) / width;
var config = new KernelConfig(blockRows * blockCols, width * width);
stream.Launch(in config, _ => RowsFirst(a, b, c, m, n, K, width, blockCols));
```

The host computes **24 block rows × 32 block columns**, then launches 768 blocks of 256 threads each. It passes `blockCols = 32` into the kernel so any block can recover its position from its number. ILGPU supplies two IDs at execution time: `Grid.Index` identifies the block and `Group.Index` identifies the thread inside it. Block 101 is block row `101 / 32 = 3` and block column `101 % 32 = 5`.

## The thread computes the cell

In this method `View` is our alias for a dense, one-dimensional `float` buffer view. The host supplies every parameter in the signature. The kernel derives `localRow` and `localCol` from its thread ID, adds them to the block origin, then creates its own `sum` and loop counter `k`.

```csharp
internal static void RowsFirst(View a, View b, View c, int m, int n, int K,
    int width, int blockCols)
{
    int block = (int)Grid.Index;
    int localRow = Group.Index % width;
    int localCol = Group.Index / width;
    int row = (block / blockCols) * width + localRow;
    int col = (block % blockCols) * width + localCol;
    if (row >= m || col >= n)
        return;

    float sum = 0;
    for (int k = 0; k < K; k++)
        sum += a[row * K + k] * b[k * n + col];
    c[row * n + col] = sum;
}
```

For thread 114 the origin is `(3*16, 5*16) = (48,80)`. Add `(2,7)` to get `(50,87)`. The write lands at `c[50*512 + 87]`, offset **25687**. Threads can read the same input while computing different sums. Each valid output has one writer.

**At an edge**, the host rounds up the block count and the kernel checks both coordinates. The tiny run uses two rows, three columns and width 2. Its rightmost block covers columns 2 and 3:

```text
                     column 2       column 3
row 0                  c[2]         skip  →  flat offset 3 would hit C[1,0]
row 1                  c[5]         skip  →  flat offset 6 is past the buffer
```

That first skipped thread is why checking only the flat offset would be a bug. Offset 3 exists, and another thread owns it.

## Run the comparison

From [the GPU example directory](examples/08-gpu-matmul/), use the .NET 10 SDK and the backend you set up for [Lesson 5](examples/README.md#run-lesson-5-on-your-gpu).

| Backend | Rectangular NN example with all three kernels |
|---|---|
| Metal | `dotnet run -c Release -- 10` |
| CUDA | `dotnet run -c Release -p:ILGPUBackend=Cuda -- 10` |
| OpenCL | `dotnet run -c Release -p:ILGPUBackend=OpenCL -- 10` |

A numeric argument selects the last GPU lesson to include in the rectangular example. Use `8` for just this kernel, `9` to add the new thread mapping, or `10` for all three. The driver verifies the outputs against the serial reference and prints `C[50,87] = -100` for the large case. In one rectangular run, this kernel measured **0.349 ms resident** and **0.927 ms host to host**. The resident timer starts with allocated buffers and uploaded inputs and ends when the queued kernel finishes. It includes dispatch and the wait. [Benchmark driver](examples/08-gpu-matmul/Program.cs)

Here's the rectangular result alongside the two serial CPU versions. This chart includes the trip from host input arrays to a host output array. The Lesson 7 `square` command measures resident GPU work.

![End-to-end timings for the rectangular layer include CPU loop orders and all three GPU kernels. In this run rows first takes 0.927 ms, columns first 0.790 ms and shared tiles 0.689 ms.](figures/matmul-end-to-end.svg)

Here is the operation inside the end-to-end timer. The driver supplies host arrays `left` and `right`, dimensions `rows`, `cols`, `inner` (our `m`, `n`, `K`), the selected `lesson`, tile `width`, and device `stream`. Each `using` releases its buffer as the call returns.

```csharp
float[] HostToHost()
{
    using var input = stream.Allocate1D(left);
    using var weights = stream.Allocate1D(right);
    using var output = stream.Allocate1D<float>(rows * cols);
    MatrixKernels.Launch(stream, lesson, width, rows, cols, inner,
        input.View, weights.View, output.View);
    stream.Synchronize();
    return output.GetAsArray1D();
}
```

We chose to number threads down each patch. In [Lesson 9](09-gpu-neighboring-threads.md) we'll turn that numbering sideways and watch the input addresses change.
