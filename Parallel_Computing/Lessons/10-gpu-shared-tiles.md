# 10. Sharing a tile

In Lesson 9, the same dot products ran faster when neighboring threads read and wrote adjacent floats. The GPU could coalesce those accesses to global memory into fewer transactions. Each thread block also has a small amount of **shared memory**. What if we keep those accesses coalesced and load each input value once for several threads to reuse?

Let’s give one thread block a 16 × 16 square of outputs in C. Zoom in on the three colored squares below to see which inputs the threads can share.

![Three complete matrices, each with one 16 by 16 tile enlarged below it. The highlighted row of A and column of B supply the dark output in C. All outputs across the highlighted row of C use that same A row, and all outputs down its highlighted column use that same B column.](figures/matmul-tile-overview.svg)

Start at the **dark cell in C**. Its thread takes the teal row from the A tile and the amber column from the B tile. It multiplies the first input by the first weight, then the second by the second, adding all 16 products to its running sum. The dark cells in A and B mark one such pair.

Move one output to the **right**. That thread uses the same 16 inputs from A with the next column of B. Now go back to the dark output and move one cell **down**. That thread uses the same 16 weights from B with the next row of A. Every A value in the tile serves 16 outputs across a row. Every B value serves 16 outputs down a column.

That reuse is why we give the block a square of outputs. Its threads **cooperate** to copy the two input tiles into shared memory. Each thread brings in one A value and one B value. Once all the loads are complete, every thread can read its row and column from those two shared copies.

## How one block finishes its outputs

One pair of input tiles supplies only 16 of the 256 terms each output needs. Follow the arrows below. The block moves right through A and down through B, adding another 16 products to each thread’s sum at every stop. The first pair covers features 0–15, the second 16–31, and the amber pair starts at feature 32.

![Sixteen positions across A and down B feed one fixed output tile. The third pair of input tiles supplies features 32 through 47.](figures/matmul-global-tiles.svg)

After the last pair, each thread writes its finished sum to its cell in C. Other blocks do the same work for the other squares of C.

