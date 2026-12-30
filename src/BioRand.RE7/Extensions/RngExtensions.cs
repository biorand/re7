namespace BioRand.RE7.Extensions;

public static class RngExtensions {
    extension(Rng rng) {
        public bool NextProbability(double probability) {
            if (probability <= 0)
                return false;
            if (probability >= 1)
                return true;
            return rng.NextDouble() < probability;
        }

        public bool CoinToss() => rng.NextProbability(50);

        public int NextInclusive(int min, int max) {
            if (max <= min)
                return min;
            return (int)(min + (long)(rng.NextDouble() * ((long)max - min + 1)));
        }

        public int Next() => rng.Next(0, int.MaxValue);

        public T NextOf8020<T>(params T[] values) {
            for (var i = 0; i < values.Length - 1; i++) {
                if (rng.NextProbability(80)) {
                    return values[i];
                }
            }

            return values[^1];
        }

        public T NextOf<T>(IEnumerable<T> items) {
            var count = items.Count();
            var index = rng.Next(0, count);
            return items.ElementAt(index);
        }
    }

    extension<T>(Rng.Table<T> table) {
        public int Count => table.Values.Length;
    }

    public static T[] Shuffle<T>(this IEnumerable<T> items, Rng rng) {
        var array = items.ToArray();
        for (int i = 0; i < array.Length - 1; i++) {
            var ri = rng.Next(i, array.Length);
            var tmp = array[ri];
            array[ri] = array[i];
            array[i] = tmp;
        }

        return array;
    }
}
