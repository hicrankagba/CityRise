using System;
using System.Collections.Generic;
using CityRise.City;
using CityRise.Core;
using UnityEngine;

namespace CityRise.Progression
{
    /// <summary>
    /// Oyunun kuralları (görünümden bağımsız): işletme kurma, gelir biriktirme ve toplama,
    /// yükseltme, XP ve seviye, aşama değişince yeni halkaların açılması.
    /// Sahne ve arayüz bu sınıfın olaylarını dinler; ileride aynı kurallar sunucuda da çalışabilir.
    /// </summary>
    public class CityEconomy
    {
        public enum BuildCheck { Ok, LevelTooLow, NotEnoughCash, PlotUnavailable, StageLocked, PlotTooSmall }

        public readonly PlayerProfile profile;
        public readonly ProgressionConfig config;
        public readonly BusinessCatalog catalog;
        public readonly CityLayout layout;

        /// <summary>Para, XP ya da işletmeler değişti.</summary>
        public event Action Changed;
        /// <summary>Yeni seviye ve o seviyede açılan işletmeler.</summary>
        public event Action<int, List<BusinessDefinition>> LeveledUp;
        /// <summary>Yeni aşama ve açılan bloklar.</summary>
        public event Action<CityStage, List<Vector2Int>> StageUnlocked;
        public event Action<Plot, OwnedBusiness> BusinessBuilt;
        /// <summary>Komşunun hazır işletmesi satın alındı.</summary>
        public event Action<Plot, OwnedBusiness> BusinessAcquired;
        public event Action<Plot, OwnedBusiness> BusinessUpgraded;
        public event Action<Plot, double, long> Collected;
        /// <summary>Dükkanın görünümü değişti (satın alma ya da seçim).</summary>
        public event Action<Plot, OwnedBusiness> LookChanged;
        /// <summary>Bir ürün satıldı (dükkan, ürün, fiyat).</summary>
        public event Action<OwnedBusiness, Product, long> Sold;
        /// <summary>Stok değişti (sipariş ya da satış).</summary>
        public event Action<OwnedBusiness> StockChanged;
        /// <summary>Dükkanın stoğu tamamen bitti.</summary>
        public event Action<OwnedBusiness> SoldOut;
        /// <summary>Tedarik kamyonu geldi (dükkan, ürün, adet).</summary>
        public event Action<OwnedBusiness, Product, int> DeliveryArrived;
        /// <summary>Sipariş verildi (kamyon yola çıktı).</summary>
        public event Action<OwnedBusiness, Delivery> DeliveryOrdered;

        public CityEconomy(PlayerProfile profile, ProgressionConfig config, BusinessCatalog catalog, CityLayout layout)
        {
            this.profile = profile;
            this.config = config;
            this.catalog = catalog;
            this.layout = layout;
        }

        /// <summary>
        /// Kayıttan dönüşte düzeni oyuncunun durumuna getirir: ulaşılan aşamanın halkalarını açar,
        /// sahip olunan işletmeleri arsalarına yerleştirir. Sahne kurulmadan önce çağrılır.
        /// </summary>
        public void Restore()
        {
            UnlockUpTo(profile.stage);
            foreach (var owned in profile.businesses)
            {
                var plot = layout.FindPlot(owned.plotId);
                var def = catalog.Find(owned.businessId);
                if (plot == null || def == null) continue;
                Occupy(plot, def);
            }
        }

        // ------------------------------------------------------------ Kurma

        public long LandPrice(Plot plot) => plot.Area * config.landPricePerCell;

        public long TotalPrice(BusinessDefinition def, Plot plot) => def.buildCost + LandPrice(plot);

        public bool IsOpen(Plot plot) => plot != null && plot.unlockStage <= profile.stage && plot.type != PlotType.Locked;

        public BuildCheck CanBuild(BusinessDefinition def, Plot plot)
        {
            if (plot == null || plot.type != PlotType.ForSale || !IsOpen(plot)) return BuildCheck.PlotUnavailable;
            if (def.requiredStage > profile.stage) return BuildCheck.StageLocked;
            if (profile.level < def.requiredLevel) return BuildCheck.LevelTooLow;
            if (plot.cells.width < def.footprint.x || plot.cells.height < def.footprint.y) return BuildCheck.PlotTooSmall;
            if (profile.cash < TotalPrice(def, plot)) return BuildCheck.NotEnoughCash;
            return BuildCheck.Ok;
        }

