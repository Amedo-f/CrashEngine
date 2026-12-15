namespace CrashEngine.Core;

// 2026-12-14
public static class QuickSort
{
    // 2026-12-14
    public static void Sort_2C7850<T>(Span<T> items, Comparison<T> compare)
    {
        int start = 0, count = items.Length;
        for (;;)
        {
            bool swapped = false;
            if (count < 7)
            {
                Insertion(items, start, count, compare);
                return;
            }
            int middle = start + count / 2;
            if (count > 7)
            {
                int low = start, high = start + count - 1;
                if (count > 40)
                {
                    int step = count / 8;
                    low = Median3(items, low, low + step, low + 2 * step, compare);
                    middle = Median3(items, middle - step, middle, middle + step, compare);
                    high = Median3(items, high - 2 * step, high - step, high, compare);
                }
                middle = Median3(items, low, middle, high, compare);
            }
            Swap(items, start, middle);
            int pa = start + 1, pb = pa;
            int pc = start + count - 1, pd = pc;
            for (;;)
            {
                int r;
                while (pb <= pc && (r = compare(items[pb], items[start])) <= 0)
                {
                    if (r == 0)
                    {
                        swapped = true;
                        Swap(items, pa, pb);
                        pa++;
                    }
                    pb++;
                }
                while (pb <= pc && (r = compare(items[pc], items[start])) >= 0)
                {
                    if (r == 0)
                    {
                        swapped = true;
                        Swap(items, pc, pd);
                        pd--;
                    }
                    pc--;
                }
                if (pb > pc) break;
                Swap(items, pb, pc);
                swapped = true;
                pb++;
                pc--;
            }
            if (!swapped)
            {
                Insertion(items, start, count, compare);
                return;
            }
            int end = start + count;
            int n = Math.Min(pa - start, pb - pa);
            SwapRuns(items, start, pb - n, n);
            n = Math.Min(pd - pc, end - pd - 1);
            SwapRuns(items, pb, end - n, n);
            if ((n = pb - pa) > 1) Sort_2C7850(items.Slice(start, n), compare);
            if ((n = pd - pc) <= 1) return;
            start = end - n;
            count = n;
        }
    }

    // 2026-12-14
    private static void Insertion<T>(Span<T> items, int start, int count, Comparison<T> compare)
    {
        for (int m = start + 1; m < start + count; m++)
            for (int l = m; l > start && compare(items[l - 1], items[l]) > 0; l--)
                Swap(items, l, l - 1);
    }

    // 2026-12-14
    private static int Median3<T>(Span<T> items, int a, int b, int c, Comparison<T> compare) =>
        compare(items[a], items[b]) < 0
            ? (compare(items[b], items[c]) < 0 ? b : compare(items[a], items[c]) < 0 ? c : a)
            : (compare(items[b], items[c]) > 0 ? b : compare(items[a], items[c]) < 0 ? a : c);

    // 2026-12-14
    private static void Swap<T>(Span<T> items, int a, int b) => (items[a], items[b]) = (items[b], items[a]);

    // 2026-12-14
    private static void SwapRuns<T>(Span<T> items, int a, int b, int n)
    {
        for (int i = 0; i < n; i++) Swap(items, a + i, b + i);
    }
}
