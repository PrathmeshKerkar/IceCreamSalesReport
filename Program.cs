// IceCreamSalesReport - .NET Core Solution
// Software Assessment 2026 - Dot Net Developer

using System;
using System.Collections.Generic;
using System.Globalization;

namespace IceCreamSalesReport
{
    class Program
    {
        static void Main(string[] args)
        {
            var records = DataLoader.LoadAndValidate(RawData.CsvData, out var errors);

            Console.WriteLine("=== ICE CREAM PARLOR SALES REPORT ===\n");

            // 1. Total Sales
            Reports.PrintTotalSales(records);

            // 2. Month-wise Sales Totals
            Reports.PrintMonthWiseSales(records);

            // 3. Most Popular Item Per Month (min, max, avg orders)
            Reports.PrintMostPopularItemPerMonth(records);

            // 4. Items Generating Most Revenue Per Month
            Reports.PrintTopRevenueItemPerMonth(records);

            // 5. Month-to-Month Growth Per Item
            Reports.PrintMonthToMonthGrowth(records);

            // 6. Data Inconsistencies
            Reports.PrintValidationErrors(errors);

            // -------------------------------------------------------
            // REFLECTION ANSWERS (commented out as instructed)
            // -------------------------------------------------------
            //
            // Q1: What was the most complex part of the assignment for you personally and why?
            //
            //     The most complex part was the month-to-month growth calculation.
            //     It requires tracking each SKU's total quantity sold per month,
            //     then aligning consecutive months for the same item — some items
            //     may not appear in every month, so you have to handle "no prior
            //     month" gracefully (showing N/A) rather than dividing by zero or
            //     showing a misleading 100% growth. Building the sorted list of
            //     distinct months first and then iterating in order kept the logic
            //     clean, but getting the edge cases right took the most thought.
            //
            // Q2: Describe a bug you expect to hit while implementing this and how
            //     you would debug it.
            //
            //     A likely bug is a wrong-key grouping when the month key is derived
            //     from the date string. If the date is parsed as a full DateTime and
            //     then formatted back to "yyyy-MM", a locale difference (e.g. dd/MM
            //     vs MM/dd) could silently swap months, causing January data to appear
            //     in a February bucket. I would debug this by printing the first few
            //     (raw date string -> parsed key) pairs immediately after parsing, then
            //     cross-checking the January row count against the raw CSV manually.
            //
            // Q3: Does your solution handle larger data sets without any performance
            //     implications?
            //
            //     For the scale of data in this exercise the solution is efficient:
            //     it makes a single pass to build all dictionaries, so grouping is
            //     O(n). Sorting the month and SKU keys is O(k log k) where k is the
            //     number of distinct keys — negligible. Memory usage is proportional
            //     to the number of distinct (month, SKU) pairs, not the raw row count.
            //     For very large files (millions of rows), the main concern would be
            //     loading everything into memory at once; a streaming reader that
            //     updates the dictionaries line-by-line (without storing all records)
            //     would scale further. The current structure already supports that
            //     refactor with minimal changes.
        }
    }

    // -----------------------------------------------------------------------
    // Data model
    // -----------------------------------------------------------------------

    class SaleRecord
    {
        public DateTime Date       { get; set; }
        public string  Sku        { get; set; } = string.Empty;
        public decimal UnitPrice  { get; set; }
        public int     Quantity   { get; set; }
        public decimal TotalPrice { get; set; }
    }

    class ValidationError
    {
        public int    LineNumber { get; set; }
        public string Raw        { get; set; } = string.Empty;
        public string Reason     { get; set; } = string.Empty;
    }

    // -----------------------------------------------------------------------
    // Data loading & validation
    // -----------------------------------------------------------------------

