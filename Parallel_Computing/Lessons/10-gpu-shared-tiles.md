# 10. Sharing a tile

Block 101 owns rows 48–63 and columns 80–95 of our layer's output. Keep that square fixed in **C**. Its threads need exactly those rows of **A** and exactly those columns of **B**. The arrows below show how to cover all 256 terms of the product, sixteen at a time.

![Across the large matrices, block 101's 16 by 16 output tile stays fixed. A tiles move right along rows 48 through 63, and B tiles move down columns 80 through 95. The third pair supplies terms 32 through 47.](figures/matmul-global-tiles.svg)

A **tile** is a rectangular piece of a matrix. For one round we need a `16 × 16` tile from each input. Those **512 floats** supply all `256 × 16 = 4,096` multiply-adds in the output tile for that round. Lesson 9's kernel requests two global operands per multiply-add, or **8,192 individual float loads**. We can have each thread load one A and one B value, then let its neighbors read them. That brings the block's global input load count down to 512, a factor of **16**.

**Shared memory** is scratch space on the GPU that threads in one block can access. The program chooses which values to copy there, when to read them, and when to replace them. The hardware-managed caches still operate on global accesses. A count of individual loads in our code and a count of transactions reaching main memory measure different things.

## Follow one value through the block

The amber tiles in the drawing are the third round. `start = 32` is the first feature in this round. Local thread **55**, at `(3,7)`, brings in `B[32+3, 80+7] = B[35,87]`. It puts that weight in shared slot `3*16 + 7 = 55`. Our thread **39** owns `C[50,87]`. When it reaches the fourth term of the round, it reads the weight that thread 55 brought.

![Thread 55 loads B at row 35, column 87 into shared slot 55. Thread 39 reads it for output C at row 50, column 87. Loading, the first barrier, computation, the second barrier, and refilling appear in time order.](figures/matmul-two-tiles.svg)

The first **block barrier** makes every thread wait until all the loads into shared memory have finished. Thread 39 can then safely read slot 55. The second barrier keeps thread 55 from replacing that slot with `B[51,87]` for the next round while another thread still needs `B[35,87]`. Both barriers protect the shared arrays. Thread 39's running `sum` belongs to it alone. In our data it enters this round at **−8**, leaves at **−6**, and reaches **−100** after all sixteen rounds.

## The whole kernel

**From the host:** `a`, `b`, `c` are global buffer views, `n = 512` sets the B and C row width, `K = 256` sets the A row width and dot-product length, `width = 16` sets the tile edge, and `blockCols = 32` locates the block. This version requires `m`, `n` and `K` to be multiples of `width`. The host checks that before launching. This lets every thread participate through both barriers, including threads on the last tile.

**From the launch:** ILGPU supplies `Grid.Index` and `Group.Index`. The kernel derives local and global coordinates as in Lesson 9. `MaxWidth` is a class constant of 16 used to reserve two fixed-capacity shared arrays. Each contains 256 floats per block. The outer loop sets `start` to 0, 16, 32, …, 240. The inner loop's `j` selects a term from 0 to 15 inside the current pair of tiles.

```csharp
internal static void Tiled(View a, View b, View c, int n, int K,
    int width, int blockCols)
{
    int block = (int)Grid.Index;
    int localRow = Group.Index / width;
    int localCol = Group.Index % width;
    int row = (block / blockCols) * width + localRow;
    int col = (block % blockCols) * width + localCol;
    var tileA = Group.GetSharedMemory<float>(MaxWidth * MaxWidth);
    var tileB = Group.GetSharedMemory<float>(MaxWidth * MaxWidth);

    float sum = 0;
    for (int start = 0; start < K; start += width)
    {
        tileA[Group.Index] = a[row * K + start + localCol];
        tileB[Group.Index] = b[(start + localRow) * n + col];
        Group.Barrier();

        for (int j = 0; j < width; j++)
            sum += tileA[localRow * width + j] * tileB[j * width + localCol];

        Group.Barrier();
    }
    c[row * n + col] = sum;
}
```

You can check the three different row widths in the load and multiply lines. In global A, moving down a row costs **256** floats. In global B it costs **512**. In either shared tile it costs just **16**. For thread 39 at `j = 3` the multiply reads `tileA[2*16 + 3]` and `tileB[3*16 + 7]`. Those are the partners `A[50,35]` and `B[35,87]` in the original product.

## What showed up on the clock

On the 3,072-square GPU chart, shared tiles brought the columns-first time from **62.23 to 47.84 ms**. The rectangular layer in our diagrams does much less work; let's measure it too.

Run the [GPU example](08-gpu-matrix-product.md#run-the-comparison) with `10` as the final argument. The small tiled check prints rows `20  24` and `46  54`. The large run verifies all 196,608 results. Here's what happened when we timed that larger product twice on the M4 Max, using the same Release build. Each entry is a median in milliseconds.

| Measurement | Columns first | Shared tiles |
|---|---:|---:|
| Host to host, first rectangular run | 0.790 | 0.689 |
| Resident, first rectangular run | 0.210 | 0.224 |
| Host to host, repeat run | 0.659 | 0.567 |
| Resident, repeat run | 0.229 | 0.207 |

The reduction in global load requests follows directly from the algorithm. The resident timings are close enough that the order flipped on the repeat. The earlier kernel already benefits from coalescing and caches. The tiled kernel adds shared reads, writes and barriers. Timing tells us their combined cost on this machine; assigning cycles to any one of those operations would take a profiler.

We still issue two **shared** reads for every multiply in the inner loop. In [Lesson 11](11-reading-a-matmul-kernel.md) you'll see what another GPU programmer did about those reads.
