using ILGPU;
using ILGPU.Runtime;
using View = ILGPU.Runtime.ArrayView1D<float, ILGPU.Stride1D.Dense>;

enum MatrixKernel { AcrossRow, DownColumn, Tiled }

static class MatrixKernels
{
    public const int MaxTileWidth = 16;

    public static void Launch(AcceleratorStream stream, MatrixKernel kernel, int width,
        int M, int K, int N, View a, View b, View c)
    {
        if (kernel != MatrixKernel.Tiled)
        {
            const int threadsPerBlock = 64;
            int blockCount = (M * N + threadsPerBlock - 1) / threadsPerBlock;
            var flatConfig = new KernelConfig(blockCount, threadsPerBlock);
            if (kernel == MatrixKernel.AcrossRow)
                stream.Launch(in flatConfig, _ => MultiplyOneOutput(a, b, c, K, N));
            else
                stream.Launch(in flatConfig, _ => MultiplyDownColumn(a, b, c, M, K, N));
            return;
        }

        if (width > MaxTileWidth || M % width != 0 || N % width != 0 || K % width != 0)
            throw new System.ArgumentException("Use whole tiles within the shared arrays.");
        int blockCols = N / width;
        var config = new KernelConfig((M / width) * blockCols, width * width);
        stream.Launch(in config, _ => Tiled(a, b, c, K, N, width));
    }

    internal static void MultiplyOneOutput(View a, View b, View c, int K, int N)
    {
        long outputIndex = Grid.Index * Group.Dimension + Group.Index;
        if (outputIndex >= c.Length)
            return;
        long row = outputIndex / N;
        long col = outputIndex % N;

        float sum = 0;
        for (int k = 0; k < K; k++)
            sum += a[row * K + k] * b[k * N + col];
        c[outputIndex] = sum;
    }

    internal static void MultiplyDownColumn(View a, View b, View c, int M, int K, int N)
    {
        long threadId = Grid.Index * Group.Dimension + Group.Index;
        if (threadId >= c.Length)
            return;
        long row = threadId % M;
        long col = threadId / M;

        float sum = 0;
        for (int k = 0; k < K; k++)
            sum += a[row * K + k] * b[k * N + col];
        c[row * N + col] = sum;
    }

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
}
