float[] a = [1, 2, 1, 0, 3, 4, 0, 1];
float[] b = [5, 6, 1, 7, 8, 2, 1, 2, 3, 3, 4, 5];
ShowProduct(a, b, 2, 4, 3, [20, 24, 8, 46, 54, 16]);

static void ShowProduct(float[] a, float[] b, int M, int K, int N, float[] expected)
{
    var c = MatrixMath.Multiply(a, b, M, K, N);
    Console.WriteLine($"{M} x {K} times {K} x {N}");
    for (int row = 0; row < M; row++)
        Console.WriteLine(string.Join("  ", c.AsSpan(row * N, N).ToArray()));
    var across = MatrixMath.MultiplyAcrossColumns(a, b, M, K, N);
    if (!c.SequenceEqual(expected) || !across.SequenceEqual(expected))
        throw new Exception("The product differs from the worked answer.");
}
