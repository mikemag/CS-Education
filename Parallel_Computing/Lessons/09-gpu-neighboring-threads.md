# 9. What do neighboring threads read?

We can change two lines in the kernel and leave every dot product alone. On the 3,072-square benchmark those lines brought the time from **85.92 to 62.23 ms**. To see what changed, return to our rectangular layer drawing. Pause the loop at `k = 32` and look across four threads in block 101. Follow their A load together, then their B load together.

![Four lanes in block 101. Rows-first assignments request A offsets 12320, 12576, 12832 and 13088, then all request B offset 16464. Columns-first assignments share one A offset and request four adjacent B floats.](figures/matmul-lane-addresses.svg)

**Left panel.** The block starts at `C[48,80]`. In Lesson 8 local IDs 0 through 3 own rows 48 through 51 of column 80. The first lane loads `a[48*256 + 32]` at offset **12320**. One row below, the next lane needs offset **12576**, a full 1,024 bytes away. All four lanes then load the same `b[32*512 + 80]`.

**Right panel.** Number the same threads *across* row 48. The four A requests now meet at offset 12320. The B requests land at **16464, 16465, 16466, 16467**. Even the final C stores are adjacent. One thread still walks down B as `k` advances. Its neighbors now walk down adjacent columns alongside it.

Device buffers live in **global memory**. When threads execute a load together, the GPU services their addresses in chunks. Requests hitting the same chunk can share a memory transaction. This combining is called **coalescing**. Four nearby floats use more of a fetched chunk than four floats separated by 1,024 bytes each. Alignment, the other lanes' addresses, and caches affect the traffic that ultimately reaches main memory. The drawing shows the first four lanes; an NVIDIA warp contains 32.

## Where the two changed lines get their numbers

`m`, `n`, `K`, `width`, `blockCols` and the three buffer views come from the [same host launch](08-gpu-matrix-product.md#the-host-chooses-the-launch). ILGPU supplies `Grid.Index` and `Group.Index`. In `ColsFirst` we divide the local ID by `width` to get `localRow` and take its remainder to get `localCol`. For our recurring cell `C[50,87]`, local coordinates `(2,7)` now belong to thread **39** (`2*16 + 7`). The same cell belonged to thread **114** in `RowsFirst`.

```csharp
internal static void ColsFirst(View a, View b, View c, int m, int n, int K,
    int width, int blockCols)
{
    int block = (int)Grid.Index;
    int localRow = Group.Index / width;
    int localCol = Group.Index % width;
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

`row` and `col` locate the output. Each thread initializes `sum` and advances `k` itself. Both kernels reach the same 256 operand pairs for `C[50,87]` and produce **−100**. The memory layout stayed row-major throughout; assigning work differently changed the addresses issued together.

## Change the length of a row

Keep the output fixed at **2,048 rows × 2,048 columns**. First give each row of A 2,048 features. Then increase `K` to **2,064**, adding 16 features to each input and 16 corresponding rows to B. The two products use the same values for the first 2,048 terms. The block still owns a 16 × 16 output tile, and each cell now takes just **0.78% more arithmetic**.

Freeze the first block at `k = 0` and follow the same four lanes as in the drawing. Here are the actual flat offsets each load requests. A **row stride** is the distance from one row's start to the next, in floats.

| Load, local IDs 0–3 | K = 2,048 | K = 2,064 |
|---|---|---|
| Rows first, A | 0, 2048, 4096, 6144 | 0, 2064, 4128, 6192 |
| Columns first, A | 0, 0, 0, 0 | 0, 0, 0, 0 |
| Rows first, B | 0, 0, 0, 0 | 0, 0, 0, 0 |
| Columns first, B | 0, 1, 2, 3 | 0, 1, 2, 3 |

In the rows-first kernel, neighboring lanes reading A are now **8,256 bytes apart** instead of **8,192**. In the columns-first kernel those lanes still share an A value. Changing `K` moves the start of later A rows in both kernels. B still has 2,048 columns, so its row stride stays the same.

From [the GPU example directory](examples/08-gpu-matmul/) run the command for your backend:

| Metal | CUDA | OpenCL |
|---|---|---|
| `dotnet run -c Release -- stride` | `dotnet run -c Release -p:ILGPUBackend=Cuda -- stride` | `dotnet run -c Release -p:ILGPUBackend=OpenCL -- stride` |

| Resident GPU time on an Apple M4 Max | K = 2,048 | K = 2,064 | Time ratio, longer / shorter K |
|---|---:|---:|---:|
| Rows first | 15.42 ms | 24.42 ms | 1.58× |
| Columns first | 14.45 ms | 14.56 ms | 1.01× |

The program uses the same timing method as the square chart. Read its **last two ratios** as changes in elapsed time: 1.58 means the longer row took about 58% more time on this run. That is a striking cost for 0.78% more arithmetic. The address trace shows exactly which stride changed. Pinning the extra time on a particular cache or memory transaction would require hardware counters. Keep the GPU name with your measurements so you can compare with someone running a different device.

Look at the single A address in the right panel. All sixteen threads across that row need that value. Sixteen threads down an output column also need the same B value. In [Lesson 10](10-gpu-shared-tiles.md) we'll use that pattern to decide what an entire block should load.
