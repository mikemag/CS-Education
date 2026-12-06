public static class MatrixMath
{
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

    public static float[] MultiplyAcrossColumns(float[] a, float[] b, int m, int n, int K)
    {
        var c = new float[m * n];
        for (int row = 0; row < m; row++)
        {
            for (int k = 0; k < K; k++)
            {
                float input = a[row * K + k];
                for (int col = 0; col < n; col++)
                    c[row * n + col] += input * b[k * n + col];
            }
        }
        return c;
    }
}
