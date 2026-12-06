# 7. How fast is one matrix multiply?

**86 ms, 62 ms, 48 ms.** Three kernels multiplied the same pair of 3,072 × 3,072 matrices on the same GPU. All three computed the same 9,437,184 answers. In the first version each thread takes one answer and runs the familiar dot-product loop. The next two versions change how threads get the numbers for that loop.

![GPU throughput on an Apple M4 Max with resident inputs. One thread per output reaches 675 GFLOP/s in 85.92 ms. Assigning neighboring output columns reaches 932 GFLOP/s in 62.23 ms. Reusing shared tiles reaches 1,212 GFLOP/s in 47.84 ms.](figures/matmul-gpu-throughput.svg)

Read the bars as **GFLOP/s**, billions of floating-point operations per second. Count one multiplication and one addition per term. Each bar represents the same `2 × 3072³ ≈ 58 billion` operations, so a longer bar means a shorter wait. Just reassigning neighboring threads to neighboring output columns gave **1.38×** the throughput. Letting a block share input tiles gave another **1.30×**, for **1.80× overall**. That's a sizable reward for understanding where the operands live.

**Run the chart on your GPU.** From the [GPU example directory](examples/08-gpu-matmul/) with the .NET 10 SDK, pick the backend you used in Lesson 5.

| Metal | CUDA | OpenCL |
|---|---|---|
| `dotnet run -c Release -- square` | `dotnet run -c Release -p:ILGPUBackend=Cuda -- square` | `dotnet run -c Release -p:ILGPUBackend=OpenCL -- square` |

The chart is one Apple M4 Max run. All three kernels use 16 × 16 blocks. The inputs and output buffer are already on the GPU when the timer starts. The program rotates kernel order, warms up each version three times, and takes the median of nine launches per version. Each timing includes dispatch and the wait for completion. Upload, readback, and result checks happen outside the timer. Your run prints both milliseconds and GFLOP/s. [Measurement code](examples/08-gpu-matmul/GpuComparisons.cs)

## The product inside a dense layer

For the drawings, let’s use a rectangular layer so each dimension has a distinct job. Take 384 examples with 256 input features apiece. Each of 512 output units has a learned weight for each input feature. One row of **A** holds an example. One column of **B** holds a unit's weights. Their dot product gives one weighted sum in **C**, before any bias or activation. We'll use synthetic inputs and weights so we can check the answers.

![A has 384 rows and 256 columns. Row 50 pairs with column 87 of the 256 by 512 weight matrix B to produce C at row 50, column 87. Stepping through the pairs advances one float in A and 512 in B.](figures/matmul-dot-product.svg)

For `C[50,87]` the first pair is `−3 × 2` and the second is `0 × 2`. Add all 256 products and this entry is **−100**. The driver computes **384 × 512 = 196,608** such entries, or **50,331,648 multiply-adds**. That's one matrix product in one layer.

## Three loops and two different walks through memory

The caller supplies the flat arrays `a` and `b` and their dimensions. In the code, `m = 384` is the number of input rows, `n = 512` the number of output columns, and `K = 256` the number of terms per answer. The loop counters `row`, `col`, and lowercase `k` select an example, an output unit, and one term. Each matrix is stored **row-major**: the next row starts immediately after the previous one.

```csharp
public static float[] Multiply(float[] a, float[] b, int m, int n, int K)
{
    var c = new float[m * n];
    for (int row = 0; row < m; row++)
    {
        for (int col = 0; col < n; col++)
        {
            float sum = 0;
            for (int k = 0; k < K; k++)
                sum += a[row * K + k] * b[k * n + col];
            c[row * n + col] = sum;
        }
    }
    return c;
}
```

Follow the highlighted cell in the drawing. `a[50*256 + k]` walks across a row at offsets 12800, 12801, 12802. `b[k*512 + 87]` walks down a column at offsets 87, 599, 1111. Those B reads are **2,048 bytes apart**. A cache fetch brings nearby weights along with each requested weight. The obvious inner loop jumps past them to reach the next row.

In a second CPU implementation we switch the `col` and `k` loops. Here `c` starts as a zero-filled result array. Each pass of the inner loop adds one input's contribution to an entire row of outputs:

```csharp
for (int row = 0; row < m; row++)
{
    for (int k = 0; k < K; k++)
    {
        float input = a[row * K + k];
        for (int col = 0; col < n; col++)
            c[row * n + col] += input * b[k * n + col];
    }
}
```

Now one value of `input` feeds 512 updates, and both `b` and `c` advance one float at a time. That's a concrete use for the neighboring floats in a cache line. Every output still accumulates its terms in the same order. [Lesson 2's cache-line drawing](02-processor-basics.md#cache-line-floats)

For a pencil-sized check, run `dotnet run -c Release` in the [CPU example directory](examples/07-matmul/). Both loop orders compute the same `2 × 3` output, with rows `20  24  8` and `46  54  16`. In [Lesson 8](08-gpu-matrix-product.md) we'll let the launch choose the output cell and keep the dot product inside its owner thread.