        public bool Build(BusinessDefinition def, Plot plot)
        {
            if (CanBuild(def, plot) != BuildCheck.Ok) return false;
            long price = TotalPrice(def, plot);
            profile.cash -= price;
            profile.stats.totalSpent += price;
            Occupy(plot, def);
            var owned = new OwnedBusiness { plotId = plot.id, businessId = def.id };
            GiveStarterStock(owned);
            profile.businesses.Add(owned);
            BusinessBuilt?.Invoke(plot, owned);
            AddXp(Mathf.Max(1, Mathf.RoundToInt(price * config.xpPerBuildDollar)));
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------ Hazır işletme satın alma

        /// <summary>
        /// Komşunun (şimdilik NPC) işletmesinin fiyatı: tasarım belgesindeki işletme değeri formülü,
        /// $50'ye yuvarlanmış. Oyuncular arası satış gelince aynı değer ilan fiyatının tabanı olur.
        /// </summary>
        public long AcquirePrice(Plot plot)
        {
            var def = plot != null ? catalog.Find(plot.occupantId) : null;
            if (def == null) return 0;
            double value = EconomyRules.BusinessValue(def.NetPerHour * 24, config.businessValueK, config.businessValueM, LandPrice(plot));
            return (long)(Math.Round(value / 50.0) * 50);
        }

        public BuildCheck CanAcquire(Plot plot)
        {
            var def = plot != null ? catalog.Find(plot.occupantId) : null;
            if (def == null || plot.type != PlotType.Business || profile.Find(plot.id) != null) return BuildCheck.PlotUnavailable;
            if (def.requiredStage > profile.stage) return BuildCheck.StageLocked;
            if (profile.level < def.requiredLevel) return BuildCheck.LevelTooLow;
            if (profile.cash < AcquirePrice(plot)) return BuildCheck.NotEnoughCash;
            return BuildCheck.Ok;
        }

        public bool Acquire(Plot plot)
        {
            if (CanAcquire(plot) != BuildCheck.Ok) return false;
            long price = AcquirePrice(plot);
            profile.cash -= price;
            profile.stats.totalSpent += price;
            // Komşunun işletmesi zaten çalışıyor: seviye 2 olarak devralınır.
            var owned = new OwnedBusiness { plotId = plot.id, businessId = plot.occupantId, acquired = true, level = 2 };
            // Komşunun dükkanındaki süsler dükkanla birlikte gelir.
            owned.look.GiveAllDecor();
            GiveStarterStock(owned);
            profile.businesses.Add(owned);
            BusinessAcquired?.Invoke(plot, owned);
            AddXp(Mathf.Max(1, Mathf.RoundToInt(price * config.xpPerBuildDollar)));
            Changed?.Invoke();
            return true;
        }

        static void Occupy(Plot plot, BusinessDefinition def)
        {
            plot.type = PlotType.Business;
            plot.occupantId = def.id;
            plot.styleId = def.styleId;
        }

        // ------------------------------------------------------------ Gelir

        /// <summary>Saatlik net kazanç: seviye, haftalık etkinlik ve müşteri memnuniyeti dahil.</summary>
        public double NetPerHour(OwnedBusiness owned) => BaseNetPerHour(owned) * Satisfaction.IncomeMultiplier(owned.rating);

        /// <summary>Memnuniyet katılmadan saatlik net kazanç.</summary>
        double BaseNetPerHour(OwnedBusiness owned)
        {
            var def = catalog.Find(owned.businessId);
            // Haftalık etkinlikteki işletme türü katlı kazanır.
            return def == null ? 0 : def.NetPerHourAt(owned.level) * WeeklyEvent.IncomeMultiplier(owned.businessId);
        }

        // ------------------------------------------------------------ Müşteri memnuniyeti

        /// <summary>Puan belirgin biçimde düştü (false) ya da çok yükseldi (true).</summary>
        public event Action<OwnedBusiness, bool> RatingAlert;
        readonly HashSet<int> lowAlerted = new HashSet<int>(), highAlerted = new HashSet<int>();

        public int MaxLevel(OwnedBusiness b) => catalog.Find(b.businessId)?.maxLevel ?? 1;

        /// <summary>Canlı satışta müşterinin puana anlık etkisi.</summary>
        public void Rate(OwnedBusiness b, double delta)
        {
            b.rating = Satisfaction.Clamp(b.rating + delta);
            CheckRating(b);
        }

        void TickRating(OwnedBusiness b, double seconds)
        {
            Satisfaction.Drift(b, Satisfaction.Target(b, MaxLevel(b)), seconds);
            CheckRating(b);
        }

        void CheckRating(OwnedBusiness b)
        {
            b.bestRating = Math.Max(b.bestRating, b.rating);
            // Sınırda gidip gelirken bildirim tekrarlanmasın: yeniden uyarmak için puan 0,3 geri dönmeli.
            if (b.rating < Satisfaction.LowMark) { if (lowAlerted.Add(b.plotId)) RatingAlert?.Invoke(b, false); }
            else if (b.rating > Satisfaction.LowMark + 0.3) lowAlerted.Remove(b.plotId);
            if (b.rating >= Satisfaction.HighMark) { if (highAlerted.Add(b.plotId)) RatingAlert?.Invoke(b, true); }
            else if (b.rating < Satisfaction.HighMark - 0.3) highAlerted.Remove(b.plotId);
        }

        /// <summary>Kayıttan dönüşte zaten düşük ya da yüksek olan puanlar yeniden duyurulmaz.</summary>
        void RememberRatings()
        {
            foreach (var b in profile.businesses)
            {
                if (b.rating < Satisfaction.Min) b.rating = Satisfaction.Start;
                if (b.rating < Satisfaction.LowMark) lowAlerted.Add(b.plotId);
                if (b.rating >= Satisfaction.HighMark) highAlerted.Add(b.plotId);
            }
        }

        /// <summary>Kasanın alabileceği en fazla para (dolunca satış durur; toplamak gerekir).</summary>
        public double Capacity(OwnedBusiness owned) => Math.Max(50, BaseNetPerHour(owned) / Products.AverageProfit(owned.businessId) * AveragePrice(owned.businessId) * config.storageHours);

        // ------------------------------------------------------------ Satış ve stok

        /// <summary>Saatte kaç ürün satılır: hedef net kâr / ortalama kâr (seviye ve etkinlik dahil).</summary>
        public double SalesPerHour(OwnedBusiness b) => NetPerHour(b) / Products.AverageProfit(b.businessId);

        static double AveragePrice(string businessId)
        {
            var list = Products.For(businessId);
            if (list.Length == 0) return 1;
            double sum = 0;
            foreach (var p in list) sum += p.price;
            return sum / list.Length;
        }

        public int StockCapacity(OwnedBusiness b) => Products.Capacity(b.level);

        /// <summary>Yeni dükkan: her üründen bir sipariş kadar hediye stok.</summary>
        public void GiveStarterStock(OwnedBusiness b)
        {
            if (b.stockGiven) return;
            b.stockGiven = true;
            foreach (var p in Products.For(b.businessId))
            {
                if (b.Count(p.id) < Products.Batch) b.Add(p.id, Products.Batch - b.Count(p.id));
                if (b.DepotCount(p.id) < 10) b.AddDepot(p.id, 10 - b.DepotCount(p.id));
            }
            GiveStarterIngredients(b);
        }

        /// <summary>Üretim yapan dükkana bir kez başlangıç hammaddesi.</summary>
        void GiveStarterIngredients(OwnedBusiness b)
        {
            if (b.ingredientsGiven) return;
            b.ingredientsGiven = true;
            foreach (var i in Products.IngredientsFor(b.businessId))
                if (b.DepotCount(i.id) < 8) b.AddDepot(i.id, 8 - b.DepotCount(i.id));
        }

        /// <summary>Eski kayıtlarda stok yoksa bir kez başlangıç stoğu ve hammaddesi verilir.</summary>
        public void MigrateStock()
        {
            foreach (var b in profile.businesses) { GiveStarterStock(b); GiveStarterIngredients(b); }
            RememberRatings();
        }

        public int DepotCapacity(OwnedBusiness b) => Products.DepotCapacity(b.depotLevel);

        /// <summary>Depoda (yoldakiler dahil) boş yer.</summary>
        public int DepotFree(OwnedBusiness b) => Math.Max(0, DepotCapacity(b) - b.DepotTotal() - b.OnTheWayTotal());

        /// <summary>Bir parti siparişin miktarı ve fiyatı (depoda yer kadar).</summary>
        public long RestockCost(OwnedBusiness b, Product p, out int amount, bool express = false)
        {
            amount = Math.Min(Products.Batch, DepotFree(b));
            long cost = Math.Max(0, amount) * p.cost;
            return express ? (long)Math.Ceiling(cost * Products.ExpressMultiplier) : cost;
        }

        /// <summary>Tedarikçiden bir parti ürün sipariş eder: para ödenir, kamyon yola çıkar, varınca depoya girer.</summary>
        public bool Restock(int plotId, string productId, bool express = false)
        {
            var b = profile.Find(plotId);
            if (b == null) return false;
            var p = Products.Find(b.businessId, productId);
            if (p == null) return false;
            // Dükkanda üretilen ürün satın alınmaz (hammaddesi alınır, makinede yapılır).
            if (Products.RecipeFor(b.businessId, productId) != null) return false;
            long cost = RestockCost(b, p, out int amount, express);
            if (amount <= 0 || profile.cash < cost) return false;
            profile.cash -= cost;
            profile.stats.totalSpent += cost;
            var now = DateTime.UtcNow;
            double secs = express ? Products.ExpressDeliverySeconds : Products.NormalDeliverySeconds;
            // Aynı dükkana birden çok sipariş tek kamyonla gelir: varış en son siparişe göre değil, ayrı ayrı.
            var d = new Delivery { id = p.id, amount = amount, express = express, orderTicks = now.Ticks, arriveTicks = now.AddSeconds(secs).Ticks };
            b.deliveries.Add(d);
            DeliveryOrdered?.Invoke(b, d);
            StockChanged?.Invoke(b);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Her ürün için bir parti sipariş eder (para ve depo yettiği kadar).</summary>
        public int RestockAll(int plotId, bool express = false)
        {
            var b = profile.Find(plotId);
            if (b == null) return 0;
            int n = 0;
            foreach (var p in Products.IngredientsFor(b.businessId))
                if (Restock(plotId, p.id, express)) n++;
            foreach (var p in Products.For(b.businessId))
                if (Restock(plotId, p.id, express)) n++;
            return n;
        }

        public bool CanUpgradeDepot(OwnedBusiness b) => b.depotLevel < Products.MaxDepotLevel && profile.cash >= Products.DepotUpgradeCost(b.depotLevel);

        public bool UpgradeDepot(int plotId)
        {
            var b = profile.Find(plotId);
            if (b == null || !CanUpgradeDepot(b)) return false;
            long cost = Products.DepotUpgradeCost(b.depotLevel);
            profile.cash -= cost;
            profile.stats.totalSpent += cost;
            b.depotLevel++;
            AddXp(Mathf.Max(1, Mathf.RoundToInt(cost * config.xpPerUpgradeDollar)));
            StockChanged?.Invoke(b);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Varış zamanı gelen siparişleri depoya alır.</summary>
        void ArriveDeliveries(OwnedBusiness b, bool notify)
        {
            long now = DateTime.UtcNow.Ticks;
            bool any = false;
            for (int i = b.deliveries.Count - 1; i >= 0; i--)
            {
                var d = b.deliveries[i];
                if (d.arriveTicks > now) continue;
                b.deliveries.RemoveAt(i);
                b.AddDepot(d.id, d.amount);
                any = true;
                if (notify) DeliveryArrived?.Invoke(b, Products.Find(b.businessId, d.id), d.amount);
            }
            if (any) StockChanged?.Invoke(b);
        }

        /// <summary>Çalışan depodan raflara ürün taşır (en boş raftan başlayarak). Kaç ürün taşındığını döndürür.</summary>
        int Refill(OwnedBusiness b, int max)
        {
            int moved = 0, cap = StockCapacity(b);
            var list = Products.For(b.businessId);
            while (moved < max)
            {
                Product best = null;
                int bestCount = int.MaxValue;
                foreach (var p in list)
                {
                    int c = b.Count(p.id);
                    if (c >= cap || b.DepotCount(p.id) <= 0) continue;
                    if (c < bestCount) { bestCount = c; best = p; }
                }
                if (best == null) break;
                b.AddDepot(best.id, -1);
                b.Add(best.id, 1);
                moved++;
            }
            if (moved > 0) StockChanged?.Invoke(b);
            return moved;
        }

        // ------------------------------------------------------------ Üretim

        public event Action<OwnedBusiness, ProductionSlot> ProductionReady;
        public event Action<OwnedBusiness> ProductionChanged;

        public enum ProduceCheck { Ok, NoRecipe, NoSlot, NoIngredient, DepotFull }

        public ProduceCheck CanProduce(OwnedBusiness b, string productId)
        {
            var r = Products.RecipeFor(b.businessId, productId);
            if (r == null) return ProduceCheck.NoRecipe;
            if (b.production.Count >= Products.SlotCount(b.level)) return ProduceCheck.NoSlot;
            if (b.DepotCount(r.ingredient) < r.ingredientAmount) return ProduceCheck.NoIngredient;
            return ProduceCheck.Ok;
        }

        /// <summary>Makineye bir parti koyar: hammadde depodan düşer, süre bitince ürün hazır olur.</summary>
        public bool StartProduction(int plotId, string productId)
        {
            var b = profile.Find(plotId);
            if (b == null || CanProduce(b, productId) != ProduceCheck.Ok) return false;
            var r = Products.RecipeFor(b.businessId, productId);
            PutInMachine(b, r);
            AddXp(1);
            ProductionChanged?.Invoke(b);
            StockChanged?.Invoke(b);
            Changed?.Invoke();
            return true;
        }

        static void PutInMachine(OwnedBusiness b, Recipe r)
        {
            b.AddDepot(r.ingredient, -r.ingredientAmount);
            var now = DateTime.UtcNow;
            b.production.Add(new ProductionSlot { product = r.product, output = r.output, startTicks = now.Ticks, endTicks = now.AddSeconds(r.seconds).Ticks });
        }

        public static bool IsReady(ProductionSlot s) => DateTime.UtcNow.Ticks >= s.endTicks;

        /// <summary>Hazır partileri depoya alır (Hay Day gibi: dokununca toplanır). Alınan ürün sayısı.</summary>
        public int CollectProduction(int plotId)
        {
            var b = profile.Find(plotId);
            if (b == null) return 0;
            int n = 0;
            for (int i = b.production.Count - 1; i >= 0; i--)
            {
                var s = b.production[i];
                if (!IsReady(s)) continue;
                b.production.RemoveAt(i);
                b.AddDepot(s.product, s.output);
                n += s.output;
            }
            if (n > 0)
            {
                AddXp(Math.Max(1, n / 4));
                ProductionChanged?.Invoke(b);
                StockChanged?.Invoke(b);
                Changed?.Invoke();
            }
            return n;
        }

        readonly HashSet<ProductionSlot> announced = new HashSet<ProductionSlot>();

        void TickProduction(OwnedBusiness b)
        {
            foreach (var s in b.production)
                if (IsReady(s) && announced.Add(s)) ProductionReady?.Invoke(b, s);
        }

        /// <summary>"Rafa diz": depodaki ürünleri hemen raflara taşır.</summary>
        public int RefillNow(int plotId)
        {
            var b = profile.Find(plotId);
            if (b == null) return 0;
            int n = Refill(b, int.MaxValue);
            if (n > 0) Changed?.Invoke();
            return n;
        }

        /// <summary>Canlı satış: dükkan içindeki bir müşteri belirli bir ürünü kasada öder. tip: bahşiş oranı.</summary>
        public bool SellOne(int plotId, string productId, double tip = 0)
        {
            var b = profile.Find(plotId);
            if (b == null || b.Count(productId) <= 0 || b.stored >= Capacity(b)) return false;
            var p = Products.Find(b.businessId, productId);
            if (p == null) return false;
            b.Add(p.id, -1);
            long price = p.price + (long)Math.Round(p.price * tip);
            b.stored += price * (1 - WageRate(b));
            b.unitsSold++;
            Sold?.Invoke(b, p, price);
            StockChanged?.Invoke(b);
            if (b.TotalStock() == 0 && b.DepotTotal() == 0) SoldOut?.Invoke(b);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Satış: stoktaki ürünlerden rastgele biri satılır, fiyatı kasaya girer.</summary>
        int Sell(OwnedBusiness b, int count, bool notify)
        {
            var list = Products.For(b.businessId);
            int sold = 0;
            for (int i = 0; i < count; i++)
            {
                if (b.stored >= Capacity(b)) break;
                int inStock = 0;
                foreach (var p in list) if (b.Count(p.id) > 0) inStock++;
                if (inStock == 0) break;
                int pick = rng.Next(inStock);
                foreach (var p in list)
                {
                    if (b.Count(p.id) <= 0) continue;
                    if (pick-- > 0) continue;
                    b.Add(p.id, -1);
                    b.stored += p.price * (1 - WageRate(b));
                    b.unitsSold++;
                    sold++;
                    if (notify) Sold?.Invoke(b, p, p.price);
                    break;
                }
            }
            if (sold > 0)
            {
                StockChanged?.Invoke(b);
                if (b.TotalStock() == 0 && b.DepotTotal() == 0) SoldOut?.Invoke(b);
            }
            return sold;
        }

        readonly System.Random rng = new System.Random();

        /// <summary>Oyun açıkken: müşteriler raftaki ürünleri alır.</summary>
        /// <summary>Dükkan içinde müşteriler kendileri satın alıyorsa (canlı satış) otomatik satış yapılmaz.</summary>
        public int LiveSalesPlotId = -1;

        double managerTimer;

        public void Tick(double seconds)
        {
            // Müdürler saniyede bir bakar (her karede gerek yok).
            managerTimer += seconds;
            bool managersWork = managerTimer >= 1;
            if (managersWork) managerTimer = 0;
            foreach (var b in profile.businesses)
            {
                ArriveDeliveries(b, true);
                TickProduction(b);
                TickRating(b, seconds);
                if (managersWork && b.Managed) RunManager(b);
                // Çalışan, dükkanın satış hızına yetişir (yoksa büyük dükkanlarda yükseltme satışı artırmazdı).
                b.refillCarry += Math.Max(Products.RefillPerSecond, SalesPerHour(b) / 3600.0 * 1.5) * seconds;
                int r = (int)Math.Floor(b.refillCarry);
                if (r > 0) { b.refillCarry -= r; Refill(b, r); }
                if (b.plotId == LiveSalesPlotId) { b.salesCarry = 0; continue; }
                if (b.TotalStock() == 0 || b.stored >= Capacity(b)) { b.salesCarry = 0; continue; }
                b.salesCarry += SalesPerHour(b) * seconds / 3600.0;
                int n = (int)Math.Floor(b.salesCarry);
                if (n <= 0) continue;
                b.salesCarry -= n;
                Sell(b, n, true);
            }
        }

        /// <summary>Oyun kapalıyken yapılan satışlar (en fazla 8 saat, stok ve kasa elverdiğince).</summary>
        public double ApplyOffline(double hoursAway)
        {
            double total = 0;
            double hours = Math.Min(hoursAway, EconomyRules.OfflineIncomeCapHours);
            foreach (var b in profile.businesses)
            {
                double before = b.stored;
                ArriveDeliveries(b, false);
                if (b.Managed)
                {
                    SellManagedOffline(b, (int)Math.Floor(SalesPerHour(b) * hours));
                    total += b.stored - before;
                    Satisfaction.DriftOffline(b, Satisfaction.Target(b, MaxLevel(b), shelvesFull: true), hours * 3600);
                    continue;
                }
                // Yokken çalışan rafları depodan doldurmaya devam eder.
                int want = (int)Math.Floor(SalesPerHour(b) * hours);
                while (want > 0)
                {
                    Refill(b, int.MaxValue);
                    int sold = Sell(b, want, false);
                    if (sold == 0) break;
                    want -= sold;
                }
                Refill(b, int.MaxValue);
                total += b.stored - before;
                Satisfaction.DriftOffline(b, Satisfaction.Target(b, MaxLevel(b)), hours * 3600);
            }
            return total;
        }

        public double Collect(int plotId)
        {
            var owned = profile.Find(plotId);
            if (owned == null || owned.stored < 1) return 0;
            double amount = Math.Floor(owned.stored);
            owned.stored -= amount;
            profile.cash += amount;
            profile.stats.totalEarned += amount;
            profile.stats.collects++;
            long xp = Math.Max(config.minCollectXp, (long)Math.Round(amount * config.xpPerCollectDollar));
            Collected?.Invoke(layout.FindPlot(plotId), amount, xp);
            AddXp(xp);
            Changed?.Invoke();
            return amount;
        }

        // ------------------------------------------------------------ Müdür

        /// <summary>Müdür için gereken dükkan seviyesi.</summary>
        public const int ManagerMinLevel = 2;
        /// <summary>Müdürün her satıştan aldığı pay.</summary>
        public const double ManagerWage = 0.10;

        static double WageRate(OwnedBusiness b) => b.Managed ? ManagerWage : 0;

        /// <summary>İşe alma bedeli: kurulum bedelinin yarısı ($50'ye yuvarlanır).</summary>
        public long ManagerCost(OwnedBusiness b)
        {
            var def = catalog.Find(b.businessId);
            return def == null ? 0 : (long)(Math.Round(def.buildCost * 0.5 / 50.0) * 50);
        }

        public bool CanHireManager(OwnedBusiness b) => !b.hasManager && b.level >= ManagerMinLevel && profile.cash >= ManagerCost(b);

        public bool HireManager(int plotId)
        {
            var b = profile.Find(plotId);
            if (b == null || !CanHireManager(b)) return false;
            long cost = ManagerCost(b);
            profile.cash -= cost;
            profile.stats.totalSpent += cost;
            b.hasManager = b.managerOn = true;
            AddXp(Mathf.Max(1, Mathf.RoundToInt(cost * config.xpPerUpgradeDollar)));
            return true;
        }

        /// <summary>İşe alınmış müdürü durdurur ya da yeniden başlatır (ücretsiz).</summary>
        public void ToggleManager(int plotId)
        {
            var b = profile.Find(plotId);
            if (b == null || !b.hasManager) return;
            b.managerOn = !b.managerOn;
            Changed?.Invoke();
        }

        /// <summary>
        /// Müdürün işi: hazır partileri depoya alır, azalan ürünü pişirir, biten ürünü ve hammaddeyi sipariş eder.
        /// Rafa sığacak kadar mal tuttuğu için depo tıkanmaz.
        /// </summary>
        void RunManager(OwnedBusiness b)
        {
            bool acted = false;
            for (int i = b.production.Count - 1; i >= 0; i--)
            {
                var s = b.production[i];
                if (!IsReady(s)) continue;
                b.production.RemoveAt(i);
                b.AddDepot(s.product, s.output);
                acted = true;
            }

            int cap = StockCapacity(b);
            // Önce hammadde: makineler boş kalmasın.
            foreach (var p in Products.IngredientsFor(b.businessId))
                if (b.DepotCount(p.id) + b.OnTheWay(p.id) < Products.Batch / 2) acted |= ManagerOrder(b, p);
            while (b.production.Count < Products.SlotCount(b.level))
            {
                Recipe next = null;
                int least = cap;
                foreach (var p in Products.For(b.businessId))
                {
                    if (CanProduce(b, p.id) != ProduceCheck.Ok) continue;
                    int have = b.Count(p.id) + b.DepotCount(p.id);
                    foreach (var s in b.production) if (s.product == p.id) have += s.output;
                    if (have < least) { least = have; next = Products.RecipeFor(b.businessId, p.id); }
                }
                if (next == null) break;
                PutInMachine(b, next);
                acted = true;
            }

            // En çok eksilen üründen başlayarak sipariş (depoda yer ve para oldukça).
            while (true)
            {
                Product need = null;
                int least = cap - Products.Batch / 2;
                foreach (var p in Products.For(b.businessId))
                {
                    if (Products.RecipeFor(b.businessId, p.id) != null) continue;
                    int have = b.Count(p.id) + b.DepotCount(p.id) + b.OnTheWay(p.id);
                    if (have < least) { least = have; need = p; }
                }
                if (need == null || !ManagerOrder(b, need)) break;
                acted = true;
            }
            if (!acted) return;
            ProductionChanged?.Invoke(b);
            StockChanged?.Invoke(b);
            Changed?.Invoke();
        }

        /// <summary>Müdür siparişi önce dükkanın kasasından, yetmezse oyuncunun nakdinden öder.</summary>
        bool ManagerOrder(OwnedBusiness b, Product p)
        {
            long cost = RestockCost(b, p, out int amount);
            // Az boş yer için kırıntı sipariş verilmez.
            if (amount < Products.Batch / 2 || b.stored + profile.cash < cost) return false;
            double fromTill = Math.Min(b.stored, cost);
            b.stored -= fromTill;
            profile.cash -= cost - fromTill;
            profile.stats.totalSpent += cost;
            var now = DateTime.UtcNow;
            var d = new Delivery { id = p.id, amount = amount, orderTicks = now.Ticks, arriveTicks = now.AddSeconds(Products.NormalDeliverySeconds).Ticks };
            b.deliveries.Add(d);
            DeliveryOrdered?.Invoke(b, d);
            return true;
        }

        /// <summary>
        /// Oyun kapalıyken müdürlü dükkan: mal bitmez; her satıştan ürünün maliyeti ve müdürün payı düşülür.
        /// Raftaki stok olduğu gibi kalır.
        /// </summary>
        void SellManagedOffline(OwnedBusiness b, int count)
        {
            var list = Products.For(b.businessId);
            if (list.Length == 0) return;
            double cap = Capacity(b);
            for (int i = 0; i < count && b.stored < cap; i++)
            {
                var p = list[rng.Next(list.Length)];
                b.stored += p.price * (1 - ManagerWage) - UnitCost(b.businessId, p);
                b.unitsSold++;
            }
        }

        /// <summary>Bir ürünün maliyeti: alış fiyatı ya da tarifteki hammadde payı.</summary>
        public static double UnitCost(string businessId, Product p)
        {
            var r = Products.RecipeFor(businessId, p.id);
            return r == null ? p.cost : (double)Products.Ingredient(r.ingredient).cost * r.ingredientAmount / r.output;
        }

        // ------------------------------------------------------------ Günlük ödül

        public const int DailyCycle = 7;

        static int Today => (int)(DateTime.Now.Date.Ticks / TimeSpan.TicksPerDay);

        public bool DailyReady => Today > profile.dailyLastDay;

        /// <summary>Şimdi alınacak ödülün kaçıncı gün olduğu (1-7). Bir gün atlanırsa baştan başlar.</summary>
        public int DailyDay => (Today == profile.dailyLastDay + 1 ? profile.dailyStreak % DailyCycle : 0) + 1;

        /// <summary>Günün ödülü: gün ve seviyeyle büyür; yedinci gün iki katıdır.</summary>
        public long DailyReward(int day) => (150L * day + 50L * profile.level) * (day == DailyCycle ? 2 : 1);

        public long ClaimDaily()
        {
            if (!DailyReady) return 0;
            int day = DailyDay;
            long reward = DailyReward(day);
            profile.dailyStreak = day;
            profile.dailyLastDay = Today;
            profile.cash += reward;
            Changed?.Invoke();
            return reward;
        }

        // ------------------------------------------------------------ İstatistik

        /// <summary>İşletmenin bugünkü değeri (hazır işletme satın alma formülüyle aynı).</summary>
        public double BusinessWorth(OwnedBusiness b)
        {
            var plot = layout.FindPlot(b.plotId);
            return EconomyRules.BusinessValue(NetPerHour(b) * 24, config.businessValueK, config.businessValueM, plot != null ? LandPrice(plot) : 0);
        }

        /// <summary>Toplam servet: nakit + kasalardaki para + işletmelerin değeri.</summary>
        public double NetWorth()
        {
            double w = profile.cash;
            foreach (var b in profile.businesses) w += b.stored + BusinessWorth(b);
            return w;
        }

        public double TotalPerHour()
        {
            double t = 0;
            foreach (var b in profile.businesses) t += NetPerHour(b);
            return t;
        }

        // ------------------------------------------------------------ Görünüm

        /// <summary>Seçeneğin şu anki fiyatı: daha önce alındıysa 0.</summary>
        public long LookPrice(OwnedBusiness owned, ShopOptions.Group group, int index)
        {
            var opts = ShopOptions.Options(group);
            if (index < 0 || index >= opts.Length) return 0;
            return owned.look.Owns(ShopOptions.Key(group, index)) ? 0 : opts[index].price;
        }

        /// <summary>Renk/zemin/lamba/tabela/tente seçimi. Alınmamışsa parası ödenir. index = -1: varsayılana dön (tente: kaldır).</summary>
        public bool ChooseLook(int plotId, ShopOptions.Group group, int index)
        {
            var owned = profile.Find(plotId);
            if (owned == null) return false;
            long price = LookPrice(owned, group, index);
            if (profile.cash < price) return false;
            profile.cash -= price;
            profile.stats.totalSpent += price;
            if (index >= 0) { string key = ShopOptions.Key(group, index); if (!owned.look.Owns(key)) owned.look.bought.Add(key); }
            owned.look.Set(group, index);
            if (price > 0) AddXp(Mathf.Max(1, Mathf.RoundToInt(price * config.xpPerUpgradeDollar)));
            LookChanged?.Invoke(layout.FindPlot(plotId), owned);
            Changed?.Invoke();
            return true;
        }

        public long DecorPrice(OwnedBusiness owned, string decorId)
        {
            if (owned.look.Owns(ShopOptions.Key(ShopOptions.Group.Decor, decorId))) return 0;
            foreach (var d in ShopOptions.Decor) if (d.id == decorId) return d.price;
            return 0;
        }

        /// <summary>Dekoru açar/kapatır; ilk açışta satın alınır.</summary>
        public bool ToggleDecor(int plotId, string decorId)
        {
            var owned = profile.Find(plotId);
            if (owned == null) return false;
            var look = owned.look;
            if (look.Has(decorId))
            {
                look.decor.Remove(decorId);
            }
            else
            {
                long price = DecorPrice(owned, decorId);
                if (profile.cash < price) return false;
                profile.cash -= price;
            profile.stats.totalSpent += price;
                string key = ShopOptions.Key(ShopOptions.Group.Decor, decorId);
                if (!look.Owns(key)) look.bought.Add(key);
                look.decor.Add(decorId);
                if (price > 0) AddXp(Mathf.Max(1, Mathf.RoundToInt(price * config.xpPerUpgradeDollar)));
            }
            LookChanged?.Invoke(layout.FindPlot(plotId), owned);
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------ Yükseltme

        public long UpgradeCost(OwnedBusiness owned)
        {
            var def = catalog.Find(owned.businessId);
            return def == null ? 0 : def.UpgradeCost(owned.level);
        }

        public bool CanUpgrade(OwnedBusiness owned)
        {
            var def = catalog.Find(owned.businessId);
            return def != null && owned.level < def.maxLevel && profile.cash >= UpgradeCost(owned);
        }

        public bool Upgrade(int plotId)
        {
            var owned = profile.Find(plotId);
            if (owned == null || !CanUpgrade(owned)) return false;
            long cost = UpgradeCost(owned);
            profile.cash -= cost;
            profile.stats.totalSpent += cost;
            owned.level++;
            BusinessUpgraded?.Invoke(layout.FindPlot(plotId), owned);
            AddXp(Mathf.Max(1, Mathf.RoundToInt(cost * config.xpPerUpgradeDollar)));
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------ XP, seviye, aşama

        public void AddXp(long amount)
        {
            profile.xp += amount;
            while (profile.xp >= profile.XpToNextLevel)
            {
                profile.xp -= profile.XpToNextLevel;
                profile.level++;
                profile.cash += profile.level * config.levelUpCashPerLevel;
                LeveledUp?.Invoke(profile.level, catalog.UnlockedAt(profile.level));

                var stage = config.StageForLevel(profile.level);
                if (stage > profile.stage)
                {
                    profile.stage = stage;
                    var blocks = UnlockUpTo(stage);
                    StageUnlocked?.Invoke(stage, blocks);
                }
            }
            Changed?.Invoke();
        }

        /// <summary>Halka r, aşama r'de açılır; başlangıç kasabası (halka 0-1) Seyyar'dır.</summary>
        public static int MaxRingFor(CityStage stage) => Mathf.Max(StartingTownGenerator.OpenRings, (int)stage);

        /// <summary>Verilen aşamaya kadar kilitli kalmış blokları satılık arsalara böler.</summary>
        public List<Vector2Int> UnlockUpTo(CityStage stage)
        {
            var opened = new List<Vector2Int>();
            var g = layout.grid;
            int maxRing = MaxRingFor(stage);
            for (int ring = 0; ring <= Mathf.Min(maxRing, g.radiusBlocks); ring++)
            for (int bx = -ring; bx <= ring; bx++)
            for (int by = -ring; by <= ring; by++)
            {
                var block = new Vector2Int(bx, by);
                if (CityGrid.Ring(block) != ring) continue;
                if (!layout.plots.Exists(p => p.block == block && p.type == PlotType.Locked)) continue;
                layout.UnlockBlock(block);
                opened.Add(block);
            }
            return opened;
        }
    }
}
