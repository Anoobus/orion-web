using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Orion.Web.BLL.Reports;

namespace Orion.Web.Reports
{
    public class QuickJobTimeReportExcelExportNew
    {
        public const int EMPLOYEEROWSTART = 6;

        public MemoryStream AsXls(ReportDTO<QuickJobTimeReportDTO> rpt)
        {
            using var workbook = new XLWorkbook("docs/QuickJobTimeReportNew.xlsx", new LoadOptions() { });
            var excelSheet = workbook.Worksheet(1);
            SetHeaderValues(rpt, excelSheet);
            var extraHeaderRows = WriteCostingHeader(rpt.Data, excelSheet);
            WriteEmployeeRows(rpt, excelSheet, EMPLOYEEROWSTART + extraHeaderRows);
            var nextRow = WriteExpenseRows(rpt.Data, excelSheet, 8 + extraHeaderRows + rpt.Data.Employees.Count());
            WriteReportMetadata(rpt, excelSheet, nextRow + 1);
            var ms2 = new MemoryStream();
            workbook.SaveAs(ms2);
            ms2.Position = 0;
            return ms2;
        }

        private const string TimeAndExpense = "Time And Expense Expenditures";
        private const string CurrencyFormat = "$#,##0.00";

        private static int WriteExpenseRows(QuickJobTimeReportDTO report, IXLWorksheet sheet, int row)
        {
            var costing = report.Costing;
            var rows = report.Expenses.Select(x => (Label: x.Key, Amount: (decimal?)x.Value)).ToList();
            if (costing != null)
            {
                var expenseIndex = rows.FindIndex(x => x.Label == TimeAndExpense);
                if (expenseIndex < 0)
                {
                    rows.Insert(0, (TimeAndExpense, 0m));
                    expenseIndex = 0;
                }

                rows.Insert(expenseIndex + 1, ("Labor", costing.Labor));
            }

            if (rows.Count == 0)
                return row + 1;

            sheet.Row(row).InsertRowsBelow(rows.Count + (costing?.Issue == null ? 0 : 1));
            foreach (var item in rows)
            {
                WriteCostRow(sheet, row, item.Label, item.Amount, bold: false);
                row++;
            }

            var total = costing == null ? report.Expenses.Values.Sum() : costing.GrandTotal;
            WriteCostRow(sheet, row, costing == null ? "TOTAL" : "Grand Total", total, bold: true);
            row++;

            if (costing?.Issue != null)
            {
                var note = sheet.Range(row, 1, row, 8).Merge();
                note.FirstCell().Value = costing.Issue;
                note.Style.Alignment.WrapText = true;
                sheet.Row(row).Height = Math.Min(390, 16 * Math.Ceiling(costing.Issue.Length / 80d));
                row++;
            }

            return row;
        }

        private static void WriteCostRow(IXLWorksheet sheet, int row, string label, decimal? amount, bool bold)
        {
            var labelCell = sheet.Range(row, 1, row, 3).Merge();
            labelCell.FirstCell().Value = label;
            labelCell.Style.Font.Bold = bold;
            labelCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

            var valueCell = sheet.Range(row, 4, row, 5).Merge();
            valueCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            valueCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            valueCell.Style.Font.Bold = bold;
            if (amount.HasValue)
            {
                valueCell.FirstCell().Value = amount.Value;
                valueCell.Style.NumberFormat.Format = CurrencyFormat;
            }
            else
            {
                valueCell.FirstCell().Value = "Incomplete";
            }
        }

        private static int WriteCostingHeader(QuickJobTimeReportDTO report, IXLWorksheet sheet)
        {
            var row = 5;
            if (report.ExpensePeriodStart != default &&
                (report.ExpensePeriodStart != report.PeriodStart || report.ExpensePeriodEnd != report.PeriodEnd))
            {
                sheet.Row(row).InsertRowsAbove(1);
                sheet.Cell(row, 1).Value = "Expense weeks";
                sheet.Range(row, 3, row, 8).Merge().FirstCell().Value =
                    $"{report.ExpensePeriodStart:d} thru {report.ExpensePeriodEnd:d}";
                row++;
            }

            if (report.Costing != null)
            {
                sheet.Row(row).InsertRowsAbove(1);
                sheet.Cell(row, 1).Value = "Total Budget";
                sheet.Cell(row, 3).Value = "Contingency";
                sheet.Cell(row, 5).Value = "Multiplier";
                if (report.Costing.TotalBudget.HasValue)
                {
                    sheet.Cell(row, 2).Value = report.Costing.TotalBudget.Value;
                    sheet.Cell(row, 2).Style.NumberFormat.Format = CurrencyFormat;
                }

                if (report.Costing.ContingencyPercent.HasValue)
                {
                    sheet.Cell(row, 4).Value = report.Costing.ContingencyPercent.Value / 100m;
                    sheet.Cell(row, 4).Style.NumberFormat.Format = "0.00##%";
                }

                if (report.Costing.Multiplier.HasValue)
                    sheet.Cell(row, 6).Value = report.Costing.Multiplier.Value;

                row++;
            }

            return row - 5;
        }

