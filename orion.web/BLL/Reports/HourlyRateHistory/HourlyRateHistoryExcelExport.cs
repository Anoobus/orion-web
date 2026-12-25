using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;

namespace Orion.Web.Reports
{
    public record HourlyRateHistoryRow(string EmployeeName, decimal?[] Rates);

    public static class HourlyRateHistoryExcelExport
    {
        public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        public static MemoryStream AsXls(int startYear, int endYear, IReadOnlyList<HourlyRateHistoryRow> rows)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Rate History");
            var years = Enumerable.Range(startYear, endYear - startYear + 1).ToArray();
            var lastColumn = 1 + (years.Length * 2);

            sheet.Range(1, 1, 2, 1).Merge();
            WriteHeader(sheet.Cell(1, 1), "Employee");

            for (var i = 0; i < years.Length; i++)
            {
                var column = 2 + (i * 2);
                sheet.Range(1, column, 1, column + 1).Merge();
                var yearCell = sheet.Cell(1, column);
                yearCell.Value = years[i];
                yearCell.Style.Font.Bold = true;
                yearCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                yearCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                WriteHeader(sheet.Cell(2, column), "Normal");
                WriteHeader(sheet.Cell(2, column + 1), "SOM ISID");
            }

            for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                var excelRow = rowIndex + 3;
                sheet.Cell(excelRow, 1).Value = rows[rowIndex].EmployeeName;
                sheet.Cell(excelRow, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                for (var rateIndex = 0; rateIndex < rows[rowIndex].Rates.Length; rateIndex++)
                {
                    var rate = rows[rowIndex].Rates[rateIndex];
                    if (!rate.HasValue)
                        continue;

                    var cell = sheet.Cell(excelRow, rateIndex + 2);
                    cell.Value = rate.Value;
                    cell.Style.NumberFormat.Format = "$#,##0.00##";
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                }
            }

            var used = sheet.Range(1, 1, System.Math.Max(2, rows.Count + 2), lastColumn);
            used.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            used.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            used.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.SheetView.FreezeRows(2);
            sheet.SheetView.FreezeColumns(1);
            sheet.Column(1).Width = 28;
            for (var column = 2; column <= lastColumn; column++)
                sheet.Column(column).Width = 12;

            sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            sheet.PageSetup.FitToPages(1, 0);
            sheet.PageSetup.PaperSize = XLPaperSize.LetterPaper;

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        private static void WriteHeader(IXLCell cell, string value)
        {
            cell.Value = value;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
    }
}
