# 7. How fast is one matrix multiply?

**158 ms, 101 ms, 48 ms.** Three GPU kernels multiplied the same pair of 3,072 × 3,072 matrices. They produced the same 9,437,184 answers on the same Apple M4 Max. Here's the naïve version in one sentence: each thread owns one output cell, walks across one row of the first matrix and down one column of the second, and adds up the pairwise products.

![Three GPU kernels on the same square product. Numbering threads down a column gives 367 GFLOP/s in 157.92 ms. Numbering them across a row gives 573 GFLOP/s in 101.21 ms. Sharing input tiles gives 1,212 GFLOP/s in 47.83 ms.](figures/matmul-gpu-throughput.svg)

All three kernels give each thread one output cell. In the top bar, neighboring threads get cells **down a column** of the answer. We’ll build the kernel in the middle bar first. It gives consecutive threads consecutive outputs **across a row**, just as we gave consecutive threads consecutive samples in Lesson 5. That small change cuts the time from 157.92 to 101.21 milliseconds. Divide the old time by the new one and you get a **1.56× speedup**. In the bottom bar, threads also share pieces of the inputs they need in common. That brings the total speedup to **3.30×**.

The bars show **throughput** in GFLOP/s (billions of floating-point operations per second). Count one multiply and one add per term and each kernel does `2 × 3072³ ≈ 58 billion` operations. Doing that much work in less time gives you a longer bar. The inputs and output buffer were already on the GPU. Each time is the median of nine launches after warm-up, including the wait for the answer. [Run the square GPU benchmark](examples/README.md#run-the-square-gpu-benchmark)

## The product inside a dense layer

We'll write our first GPU matrix-multiplication kernel in Lesson 8. For the rest of this lesson, let's switch to **ordinary C# on the CPU** and write the matrix product those kernels have to get right.

Let's use a neural network as our example and look at the inputs, weights, and outputs of one dense layer. Each output unit has a weight for every input feature. Multiplying a batch of inputs by the weights gives us one weighted sum per example and output unit, before any bias or activation. We'll use rectangular matrices and synthetic values so we can trace a single answer.

| Dimension | Meaning in this layer |
|---|---|
| `M = 384` | Examples in the batch |
| `K = 256` | Input features per example, and weights per output unit |
| `N = 512` | Output units in the layer |

That gives us **A** (inputs, `M × K`), **B** (weights, `K × N`), and **C** (outputs, `M × N`). To compute `C[row,col]`, hold the example `row` and output unit `col` fixed. Lowercase **`k`** is the feature index. It runs from 0 through `K − 1`, pairing `A[row,k]` with `B[k,col]`. Multiply each pair and add the products. That's a **dot product**.

![A is M by K, B is K by N, and C is M by N. As feature index k advances, row 50 of A pairs with column 87 of B to form C at row 50, column 87.](figures/matmul-dot-product.svg)

For `C[50,87]` the first pair is `−3 × 2` and the second is `0 × 2`. Add all 256 products and you get **−100**. Our layer computes **384 × 512 = 196,608** such entries, or **50,331,648 multiply-adds**.

## Three loops and two different walks through memory

Here's the straightforward CPU method. Its caller supplies the arrays `a` and `b` and the dimensions `M`, `K`, and `N` from the drawing. We store each matrix **row-major**: the next row starts immediately after the previous one.

```csharp
public static float[] Multiply(float[] a, float[] b, int M, int K, int N)
{
    var c = new float[M * N];
    for (int row = 0; row < M; row++)
    {
        for (int col = 0; col < N; col++)
        {
            float sum = 0;
            for (int k = 0; k < K; k++)
                sum += a[row * K + k] * b[k * N + col];
            c[row * N + col] = sum;
        }
    }
    return c;
}
```

Zoom in on the multiply `A[50,37] * B[37,87]`. (37 is arbitrary!) We'll follow that same pair through both programs. Let's assume arrays start on cache-lines, and lines are 64 bytes. Each outlined strip is one line. Teal marks the cells the loop uses during the illustrated pass. Amber shows whole lines. The colors trace accesses; whether a line is still in cache depends on what else has run. [Lesson 2's cache-line drawing](02-processor-basics.md#cache-line-floats)

![With row 50 and column 87 fixed, A reads consecutive features across two cache lines. B uses column 87 in a different line on each successive row. After all 256 terms, the loop writes one finished sum to C at row 50, column 87.](figures/matmul-cache-dot.svg)

Pause the first loop at `k = 37`. In A we've crossed from the line holding features 16–31 into the one holding 32–47. The next few values in A are on the same line and already in L1. In B we've just used column 87 of row 37. The next weight is **2,048 bytes away**, in row 38. Each B line in the drawing supplies just **one of its sixteen floats** to this dot product. Column 88 could use those same lines, but its turn comes only after column 87 is finished. For large enough matrices, those lines won't be in cache anymore by the time we get there.

In a second CPU implementation we switch the `col` and `k` loops. Here `c` starts as a zero-filled result array. Each pass of the inner loop adds one input's contribution to an entire row of outputs:

```csharp
for (int row = 0; row < M; row++)
{
    for (int k = 0; k < K; k++)
    {
        float input = a[row * K + k];
        for (int col = 0; col < N; col++)
            c[row * N + col] += input * b[k * N + col];
    }
}
```

![With row 50 and feature 37 fixed, the CPU loads one A value. As col reaches 87, it has read across B row 37 and updated the matching partial sums across C row 50. The next B and C cells are in the same two lines just used.](figures/matmul-cache-sweep.svg)

Same matrix windows, same multiply. This time `input` already holds `A[50,37]`. Keep it for all 512 columns. Follow the teal cells on **row 37 of B**: columns 64–79 use an entire cache line, and columns 80–87 use the first half of the next. When `col` advances to 88, its weight is **four bytes away**, in that same line.

Look directly below B at **row 50 of C**. The loop reads, adds to, and writes consecutive partial sums. At column 87 it has added feature 37's contribution to `C[50,87]`; next it updates `C[50,88]`. When the outer `k` loop advances to 38, we load the next A value, move down to the next B row, and sweep **the same C row** again. Each output accumulates its 256 terms in the same order as before.

For a pencil-sized check, run `dotnet run -c Release` in the [CPU example directory](examples/07-matmul/). Both loop orders compute the same `2 × 3` output, with rows `20  24  8` and `46  54  16`.

## What did changing the CPU loop order buy us?

Here are the times for the **rectangular layer in the drawing**: `(384 × 256) × (256 × 512)`. Both methods ran on one CPU thread on the M4 Max, starting with the input arrays in CPU memory and returning a newly allocated output array. These are medians of 15 Release calls per method after three warm-ups. [Run the rectangular comparison](08-gpu-matrix-product.md#run-the-comparison)

| CPU loop order | What the innermost loop reads from B | Time per product |
|---|---|---:|
| `row, col, k` | One column, 2,048 bytes between weights | **32.362 ms** |
| `row, k, col` | One row, 4 bytes between weights | **26.577 ms** |

Same CPU, same 50 million multiply-adds. Changing the walk through memory gave us about **1.22×** the throughput. Keep the **32.362 ms** time for the straightforward version. In [Lesson 8](08-gpu-matrix-product.md) we'll give its dot-product loop to a GPU thread and time this same rectangular product again.