        private static void SetHeaderValues(ReportDTO<QuickJobTimeReportDTO> rpt, IXLWorksheet excelSheet)
        {
            excelSheet.Cell(1, 2).Value = rpt.Data.JobCode;
            excelSheet.Cell(1, 4).Value = rpt.Data.JobName;

            excelSheet.Cell(2, 2).Value = rpt.Data.SiteName;
            excelSheet.Cell(2, 5).Value = rpt.Data.ClientName;

            excelSheet.Cell(3, 5).Value = $"{rpt.Data.PeriodStart.ToShortDateString()} thru {rpt.Data.PeriodEnd.ToShortDateString()}";
        }

        private static void WriteReportMetadata(ReportDTO<QuickJobTimeReportDTO> report, IXLWorksheet excelSheet, int row)
        {
            foreach (var item in report.RunSettings)
            {
                excelSheet.Range(row, 1, row, 3).Merge()
                    .AssignValue($"{item.Key}: {item.Value}")
                    .SetAlignHorizontal(XLAlignmentHorizontalValues.Left);
                row++;
            }
        }

        private static void WriteEmployeeRows(ReportDTO<QuickJobTimeReportDTO> report, IXLWorksheet excelSheet, int employeeRowStart)
        {
            var columns = new string[] { "A", "B", "C", "D", "E", "F", "G", "H", "I" };
            var row = employeeRowStart;
            if (report.Data.Employees.Any())
            {
                excelSheet.Row(employeeRowStart + 1).InsertRowsAbove(report.Data.Employees.Count());
            }

            foreach (var employeeRow in report.Data.Employees.OrderBy(x => x.TaskCategory).ThenBy(x => x.TaskName).ThenBy(x => x.EmployeeName))
            {
                SetCellContentWithBorder(excelSheet, row, 1, employeeRow.EmployeeName, alignLeft: true, addLeftBorder: true);
                excelSheet.Cell(row, 2).Style.Border.BottomBorder = XLBorderStyleValues.Thin;

                SetCellContentWithBorder(excelSheet, row, 3, employeeRow.TaskCategory, alignLeft: true);
                SetCellContentWithBorder(excelSheet, row, 4, employeeRow.TaskName, alignLeft: true);
                excelSheet.Cell(row, 5).Style.Border.BottomBorder = XLBorderStyleValues.Thin;

                SetCellContentWithBorder(excelSheet, row, 6, (double)employeeRow.Regular);
                SetCellContentWithBorder(excelSheet, row, 7, (double)employeeRow.Overtime);

                excelSheet.Cell(row, 8).SetFormulaA1($"SUM({columns[5]}{row},{columns[6]}{row})");
                excelSheet.Cell(row, 8).Style.Border.RightBorder = XLBorderStyleValues.Thin;
                excelSheet.Cell(row, 8).Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                row++;
            }

            if (report.Data.Employees.Any())
            {
                excelSheet.Cell(row, 6).SetFormulaA1($"SUM({columns[5]}{employeeRowStart}:{columns[5]}{row - 1})");
                excelSheet.Cell(row, 6).Style.Border.LeftBorder = XLBorderStyleValues.Thin;
                excelSheet.Cell(row, 6).Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                excelSheet.Cell(row, 6).Style.Font.Bold = true;

                excelSheet.Cell(row, 7).SetFormulaA1($"SUM({columns[6]}{employeeRowStart}:{columns[6]}{row - 1})");
                excelSheet.Cell(row, 7).Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                excelSheet.Cell(row, 7).Style.Font.Bold = true;

                excelSheet.Cell(row, 8).SetFormulaA1($"SUM({columns[5]}{row}:{columns[6]}{row})");
                excelSheet.Cell(row, 8).Style.Border.RightBorder = XLBorderStyleValues.Thin;
                excelSheet.Cell(row, 8).Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                excelSheet.Cell(row, 8).Style.Font.Bold = true;
            }
        }

        private static void SetCellContentWithBorder(IXLWorksheet excelSheet, int row, int col, object value, bool alignLeft = false, bool addLeftBorder = false, bool addRigtBorder = false)
        {
            if (addLeftBorder)
                excelSheet.Cell(row, col).Style.Border.LeftBorder = XLBorderStyleValues.Thin;

            if (addRigtBorder)
                excelSheet.Cell(row, col).Style.Border.RightBorder = XLBorderStyleValues.Thin;

            if (alignLeft)
                excelSheet.Cell(row, col).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            excelSheet.Cell(row, col).Style.Border.BottomBorder = XLBorderStyleValues.Thin;

            excelSheet.Cell(row, col).Value = value;
        }
    }
}