    static class DataLoader
    {
        public static List<SaleRecord> LoadAndValidate(string csv, out List<ValidationError> errors)
        {
            errors = new List<ValidationError>();
            var records = new List<SaleRecord>();

            var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            // skip header row
            for (int i = 1; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (string.IsNullOrWhiteSpace(line)) continue;

                var parts = line.Split(',');
                if (parts.Length != 5)
                {
                    errors.Add(new ValidationError
                    {
                        LineNumber = i + 1,
                        Raw        = line,
                        Reason     = "Expected 5 columns, found " + parts.Length
                    });
                    continue;
                }

                // Validate date
                if (!DateTime.TryParseExact(parts[0].Trim(), "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    errors.Add(new ValidationError
                    {
                        LineNumber = i + 1,
                        Raw        = line,
                        Reason     = $"Malformed date: '{parts[0].Trim()}'"
                    });
                    continue;
                }

                // Validate numerics
                if (!decimal.TryParse(parts[2].Trim(), out var unitPrice) ||
                    !int.TryParse(parts[3].Trim(), out var quantity)       ||
                    !decimal.TryParse(parts[4].Trim(), out var totalPrice))
                {
                    errors.Add(new ValidationError
                    {
                        LineNumber = i + 1,
                        Raw        = line,
                        Reason     = "Non-numeric value in UnitPrice, Quantity, or TotalPrice"
                    });
                    continue;
                }

                var sku = parts[1].Trim();

                // Business-rule validation — collect all failures per row
                var ruleViolations = new List<string>();

                if (unitPrice < 0)
                    ruleViolations.Add("UnitPrice < 0");

                if (quantity < 1)
                    ruleViolations.Add("Quantity < 1");

                if (totalPrice < 0)
                    ruleViolations.Add("TotalPrice < 0");

                if (unitPrice * quantity != totalPrice)
                    ruleViolations.Add(
                        $"UnitPrice({unitPrice}) x Quantity({quantity}) = {unitPrice * quantity} != TotalPrice({totalPrice})");

                if (ruleViolations.Count > 0)
                {
                    errors.Add(new ValidationError
                    {
                        LineNumber = i + 1,
                        Raw        = line,
                        Reason     = string.Join("; ", ruleViolations)
                    });
                    // Still include the record so reports reflect full data set
                }

                records.Add(new SaleRecord
                {
                    Date       = date,
                    Sku        = sku,
                    UnitPrice  = unitPrice,
                    Quantity   = quantity,
                    TotalPrice = totalPrice
                });
            }

            return records;
        }
    }

    // -----------------------------------------------------------------------
    // Reports
    // -----------------------------------------------------------------------

    static class Reports
    {
        // Helper: "yyyy-MM" month key
        private static string MonthKey(DateTime d) => d.ToString("yyyy-MM");

        // ------------------------------------------------------------------ 1
        public static void PrintTotalSales(List<SaleRecord> records)
        {
            decimal total = 0m;
            foreach (var r in records) total += r.TotalPrice;

            Console.WriteLine("------------------------------------------");
            Console.WriteLine("1. TOTAL SALES OF THE STORE");
            Console.WriteLine("------------------------------------------");
            Console.WriteLine($"   Total Revenue: {total:C0}");
            Console.WriteLine();
        }

        // ------------------------------------------------------------------ 2
        public static void PrintMonthWiseSales(List<SaleRecord> records)
        {
            var monthTotals = new Dictionary<string, decimal>();

            foreach (var r in records)
            {
                var key = MonthKey(r.Date);
                if (!monthTotals.ContainsKey(key)) monthTotals[key] = 0m;
                monthTotals[key] += r.TotalPrice;
            }

            var sortedMonths = new List<string>(monthTotals.Keys);
            sortedMonths.Sort();

            Console.WriteLine("------------------------------------------");
            Console.WriteLine("2. MONTH-WISE SALES TOTALS");
            Console.WriteLine("------------------------------------------");
            foreach (var m in sortedMonths)
                Console.WriteLine($"   {m}  ->  {monthTotals[m],10:C0}");
            Console.WriteLine();
        }

        // ------------------------------------------------------------------ 3
        public static void PrintMostPopularItemPerMonth(List<SaleRecord> records)
        {
            // month -> SKU -> list of per-row quantities
            var monthSkuOrders = new Dictionary<string, Dictionary<string, List<int>>>();

            foreach (var r in records)
            {
                var m = MonthKey(r.Date);
                if (!monthSkuOrders.ContainsKey(m))
                    monthSkuOrders[m] = new Dictionary<string, List<int>>();

                if (!monthSkuOrders[m].ContainsKey(r.Sku))
                    monthSkuOrders[m][r.Sku] = new List<int>();

                monthSkuOrders[m][r.Sku].Add(r.Quantity);
            }

            var sortedMonths = new List<string>(monthSkuOrders.Keys);
            sortedMonths.Sort();

            Console.WriteLine("------------------------------------------");
            Console.WriteLine("3. MOST POPULAR ITEM PER MONTH (by quantity sold)");
            Console.WriteLine("------------------------------------------");

            foreach (var m in sortedMonths)
            {
                string topSku   = string.Empty;
                int    topTotal = 0;

                foreach (var entry in monthSkuOrders[m])
                {
                    int skuTotal = ListSum(entry.Value);
                    if (skuTotal > topTotal)
                    {
                        topTotal = skuTotal;
                        topSku   = entry.Key;
                    }
                }

                var orders = monthSkuOrders[m][topSku];
                int   minQ = ListMin(orders);
                int   maxQ = ListMax(orders);
                double avgQ = ListAverage(orders);

                Console.WriteLine($"   {m}  ->  {topSku}");
                Console.WriteLine($"          Total Qty: {topTotal}  |  Min Order: {minQ}  |  Max Order: {maxQ}  |  Avg Order: {avgQ:F1}");
            }
            Console.WriteLine();
        }

