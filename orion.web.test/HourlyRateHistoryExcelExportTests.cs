using System.IO;
using ClosedXML.Excel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Orion.Web.Reports;

namespace Orion.Web.test
{
    [TestClass]
    public class HourlyRateHistoryExcelExportTests
    {
        [TestMethod]
        public void HistoryWorkbookMatchesTheYearAndScheduleGrid()
        {
            using var stream = HourlyRateHistoryExcelExport.AsXls(2025, 2026, new[]
            {
                new HourlyRateHistoryRow("John Smith", new decimal?[] { 50m, 60m, 52.5m, null }),
                new HourlyRateHistoryRow("Smithy Johnson", new decimal?[] { 40m, null, 41m, 51m })
            });

            using var workbook = new XLWorkbook(stream);
            var sheet = workbook.Worksheet("Rate History");

            Assert.AreEqual("Employee", sheet.Cell(1, 1).GetString());
            Assert.AreEqual(2025, sheet.Cell(1, 2).GetValue<int>());
            Assert.AreEqual(2026, sheet.Cell(1, 4).GetValue<int>());
            Assert.AreEqual("Normal", sheet.Cell(2, 2).GetString());
            Assert.AreEqual("SOM ISID", sheet.Cell(2, 3).GetString());
            Assert.AreEqual("Normal", sheet.Cell(2, 4).GetString());
            Assert.AreEqual("SOM ISID", sheet.Cell(2, 5).GetString());
            Assert.AreEqual("John Smith", sheet.Cell(3, 1).GetString());
            Assert.AreEqual(50m, sheet.Cell(3, 2).GetValue<decimal>());
            Assert.AreEqual(60m, sheet.Cell(3, 3).GetValue<decimal>());
            Assert.AreEqual(52.5m, sheet.Cell(3, 4).GetValue<decimal>());
            Assert.IsTrue(sheet.Cell(3, 5).IsEmpty());
            Assert.AreEqual("Smithy Johnson", sheet.Cell(4, 1).GetString());
            Assert.AreEqual(51m, sheet.Cell(4, 5).GetValue<decimal>());
            Assert.IsTrue(sheet.Range(1, 1, 2, 1).IsMerged());
            Assert.IsTrue(sheet.Range(1, 2, 1, 3).IsMerged());
            Assert.IsTrue(sheet.Range(1, 4, 1, 5).IsMerged());
        }
    }
}
