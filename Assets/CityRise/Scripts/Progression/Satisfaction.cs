using System;
using System.Collections.Generic;

namespace CityRise.Progression
{
    /// <summary>
    /// Müşteri memnuniyeti: her dükkanın 1-5 arası yıldız puanı. Puan, dükkanın hak ettiği değere (Target)
    /// yavaşça yaklaşır; canlı satışta kaçan müşteri düşürür, oyuncunun kendi baktığı müşteri yükseltir.
    /// Puan geliri etkiler: 3 yıldız normal, 1 yıldız -%30, 5 yıldız +%30.
    /// </summary>
    public static class Satisfaction
    {
        public const double Start = 3.0, Min = 1.0, Max = 5.0;
        /// <summary>Puanın hedefe yaklaşma hızı (saniye; bu sürede farkın üçte ikisi kapanır).</summary>
        const double DriftSeconds = 600;
        /// <summary>Oyun kapalıyken puan en fazla bu kadar düşer (geri dönen oyuncu cezalandırılmasın).</summary>
        const double MaxOfflineDrop = 0.5;
        public const double LostPenalty = -0.06, ServedBonus = 0.04;
        public const double LowMark = 2.5, HighMark = 4.5;
        const double ShelfWeight = 0.55, CareWeight = 0.25, LevelWeight = 0.20;
        const double CareFull = 4;

        /// <summary>Raftaki çeşit: ürünlerin kaçı rafta var (0-1).</summary>
        public static double Shelves(OwnedBusiness b)
        {
            var list = Products.For(b.businessId);
            if (list.Length == 0) return 1;
            int have = 0;
            foreach (var p in list) if (b.Count(p.id) > 0) have++;
            return have / (double)list.Length;
        }

        /// <summary>Rafta kalmayan ürünler.</summary>
        public static List<string> Missing(OwnedBusiness b)
        {
            var names = new List<string>();
            foreach (var p in Products.For(b.businessId)) if (b.Count(p.id) <= 0) names.Add(p.name);
            return names;
        }

        /// <summary>Süsleme: her dekor 1, değiştirilen her renk/zemin/lamba yarım puan; 4 puanda tamam (0-1).</summary>
        public static double Care(OwnedBusiness b)
        {
            double points = b.look.decor.Count;
            foreach (ShopOptions.Group g in Enum.GetValues(typeof(ShopOptions.Group)))
                if (g != ShopOptions.Group.Decor && b.look.Get(g) >= 0) points += 0.5;
            return Math.Min(1, points / CareFull);
        }

        public static double Level(OwnedBusiness b, int maxLevel) => maxLevel <= 1 ? 1 : Math.Min(1, (b.level - 1) / (double)(maxLevel - 1));

        /// <summary>Dükkanın şu anki haliyle hak ettiği puan.</summary>
        public static double Target(OwnedBusiness b, int maxLevel, bool shelvesFull = false) =>
            Min + (Max - Min) * (ShelfWeight * (shelvesFull ? 1 : Shelves(b)) + CareWeight * Care(b) + LevelWeight * Level(b, maxLevel));

        public static double IncomeMultiplier(double rating) => 1 + 0.15 * (rating - Start);

        public static void Drift(OwnedBusiness b, double target, double seconds) =>
            b.rating = Clamp(b.rating + (target - b.rating) * (1 - Math.Exp(-seconds / DriftSeconds)));

        public static void DriftOffline(OwnedBusiness b, double target, double seconds)
        {
            double before = b.rating;
            Drift(b, target, seconds);
            b.rating = Math.Max(b.rating, Clamp(before - MaxOfflineDrop));
        }

        public static double Clamp(double r) => Math.Max(Min, Math.Min(Max, r));

        public struct Review { public string name, textKey; public string arg; public int stars; }

        static readonly string[] Names = { "Ayşe", "Mehmet", "Zeynep", "Emre", "Elif", "Can", "Fatma", "Burak", "Selin", "Hasan", "Merve", "Kerem" };

        /// <summary>Dükkanın durumunu anlatan üç müşteri yorumu: raflar, süsleme ve genel izlenim.</summary>
        public static List<Review> Reviews(OwnedBusiness b, int maxLevel)
        {
            // Aynı saat içinde aynı yorumlar görünür; ekran her açıldığında değişmesin.
            var rng = new Random(b.plotId * 397 + (int)(DateTime.UtcNow.Ticks / TimeSpan.TicksPerHour % 100000));
            int first = rng.Next(Names.Length);
            var missing = Missing(b);
            double shelves = Shelves(b), care = Care(b), level = Level(b, maxLevel);
            var all = Products.For(b.businessId);
            string Grade(double v) => v >= 0.75 ? "good" : v >= 0.35 ? "mid" : "bad";
            int Stars(double v) => 1 + (int)Math.Round(v * 4);
            string item = missing.Count > 0 ? missing[rng.Next(missing.Count)] : all.Length > 0 ? all[rng.Next(all.Length)].name : "";
            return new List<Review>
            {
                new Review { name = Names[first], textKey = missing.Count == 0 ? "review.shelf.good" : shelves > 0 ? "review.shelf.mid" : "review.shelf.bad", arg = item, stars = Stars(shelves) },
                new Review { name = Names[(first + 4) % Names.Length], textKey = "review.care." + Grade(care), stars = Stars(care) },
                new Review { name = Names[(first + 7) % Names.Length], textKey = "review.level." + Grade(level), stars = Math.Max(2, Stars(level)) },
            };
        }
    }
}