        // ------------------------------------------------------------------ 4
        public static void PrintTopRevenueItemPerMonth(List<SaleRecord> records)
        {
            // month -> SKU -> total revenue
            var monthSkuRevenue = new Dictionary<string, Dictionary<string, decimal>>();

            foreach (var r in records)
            {
                var m = MonthKey(r.Date);
                if (!monthSkuRevenue.ContainsKey(m))
                    monthSkuRevenue[m] = new Dictionary<string, decimal>();

                if (!monthSkuRevenue[m].ContainsKey(r.Sku))
                    monthSkuRevenue[m][r.Sku] = 0m;

                monthSkuRevenue[m][r.Sku] += r.TotalPrice;
            }

            var sortedMonths = new List<string>(monthSkuRevenue.Keys);
            sortedMonths.Sort();

            Console.WriteLine("------------------------------------------");
            Console.WriteLine("4. TOP REVENUE ITEM PER MONTH");
            Console.WriteLine("------------------------------------------");

            foreach (var m in sortedMonths)
            {
                string  topSku     = string.Empty;
                decimal topRevenue = 0m;

                foreach (var entry in monthSkuRevenue[m])
                {
                    if (entry.Value > topRevenue)
                    {
                        topRevenue = entry.Value;
                        topSku     = entry.Key;
                    }
                }

                Console.WriteLine($"   {m}  ->  {topSku}  ({topRevenue:C0})");
            }
            Console.WriteLine();
        }

        // ------------------------------------------------------------------ 5
        public static void PrintMonthToMonthGrowth(List<SaleRecord> records)
        {
            // SKU -> month -> total quantity
            var skuMonthQty = new Dictionary<string, Dictionary<string, int>>();
            var allMonths   = new List<string>();

            foreach (var r in records)
            {
                var m = MonthKey(r.Date);

                if (!skuMonthQty.ContainsKey(r.Sku))
                    skuMonthQty[r.Sku] = new Dictionary<string, int>();

                if (!skuMonthQty[r.Sku].ContainsKey(m))
                    skuMonthQty[r.Sku][m] = 0;

                skuMonthQty[r.Sku][m] += r.Quantity;

                if (!allMonths.Contains(m)) allMonths.Add(m);
            }

            allMonths.Sort();

            var sortedSkus = new List<string>(skuMonthQty.Keys);
            sortedSkus.Sort();

            Console.WriteLine("------------------------------------------");
            Console.WriteLine("5. MONTH-TO-MONTH GROWTH PER ITEM (% change in quantity)");
            Console.WriteLine("------------------------------------------");

            foreach (var sku in sortedSkus)
            {
                Console.WriteLine($"   {sku}");
                string? prevMonth = null;

                foreach (var m in allMonths)
                {
                    int curQty = skuMonthQty[sku].ContainsKey(m) ? skuMonthQty[sku][m] : 0;

                    if (prevMonth == null)
                    {
                        Console.WriteLine($"      {m}: {curQty} units  (first month)");
                    }
                    else
                    {
                        int prevQty = skuMonthQty[sku].ContainsKey(prevMonth) ? skuMonthQty[sku][prevMonth] : 0;

                        if (prevQty == 0)
                        {
                            string label = curQty > 0 ? "new entry this month" : "no sales either month";
                            Console.WriteLine($"      {m}: {curQty} units  (prev: {prevQty} — {label})");
                        }
                        else
                        {
                            double pct  = ((double)(curQty - prevQty) / prevQty) * 100.0;
                            string sign = pct >= 0 ? "+" : "";
                            Console.WriteLine($"      {m}: {curQty} units  (prev: {prevQty} -> {sign}{pct:F1}%)");
                        }
                    }

                    prevMonth = m;
                }
            }
            Console.WriteLine();
        }

        // ------------------------------------------------------------------ 6
        public static void PrintValidationErrors(List<ValidationError> errors)
        {
            Console.WriteLine("------------------------------------------");
            Console.WriteLine("6. DATA INCONSISTENCIES");
            Console.WriteLine("------------------------------------------");

            if (errors.Count == 0)
            {
                Console.WriteLine("   No inconsistencies found.");
            }
            else
            {
                Console.WriteLine($"   {errors.Count} issue(s) detected:\n");
                foreach (var e in errors)
                {
                    Console.WriteLine($"   Line {e.LineNumber}: {e.Reason}");
                    Console.WriteLine($"   Raw : {e.Raw}");
                    Console.WriteLine();
                }
            }
        }

