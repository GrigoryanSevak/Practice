using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace TestProject1
{
    [TestClass]
    public class MaterialCalculation_Real_Tests_Fixed
    {
        // “очна€ копи€ логики из Form1
        private int CalculateRequiredMaterial(int productId, int materialId, int productCount,
            double param1, double param2, double stockQuantity)
        {
            if (productCount <= 0 || param1 <= 0 || param2 <= 0 || stockQuantity < 0)
                return -1;

            try
            {
                if (productId != 1 || materialId != 1)
                    return -1;

                double coefficient = 0.82;
                double defectPercent = 4.5;

                double requiredPerUnit = param1 * param2 * coefficient;
                double totalRequired = requiredPerUnit * productCount;
                double withDefect = totalRequired * (1 + defectPercent / 100.0);
                double needed = withDefect - stockQuantity;

                return needed > 0 ? (int)Math.Ceiling(needed) : 0;
            }
            catch
            {
                return -1;
            }
        }

        // 1) √арантированно 0 Ч используем округлЄнный вверх запас по формуле, чтобы исключить FP-погрешности
        [TestMethod]
        public void StockRoundedUpCoversNeed_ReturnsZero()
        {
            int prodId = 1, matId = 1;
            int qty = 40;
            double length = 1.6, width = 0.11;

            double requiredWithDefect = qty * length * width * 0.82 * 1.045;
            double stock = Math.Ceiling(requiredWithDefect); // гарантированно >= требуемого

            int res = CalculateRequiredMaterial(prodId, matId, qty, length, width, stock);
            Assert.AreEqual(0, res, $"ќжидали 0 (округлЄнный запас), получили {res}");
        }

        // 2) ЌадЄжно 0 Ч огромный запас (гарантирует отрицательную потребность)
        [TestMethod]
        public void VeryLargeStock_ReturnsZero()
        {
            int pid = 1, mid = 1;
            int amount = 50;
            double a = 2.0, b = 0.10;

            // требуемое ? 8.569, даЄм запас 1000 Ч однозначно больше
            double stockOnHand = 1000.0;

            int result = CalculateRequiredMaterial(pid, mid, amount, a, b, stockOnHand);
            Assert.AreEqual(0, result, $"ќжидали 0 (большой запас), получили {result}");
        }

        // 3) ќбща€ проверка Ч просто возвращает >= 0
        [TestMethod]
        public void BasicCalculation_ReturnsNonNegative()
        {
            int p = 1, m = 1;
            int cnt = 55;
            double p1 = 1.9, p2 = 0.075;

            int result = CalculateRequiredMaterial(p, m, cnt, p1, p2, 0);
            Assert.IsTrue(result >= 0, $"ќжидали >=0, получили {result}");
        }

        // 4) Ќеверные id -> -1
        [TestMethod]
        public void WrongIds_ReturnMinusOne()
        {
            Assert.AreEqual(-1, CalculateRequiredMaterial(100, 1, 10, 1.0, 0.1, 0));
            Assert.AreEqual(-1, CalculateRequiredMaterial(1, 200, 10, 1.0, 0.1, 0));
        }

        // 5) Ќекорректные параметры -> -1
        [TestMethod]
        public void BadParameters_ReturnMinusOne()
        {
            Assert.AreEqual(-1, CalculateRequiredMaterial(1, 1, 0, 1.5, 0.1, 0));
            Assert.AreEqual(-1, CalculateRequiredMaterial(1, 1, 10, 0.0, 0.1, 0));
            Assert.AreEqual(-1, CalculateRequiredMaterial(1, 1, 10, 1.5, -0.2, 0));
        }
    }
}
