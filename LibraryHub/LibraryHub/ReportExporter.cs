using System;
using System.Data;
using ClosedXML.Excel;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace LibraryHub
{
    public static class ReportExporter
    {
        // Экспорт в Excel
        public static void ExportExcel(
            DataTable table,
            string title,
            string parameters,
            string path)
        {
            using var workbook = new XLWorkbook();

            var sheet = workbook.Worksheets.Add("Отчёт");

            int columns = table.Columns.Count;

            sheet.Cell(1, 1).Value = "LibraryHub";
            sheet.Cell(2, 1).Value = title;

            sheet.Cell(3, 1).Value =
                "Дата формирования: " +
                DateTime.Now.ToString("dd.MM.yyyy HH:mm");

            sheet.Cell(4, 1).Value = parameters;

            sheet.Cell(5, 1).Value =
                "Количество записей: " + table.Rows.Count;

            for (int i = 1; i <= 5; i++)
            {
                if (columns > 1)
                    sheet.Range(i, 1, i, columns).Merge();
            }

            sheet.Range(1, 1, 2, columns)
                .Style.Font.Bold = true;

            sheet.Range(1, 1, 2, columns)
                .Style.Font.FontSize = 14;

            int headerRow = 7;

            // Заголовки столбцов
            for (int i = 0; i < columns; i++)
            {
                sheet.Cell(headerRow, i + 1).Value =
                    table.Columns[i].ColumnName;
            }

            var header = sheet.Range(
                headerRow, 1, headerRow, columns);

            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor =
                XLColor.LightGray;

            // Данные отчёта
            for (int r = 0; r < table.Rows.Count; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    var cell = sheet.Cell(
                        headerRow + r + 1, c + 1);

                    object value = table.Rows[r][c];

                    switch (value)
                    {
                        case DateTime date:
                            cell.Value = date;
                            cell.Style.DateFormat.Format =
                                "dd.MM.yyyy";
                            break;

                        case decimal money:
                            cell.Value = (double)money;
                            cell.Style.NumberFormat.Format =
                                "#,##0.00";
                            break;

                        case int number:
                            cell.Value = number;
                            break;

                        case long number:
                            cell.Value = number;
                            break;

                        case double number:
                            cell.Value = number;
                            break;

                        case DBNull:
                            cell.Value = "";
                            break;

                        default:
                            cell.Value =
                                Convert.ToString(value) ?? "";
                            break;
                    }
                }
            }

            var range = sheet.Range(
                headerRow,
                1,
                headerRow + table.Rows.Count,
                columns);

            range.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;

            range.Style.Border.InsideBorder =
                XLBorderStyleValues.Thin;

            sheet.Columns().AdjustToContents(
                headerRow,
                headerRow + table.Rows.Count);

            foreach (var column in sheet.ColumnsUsed())
            {
                column.Width = Math.Max(
                    15, Math.Min(column.Width, 45));
            }

            range.Style.Alignment.WrapText = true;

            sheet.Rows(
                headerRow,
                headerRow + table.Rows.Count)
                .AdjustToContents();

            sheet.SheetView.FreezeRows(headerRow);

            workbook.SaveAs(path);
        }

        // Экспорт в PDF
        public static void ExportPdf(
            DataTable data,
            string title,
            string parameters,
            string path)
        {
            Document document = new Document();

            document.Info.Title = title;
            document.Info.Author = "LibraryHub";

            var normal = document.Styles["Normal"]!;

            normal.Font.Name = "Arial";
            normal.Font.Size = 10;

            Section section = document.AddSection();

            section.PageSetup.PageFormat = PageFormat.A4;
            section.PageSetup.Orientation =
      MigraDoc.DocumentObjectModel.Orientation.Landscape;

            section.PageSetup.TopMargin =
                Unit.FromCentimeter(1.5);

            section.PageSetup.BottomMargin =
                Unit.FromCentimeter(1.5);

            section.PageSetup.LeftMargin =
                Unit.FromCentimeter(1.5);

            section.PageSetup.RightMargin =
                Unit.FromCentimeter(1.5);

            // Название системы
            Paragraph system = section.AddParagraph(
                "LibraryHub");

            system.Format.Font.Size = 18;
            system.Format.Font.Bold = true;

            // Название отчёта
            Paragraph heading = section.AddParagraph(title);

            heading.Format.Font.Size = 14;
            heading.Format.Font.Bold = true;
            heading.Format.SpaceAfter =
                Unit.FromCentimeter(0.4);

            section.AddParagraph(
                "Дата формирования: " +
                DateTime.Now.ToString("dd.MM.yyyy HH:mm"));

            section.AddParagraph(parameters);

            section.AddParagraph(
                "Количество записей: " + data.Rows.Count);

            section.AddParagraph();

            // Таблица
            Table table = section.AddTable();

            table.Borders.Width = 0.5;

            double columnWidth =
                26.7 / data.Columns.Count;

            for (int i = 0; i < data.Columns.Count; i++)
            {
                table.AddColumn(
                    Unit.FromCentimeter(columnWidth));
            }

            // Заголовки
            Row header = table.AddRow();

            header.HeadingFormat = true;
            header.Format.Font.Bold = true;
            header.Shading.Color = Colors.LightGray;

            header.VerticalAlignment =
                VerticalAlignment.Center;

            for (int i = 0; i < data.Columns.Count; i++)
            {
                header.Cells[i].AddParagraph(
                    data.Columns[i].ColumnName);
            }

            // Строки отчёта
            foreach (DataRow item in data.Rows)
            {
                Row row = table.AddRow();

                row.VerticalAlignment =
                    VerticalAlignment.Center;

                for (int i = 0; i < data.Columns.Count; i++)
                {
                    row.Cells[i].AddParagraph(
                        FormatValue(item[i]));
                }
            }

            // Нумерация страниц
            Paragraph footer =
                section.Footers.Primary.AddParagraph();

            footer.Format.Alignment =
                ParagraphAlignment.Right;

            footer.AddText("Страница ");
            footer.AddPageField();
            footer.AddText(" из ");
            footer.AddNumPagesField();

            PdfDocumentRenderer renderer =
                new PdfDocumentRenderer();

            renderer.Document = document;
            renderer.RenderDocument();
            renderer.PdfDocument.Save(path);
        }

        // Форматирование значений для PDF
        private static string FormatValue(object value)
        {
            if (value == DBNull.Value)
                return "";

            if (value is DateTime date)
                return date.ToString("dd.MM.yyyy");

            if (value is decimal money)
                return money.ToString("N2");

            return Convert.ToString(value) ?? "";
        }
    }
}