        // ------------------------------------------------------------------ helpers (no LINQ)
        private static int ListSum(List<int> list)
        {
            int s = 0;
            foreach (var v in list) s += v;
            return s;
        }

        private static int ListMin(List<int> list)
        {
            int m = int.MaxValue;
            foreach (var v in list) if (v < m) m = v;
            return m;
        }

        private static int ListMax(List<int> list)
        {
            int m = int.MinValue;
            foreach (var v in list) if (v > m) m = v;
            return m;
        }

        private static double ListAverage(List<int> list)
        {
            if (list.Count == 0) return 0;
            return (double)ListSum(list) / list.Count;
        }
    }

    // -----------------------------------------------------------------------
    // Raw data (embedded — no SQL / Pandas / file IO per assessment instructions)
    // -----------------------------------------------------------------------

    static class RawData
    {
        public const string CsvData =
@"Date,SKU,Unit Price,Quantity,Total Price
2019-01-01,Death by Chocolate,180,5,900
2019-01-01,Cake Fudge,150,1,150
2019-01-01,Cake Fudge,150,1,150
2019-01-01,Cake Fudge,150,3,450
2019-01-01,Death by Chocolate,180,1,180
2019-01-01,Vanilla Double Scoop,80,3,240
2019-01-01,Butterscotch Single Scoop,60,5,300
2019-01-01,Vanilla Single Scoop,50,5,250
2019-01-01,Cake Fudge,150,5,750
2019-01-01,Hot Chocolate Fudge,120,3,360
2019-01-01,Butterscotch Single Scoop,60,5,300
2019-01-01,Chocolate Europa Double Scoop,100,1,100
2019-01-01,Hot Chocolate Fudge,120,2,240
2019-01-01,Caramel Crunch Single Scoop,70,4,280
2019-01-01,Hot Chocolate Fudge,120,2,240
2019-01-01,Hot Chocolate Fudge,120,4,480
2019-01-01,Hot Chocolate Fudge,120,2,240
2019-01-01,Cafe Caramel,160,5,800
2019-01-01,Vanilla Double Scoop,80,4,320
2019-01-01,Butterscotch Single Scoop,60,3,180
2019-02-01,Butterscotch Single Scoop,60,3,180
2019-02-01,Vanilla Single Scoop,50,2,100
2019-02-01,Butterscotch Single Scoop,60,3,180
2019-02-01,Vanilla Double Scoop,80,1,80
2019-02-01,Death by Chocolate,180,2,360
2019-02-01,Cafe Caramel,160,2,320
2019-02-01,Pista Single Scoop,60,3,180
2019-02-01,Hot Chocolate Fudge,120,2,240
2019-02-01,Vanilla Single Scoop,50,3,150
2019-02-01,Vanilla Single Scoop,50,5,250
2019-02-01,Cake Fudge,150,1,150
2019-02-01,Vanilla Single Scoop,50,4,200
2019-02-01,Vanilla Double Scoop,80,3,240
2019-02-01,Cake Fudge,150,1,150
2019-02-01,Vanilla Double Scoop,80,5,400
2019-02-01,Hot Chocolate Fudge,120,5,600
2019-02-01,Vanilla Double Scoop,80,2,160
2019-02-01,Vanilla Double Scoop,80,3,240
2019-02-01,Hot Chocolate Fudge,120,5,600
2019-02-01,Cake Fudge,150,5,750
2019-03-01,Vanilla Single Scoop,50,5,250
2019-03-01,Cake Fudge,150,5,750
2019-03-01,Pista Single Scoop,60,1,60
2019-03-01,Butterscotch Single Scoop,60,2,120
2019-03-01,Vanilla Double Scoop,80,1,80
2019-03-01,Cafe Caramel,160,1,160
2019-03-01,Cake Fudge,150,5,750
2019-03-01,Trilogy,160,5,800
2019-03-01,Butterscotch Single Scoop,60,3,180
2019-03-01,Death by Chocolate,180,2,360
2019-03-01,Butterscotch Single Scoop,60,1,60
2019-03-01,Hot Chocolate Fudge,120,3,360
2019-03-01,Cake Fudge,150,2,300
2019-03-01,Cake Fudge,150,2,300
2019-03-01,Vanilla Single Scoop,50,4,100
2019-03-01,Cafe Caramel,160,0,160
2019-03-01,Cake Fudge,150,5,750
2019-03-01,Cafe Caramel,160,5,800
2019-03-01,Almond Fudge,150,1,150
2019-03-01,Cake Fudge,150,1,150";
    }
}