**Where does coalescing fit?** In Lesson 9, neighboring threads requested adjacent floats. We keep that advantage when loading the input tiles. On NVIDIA, coalescing happens among the active threads of a **warp** (32 threads) executing one global-memory instruction. Here the threads are numbered across each tile row, so a full warp loads two runs of 16 adjacent floats. Once the values are in shared memory, threads from **any warp in the block** can reuse them after a block barrier. [NVIDIA’s illustrated matrix multiplication example](https://docs.nvidia.com/cuda/cuda-c-best-practices-guide/#shared-memory-in-matrix-multiplication-c-ab)

## How do the blocks fill the tiles?

Each block has two arrays in shared memory, `tileA` and `tileB`. Each thread copies one float from A and one from B into the matching positions in those arrays. The dark cells show one thread’s two copies.

![The same thread copies the dark corner cell from each global tile to its matching shared slot. Two sample warps reach each barrier at different times. They can read after all threads finish copying and refill after all threads finish reading.](figures/matmul-two-tiles.svg)

**When is it safe to read?** A thread that has written its two floats still needs values its neighbors are copying. The first `Group.Barrier()` makes it wait until every thread in the block has arrived and their writes are visible. Now each thread can read its row of `tileA` and its column of `tileB`, adding 16 products to its private sum.

**When is it safe to overwrite?** Imagine one warp finishes those multiplies while another still has one weight left to read. If the first warp starts copying the next B tile, the second could read a weight from the wrong round. The second `Group.Barrier()` makes everybody finish reading before any thread refills a slot. Then the A source moves right and the B source moves down. The block fills the same two shared arrays again, and each thread carries its sum into the new round.

## What does that reuse save?

Consider just this block for one round. Its 256 outputs each need 16 multiply-adds. With the flat kernel each multiply-add reads one A value and one B value from global memory, for **256 × 16 × 2 = 8,192 individual global loads**. With shared tiles, each of the 256 threads brings in one A value and one B value for the whole round. That takes **256 × 2 = 512 global loads**. Each A value serves 16 outputs across a row, and each B value serves 16 outputs down a column.

That factor of 16 counts individual float loads in the code. As we saw in Lesson 9, the GPU can combine neighboring requests into a memory transaction, and caches can supply data for later requests. We'll measure how much faster the whole kernel runs.

## The whole kernel

For our rectangular layer, C has `M = 384` rows and `N = 512` columns. The host chooses `width = 16` and launches one block per output tile, with one thread for each cell. It passes the global buffer views `a`, `b`, and `c` and the dot-product length `K = 256`. The host checks that all three dimensions are multiples of the tile width. [Runnable host launch](examples/08-gpu-matmul/MatrixKernels.cs)

```csharp
int blockCols = N / width;
var config = new KernelConfig((M / width) * blockCols, width * width);
stream.Launch(in config, _ => Tiled(a, b, c, K, N, width));
```

The first argument to `KernelConfig` counts blocks. The output fits 24 tiles down (`M / width`) and 32 across (`blockCols`), so the host launches **768 blocks**. The second counts threads per block. Each 16 × 16 tile needs **256 threads**.

Inside the kernel, `Grid.Index` identifies the block and `Group.Index` identifies the thread within it. Dividing the local thread ID by the tile width gives its row inside the tile. The remainder gives its column. Adding those coordinates to the tile origin locates the output. The outer loop sets `start` to 0, 16, 32, …, 240. The inner loop's `j` selects a term from 0 to 15 inside the current pair of tiles.

**Shared memory.** `MaxTileWidth` is the largest tile edge this kernel supports. We chose 16, so `tileA` and `tileB` each reserve space for 16 × 16 = 256 floats per block at compile time. `width` is the tile edge for this run. The small check uses `width = 2` and fills the first four slots in each array.

```csharp
public const int MaxTileWidth = 16;

internal static void Tiled(View a, View b, View c, int K, int N, int width)
{
    int blockCols = N / width;
    int block = (int)Grid.Index;
    int localRow = Group.Index / width;
    int localCol = Group.Index % width;
    int row = (block / blockCols) * width + localRow;
    int col = (block % blockCols) * width + localCol;
    var tileA = Group.GetSharedMemory<float>(MaxTileWidth * MaxTileWidth);
    var tileB = Group.GetSharedMemory<float>(MaxTileWidth * MaxTileWidth);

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

Look at where the thread sets `sum = 0`, just before the loop over `start`. When the block refills its shared tiles, each thread still has its own partial sum. After the last tile, it writes that sum to C.

## What showed up on the clock

**3,072 × 3,072 square matrices.** How much time did sharing tiles save over the flat across-row kernel? On the Apple M4 Max, we timed nine launches of each kernel after warm-up. The *resident* timer starts at launch with the buffers already on the GPU and stops when the kernel finishes. The flat kernel is the 1.00× baseline for each shape and timer.

| Timer | Kernel | Median time | Speedup | GFLOP/s |
|---|---|---:|---:|---:|
| Resident | Flat, across a row | 101.21 ms | 1.00× | 573 |
| Resident | Shared tiles | 47.83 ms | **2.12×** | 1,212 |

The tiled time includes the cooperative loads, the reads from shared memory, and both barriers. Even with that coordination, the kernel finished the square product in less than half the time. [Run the square benchmark](examples/README.md#run-the-square-gpu-benchmark)

**The rectangular layer from the drawings.** This time A has 384 rows and 256 features, and B has 256 rows and 512 columns. We timed 15 calls to each kernel after warm-up on the same GPU. We also measured *host to host*, starting with CPU arrays and stopping when the result was back on the CPU. Those rows include allocation, upload, and readback in both the time and the throughput.

| Timer | Kernel | Median time | Speedup | GFLOP/s |
|---|---|---:|---:|---:|
| Resident | Flat, across a row | 0.318 ms | 1.00× | 317 |
| Resident | Shared tiles | 0.186 ms | **1.71×** | 541 |
| Host to host | Flat, across a row | 1.750 ms | 1.00× | 58 |
| Host to host | Shared tiles | 0.533 ms | **3.28×** | 189 |

To try the rectangular layer on your machine, use `10` as the final argument. The small tiled check prints rows `20  24` and `46  54` before the program verifies all 196,608 outputs of the rectangular layer. [Run the rectangular example](08-gpu-matrix-product.md#run-the-comparison)

We still issue two **shared** reads for every multiply in the inner loop. In [Lesson 11](11-reading-a-matmul-kernel.md) you'll see what another GPU programmer did about those reads.
