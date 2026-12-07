# 9. What do neighboring threads read?

Our first CPU program computed one dot product at a time. For `C[50,87]`, it read `B[37,87]`, then jumped **2,048 bytes** to `B[38,87]`. Fetching a cache line brought in neighboring weights, but that dot product used just one of them. In Lesson 8 we gave exactly that dot product to a GPU thread. It makes exactly the same jump. So why does it work well on the GPU?

## Follow four weights at k = 37

Freeze the GPU just as thread 25,687 reads `B[37,87]`. It owns `C[50,87]`. The three threads to its left own columns 84, 85, and 86 of that same output row. Follow the four numbered cells from C back to B.

![Four threads computing columns 84–87 of C row 50 request the same A[50,37] and four adjacent weights B[37,84] through B[37,87]. The CPU row sweep visits those weights in succession. The GPU threads request them together.](figures/matmul-lane-addresses.svg)

Those four B weights sit side by side, four bytes apart. When the threads execute their B load together, the GPU can serve nearby addresses in the same aligned chunk of **global memory** with a single memory transaction. That’s **coalescing**. The neighboring floats fetched with a weight are useful immediately because neighboring threads asked for them. When `k` advances to 38, all four threads jump to the next row of B and use four adjacent weights there, too.

We’ve now seen these very same weights three ways. **Follow one GPU thread through time** and you see Lesson 7’s first CPU loop walking down a column of B. **Look across GPU threads at one instant** and you see the four weights that Lesson 7’s second CPU loop read in successive iterations of `col`. Each GPU thread can keep the familiar dot-product loop and accumulate its own sum. [Lesson 7’s CPU row sweep](07-matrix-multiplication.md#three-loops-and-two-different-walks-through-memory)

Now look at the cell marked **All** in A. All four highlighted outputs use `A[50,37]`. So does every other output in row 50. In the next lesson we’ll see how a block can load that input once and share it. [Lesson 10, Sharing a tile](10-gpu-shared-tiles.md)

---

## Optional experiment — what if neighboring threads went down C?

Suppose we gave consecutive threads rows 50 through 53 of **column 87** of C. The thread computing `C[50,87]` would still use `A[50,37] × B[37,87]`. Look at what its three neighbors would need at the same instruction.

![Four threads computing rows 50–53 of C column 87 all read B[37,87], but their A inputs sit in column 37 of four different rows, 1,024 bytes apart.](figures/matmul-down-column.svg)

All four threads request the same B weight. Their A requests, however, land in four different rows. Each row of A contains 256 floats, so those addresses are **1,024 bytes apart**. Each fetched chunk supplies just one float to this group of four. That brings back the wasted space we saw in the first CPU loop, this time on **A**. The final writes to C are also a row apart.

Running both mappings on the rectangular layer we just drew took **0.318 ms across a row** and **0.368 ms down a column** on the Apple M4 Max. Both times start with the inputs already on the GPU and run from kernel launch through completion. Now look back at Lesson 7’s larger, 3,072-square product on the same GPU. Across a row took **101.21 ms** and down a column took **157.92 ms**. Assigning neighboring threads down a column made the same multiplication take **56% longer**.

Run the `square` benchmark on your machine to compare its first two rows. [Commands for your backend](examples/README.md#run-the-square-gpu-benchmark) · [Both kernel methods](examples/08-gpu-matmul/MatrixKernels.cs)
