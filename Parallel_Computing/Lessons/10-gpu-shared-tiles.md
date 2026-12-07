# 10. Sharing a tile

In Lesson 9 we saw four outputs in row 50 use the same input, `A[50,37]`. Now look one row lower. The dot products for `C[50,87]` and `C[51,87]` both need the weight `B[37,87]`. Let's give one block a rectangle of outputs so its threads can share **both** inputs. We'll choose a **16 × 16 patch**, or **tile**, for 256 threads. Each thread still owns one output and keeps its own sum.

Our layer has 512 output columns, so 32 tiles fit across. Block 101 sits in block row 3, block column 5 (`101 = 3 × 32 + 5`). Its top-left output is therefore at row `3 × 16 = 48`, column `5 × 16 = 80`. Inside the tile we number threads across each row. Thread 39 is at local row 2, column 7 (`39 = 2 × 16 + 7`). In the drawing you can follow it to our familiar `C[50,87]`.

![Block 101 starts at C[48,80]. In local column 7, thread IDs 7, 23, 39 and 55 own consecutive rows, including thread 39 at C[50,87].](figures/matmul-edge-block.svg)

Keep that square fixed in C. The threads need rows 48–63 of A and columns 80–95 of B. Follow the arrows to see how they cover the 256 features, sixteen at a time.

![Across the large matrices, block 101's 16 by 16 output tile stays fixed. A tiles move right along rows 48 through 63, and B tiles move down columns 80 through 95. The third pair supplies terms 32 through 47.](figures/matmul-global-tiles.svg)

For one round we need a `16 × 16` tile from each input. Those **512 floats** supply all `256 × 16 = 4,096` multiply-adds in the output tile for that round. Lesson 9's kernel requests two global operands per multiply-add, or **8,192 individual float loads**. We can have each thread load one A and one B value, then let its neighbors read them. That brings the block's global input load count down to 512, a factor of **16**.

**Shared memory** is scratch space on the GPU that threads in one block can access. The program chooses which values to copy there, when to read them, and when to replace them. The hardware-managed caches still operate on global accesses. A count of individual loads in our code and a count of transactions reaching main memory measure different things.

## Follow one value through the block

The amber tiles in the drawing are the third round. `start = 32` is the first feature in this round. Local thread **55**, at `(3,7)`, brings in `B[32+3, 80+7] = B[35,87]`. It puts that weight in shared slot `3*16 + 7 = 55`. Our thread **39** owns `C[50,87]`. When it reaches the fourth term of the round, it reads the weight that thread 55 brought.

![Thread 55 loads B at row 35, column 87 into shared slot 55. Thread 39 reads it for output C at row 50, column 87. Loading, the first barrier, computation, the second barrier, and refilling appear in time order.](figures/matmul-two-tiles.svg)

The first **block barrier** makes every thread wait until all the loads into shared memory have finished. Thread 39 can then safely read slot 55. The second barrier keeps thread 55 from replacing that slot with `B[51,87]` for the next round while another thread still needs `B[35,87]`. Both barriers protect the shared arrays. Thread 39's running `sum` belongs to it alone. In our data it enters this round at **−8**, leaves at **−6**, and reaches **−100** after all sixteen rounds.

## The whole kernel

**From the host:** `a`, `b`, `c` are global buffer views, `N = 512` sets the B and C row width, `K = 256` sets the A row width and dot-product length, `width = 16` sets the tile edge, and `blockCols = 32` locates the block. This version requires `M`, `K` and `N` to be multiples of `width`. The host checks that before launching. This lets every thread participate through both barriers, including threads on the last tile.

**From the launch:** ILGPU supplies `Grid.Index` and `Group.Index`. Dividing the local thread ID by the tile width gives its row inside the tile. The remainder gives its column. Adding those coordinates to the tile origin locates the output. `MaxWidth` is a class constant of 16 used to reserve two fixed-capacity shared arrays. Each contains 256 floats per block. The outer loop sets `start` to 0, 16, 32, …, 240. The inner loop's `j` selects a term from 0 to 15 inside the current pair of tiles.

```csharp
internal static void Tiled(View a, View b, View c, int K, int N,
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
        tileB[Group.Index] = b[(start + localRow) * N + col];
        Group.Barrier();

        for (int j = 0; j < width; j++)
            sum += tileA[localRow * width + j] * tileB[j * width + localCol];

        Group.Barrier();
    }
    c[row * N + col] = sum;
}
```

You can check the three different row widths in the load and multiply lines. In global A, moving down a row costs **256** floats. In global B it costs **512**. In either shared tile it costs just **16**. For thread 39 at `j = 3` the multiply reads `tileA[2*16 + 3]` and `tileB[3*16 + 7]`. Those are the partners `A[50,35]` and `B[35,87]` in the original product.

## What showed up on the clock

On the 3,072-square GPU chart, the flat across-row kernel took **104.83 ms** and the shared-tile kernel took **49.17 ms**. This comparison includes the new block shape and the cooperative loads. The rectangular layer does much less work, so let's time it too.

Run the [rectangular example](08-gpu-matrix-product.md#run-the-comparison) with `10` as the final argument. The small tiled check prints rows `20  24` and `46  54`. The large run verifies all 196,608 results. Each entry below is the median of 15 calls after warm-up on the Apple M4 Max.

| Measurement | Flat, across a row | Shared tiles |
|---|---:|---:|
| Host to host | 1.189 ms | 0.719 ms |
| Resident | 0.349 ms | 0.223 ms |

The reduction in individual global loads follows from the algorithm. The flat kernel already benefits from coalescing and caches. The tiled kernel adds shared reads, writes and barriers. The timings give their combined effect on this machine.

We still issue two **shared** reads for every multiply in the inner loop. In [Lesson 11](11-reading-a-matmul-kernel.md) you'll see what another GPU programmer did about those reads.
