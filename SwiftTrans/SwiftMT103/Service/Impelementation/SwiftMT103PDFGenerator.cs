// Services/SwiftMT103PDFGenerator.cs
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SwiftTrans.SwiftMT103.Model;
using SwiftTrans.SwiftMT103.Service.Interfaces;

namespace SwiftTrans.SwiftMT103.Service.Impelementation;

public sealed class SwiftMT103PDFGenerator : ISwiftMT103PDFGenerator
{
    private readonly ILogger<SwiftMT103PDFGenerator> _logger;
    private readonly ISwiftMt103Parser _parser;

    private static class Colors
    {
        public const string Dark = "#1a1a1a";
        public const string Mid = "#555555";
        public const string Lite = "#999999";
        public const string Background = "#f5f5f3";
        public const string BackgroundBlue = "#e8f1fb";
        public const string Blue = "#185FA5";
        public const string Line = "#dddddd";
        public const string Amber = "#fff8e8";
        public const string AmberText = "#92620a";
        public const string White = "#ffffff";
    }

    public SwiftMT103PDFGenerator(ISwiftMt103Parser parser, ILogger<SwiftMT103PDFGenerator> logger)
    {
        _logger = logger;
        _parser = parser;
    }

    /// <param name="outputDirectory">مجلد الحفظ فقط (بدون اسم ملف)</param>
    /// <param name="swiftMT103">النص الخام لرسالة الـ SWIFT</param>
    /// <returns>المسار الكامل للملف المُولّد</returns>
    public async Task<string> GenerateAsync(string outputDirectory, string swiftMT103)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(swiftMT103);

        SwiftMT103Data data;
        try
        {
            data = _parser.Parse(swiftMT103);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "fail to prosses the SWIFT MT103");
            throw new InvalidOperationException("تعذر تحليل رسالة SWIFT المُدخلة", ex);
        }

        var fileName = BuildSafeFileName(data.TransactionRef, data.RemittanceInfo);
        var fullPath = Path.Combine(outputDirectory, fileName);

        return await Task.Run(() =>
        {
            try
            {
                _logger.LogInformation("generate refrance {Ref} ...", data.TransactionRef);

                Directory.CreateDirectory(outputDirectory);

                Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        ConfigurePage(page);

                        page.Content()
                            .PaddingVertical(10)
                            .Column(column =>
                            {
                                column.Spacing(8);

                                column.Item().Element(c => CreateHeader(c, data));
                                column.Item().Element(c => CreateBadge(c, data));
                                column.Item().Element(c => CreateTitle(c, data));
                                column.Item().Element(c => CreateMetricCards(c, data));
                                column.Item().Element(c => CreateParties(c, data));
                                column.Item().Element(c => CreateRoutingChain(c, data));
                                column.Item().Element(c => CreatePaymentDetails(c, data));
                                column.Item().Element(c => CreateFooter(c, data));
                            });
                    });
                }).GeneratePdf(fullPath);

                _logger.LogInformation("saved in: {Path}", fullPath);
                return fullPath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "generation is faild PDF {Ref}", data.TransactionRef);
                throw new InvalidOperationException("cannt generate the swift", ex);
            }
        });
    }

    private static string BuildSafeFileName(string transactionRef, string remittanceInfo)
    {
        // المرجع أقصر وأكثر ثباتاً من RemittanceInfo كأساس لاسم الملف
        var basis = !string.IsNullOrWhiteSpace(transactionRef)
            ? transactionRef
            : (remittanceInfo?.Split('\n').FirstOrDefault() ?? "Swift");

        var invalidChars = Path.GetInvalidFileNameChars();
        var cleaned = new string(basis
            .Where(c => !invalidChars.Contains(c))
            .ToArray())
            .Trim();

        if (string.IsNullOrWhiteSpace(cleaned))
            cleaned = "Swift";

        if (cleaned.Length > 60)
            cleaned = cleaned[..60];

        return $"{cleaned}_MT103.pdf";
    }

    private void ConfigurePage(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.Margin(20, Unit.Millimetre);
        page.MarginTop(18, Unit.Millimetre);
        page.MarginBottom(18, Unit.Millimetre);
        page.PageColor(Colors.White);

        page.DefaultTextStyle(x => x
            .FontFamily(Fonts.Arial)
            .FontSize(10)
            .FontColor(Colors.Dark));
    }

    private void CreateHeader(IContainer container, SwiftMT103Data data)
    {
        container.Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem()
                    .Text("SWIFT MT103")
                    .FontSize(8)
                    .FontColor(Colors.Blue)
                    .Bold();

                row.RelativeItem()
                    .Text("Single Customer Credit Transfer")
                    .FontSize(8)
                    .FontColor(Colors.Mid)
                    .AlignRight();
            });

            col.Item().LineHorizontal(0.5f);
        });
    }

    private void CreateBadge(IContainer container, SwiftMT103Data data)
    {
        container.Container()
            .Background(Colors.Amber)
            .BorderColor(Colors.Amber)
            .Border(1)
            .Padding(8)
            .PaddingHorizontal(9)
            .Row(row =>
            {
                row.RelativeItem()
                    .Text("MT103  |  FIN Format  |  Block 1-4")
                    .FontSize(7)
                    .FontColor(Colors.AmberText)
                    .Bold();

                row.RelativeItem()
                    .Text($"Sender: {OrDash(data.SenderBIC)}  -->  Receiver: {OrDash(data.ReceiverBIC)}")
                    .FontSize(7)
                    .FontColor(Colors.AmberText)
                    .AlignRight();
            });
    }

    private void CreateTitle(IContainer container, SwiftMT103Data data)
    {
        container.Column(col =>
        {
            col.Item()
                .Text("MT103 - Single Customer Credit Transfer")
                .FontSize(16)
                .Bold();

            col.Item().PaddingTop(3)
                .Text($"Field :20: {OrDash(data.TransactionRef)}  |  Value Date: {FormatDate(data.ValueDate)}  |  Currency: {OrDash(data.Currency)}")
                .FontSize(8)
                .FontColor(Colors.Mid);
        });
    }

    private void CreateMetricCards(IContainer container, SwiftMT103Data data)
    {
        var amountsMatch = data.SettlementAmount == data.InstructedAmount;

        container.Row(row =>
        {
            row.Spacing(4);

            row.RelativeItem().Element(c => MetricCard(c,
                "SETTLEMENT AMOUNT (:32A:)",
                $"{OrDash(data.Currency)} {data.SettlementAmount:N2}",
                $"Value Date: {FormatDate(data.ValueDate)}"));

            row.RelativeItem().Element(c => MetricCard(c,
                "INSTRUCTED AMOUNT (:33B:)",
                $"{OrDash(data.Currency)} {data.InstructedAmount:N2}",
                amountsMatch ? "No currency/amount mismatch" : "⚠ Differs from settlement amount"));

            row.RelativeItem().Element(c => MetricCard(c,
                "CHARGE CODE (:71A:)",
                string.IsNullOrWhiteSpace(data.ChargeCode) ? "-" : data.ChargeCode,
                string.IsNullOrWhiteSpace(data.ChargeDescription) ? "Not specified" : data.ChargeDescription));
        });
    }

    private void MetricCard(IContainer container, string label, string value, string subtext)
    {
        container.Container()
            .Background(Colors.Background)
            .Padding(10)
            .PaddingVertical(8)
            .Column(col =>
            {
                col.Item().Text(label).FontSize(7).FontColor(Colors.Lite);
                col.Item().PaddingTop(4).Text(value).FontSize(11).Bold();
                col.Item().PaddingTop(2).Text(subtext).FontSize(8).FontColor(Colors.Mid);
            });
    }

    private void CreateParties(IContainer container, SwiftMT103Data data)
    {
        container.Column(col =>
        {
            col.Item()
                .Text("PARTIES")
                .FontSize(7)
                .FontColor(Colors.Blue)
                .Bold();

            col.Item().PaddingTop(4).Row(row =>
            {
                row.Spacing(6);

                row.RelativeItem()
                    .Element(c => CreatePartyCard(c, data.OrderingCustomer,
                        "ORDERING CUSTOMER  (:50K:)", "IBAN / Account", "Ordering Institution (:52A:)"));

                row.RelativeItem()
                    .Element(c => CreatePartyCard(c, data.Beneficiary,
                        "BENEFICIARY  (:59A:)", "IBAN / Account", "Account With Institution (:57A:)"));
            });
        });
    }

    private void CreatePartyCard(IContainer container, Party party, string side, string ibanLabel, string agentLabel)
    {
        container.Container()
            .Border(0.5f, Colors.Line)
            .Padding(4)
            .PaddingHorizontal(9)
            .Column(col =>
            {
                col.Item().Text(side).FontSize(7).FontColor(Colors.Lite);

                col.Item().PaddingTop(2)
                    .Text(string.IsNullOrWhiteSpace(party.Name) ? "-" : party.Name)
                    .FontSize(9)
                    .Bold();

                if (!string.IsNullOrWhiteSpace(party.Address))
                {
                    col.Item().Text(party.Address).FontSize(8);
                }

                col.Item().PaddingVertical(4).LineHorizontal(0.4f);

                col.Item().Row(row =>
                {
                    row.RelativeItem(0.38f).Text(ibanLabel).FontSize(7).FontColor(Colors.Lite);
                    row.RelativeItem(0.62f).Text(OrDash(party.IBAN)).FontSize(7).FontColor(Colors.Mid);
                });

                col.Item().Row(row =>
                {
                    row.RelativeItem(0.38f).Text(agentLabel).FontSize(7).FontColor(Colors.Lite);
                    row.RelativeItem(0.62f).Text(OrDash(party.Institution)).FontSize(8);
                });
            });
    }

    private void CreateRoutingChain(IContainer container, SwiftMT103Data data)
    {
        container.Column(col =>
        {
            col.Item().Text("ROUTING CHAIN").FontSize(7).FontColor(Colors.Blue).Bold();

            col.Item().PaddingTop(4).Row(row =>
            {
                row.Spacing(2);

                row.RelativeItem().Element(c => RoutingNode(c, "SENDER (:1:)", data.SenderBIC, Colors.Background, Colors.Mid, Colors.Dark));

                row.ConstantItem(20).Text("  →  ").FontSize(14).FontColor(Colors.Lite).AlignCenter();

                row.RelativeItem().Element(c => RoutingNode(c, "RECEIVER (:2:)", data.ReceiverBIC, Colors.BackgroundBlue, Colors.Blue, Colors.Blue));

                if (!string.IsNullOrWhiteSpace(data.IntermediaryBIC))
                {
                    row.ConstantItem(20).Text("  →  ").FontSize(14).FontColor(Colors.Lite).AlignCenter();

                    row.RelativeItem().Element(c => RoutingNode(c, "INTERMEDIARY (:56A:)", data.IntermediaryBIC, Colors.Background, Colors.Mid, Colors.Dark));
                }
            });
        });
    }

    private void RoutingNode(IContainer container, string label, string bic, string bg, string labelColor, string valueColor)
    {
        container.Container()
            .Background(bg)
            .Border(0.5f, Colors.Line)
            .Padding(8)
            .PaddingHorizontal(6)
            .AlignCenter()
            .AlignMiddle()
            .Column(c =>
            {
                c.Item().Text(label).FontSize(7).FontColor(labelColor);
                c.Item().Text(OrDash(bic)).FontSize(9).FontColor(valueColor).Bold();
            });
    }

    private void CreatePaymentDetails(IContainer container, SwiftMT103Data data)
    {
        container.Column(col =>
        {
            col.Item().Text("PAYMENT DETAILS & FIELD REFERENCE").FontSize(7).FontColor(Colors.Blue).Bold();

            col.Item().PaddingTop(4)
                .Container()
                .Border(0.5f, Colors.Line)
                .Padding(5)
                .PaddingHorizontal(9)
                .Column(c =>
                {
                    c.Item().Text(":70: REMITTANCE INFORMATION").FontSize(7).FontColor(Colors.Lite);

                    c.Item().PaddingTop(2)
                        .Container()
                        .Background(Colors.BackgroundBlue)
                        .Padding(4)
                        .Text(string.IsNullOrWhiteSpace(data.RemittanceInfo) ? "-" : data.RemittanceInfo)
                        .FontSize(9)
                        .Bold();
                });

            col.Item().PaddingTop(8).Row(row =>
            {
                row.Spacing(6);
                row.RelativeItem().Element(c => CreateKeyValueTable(c, GetIDRows(data)));
                row.RelativeItem().Element(c => CreateKeyValueTable(c, GetBlockRows(data)));
            });
        });
    }

    private void CreateKeyValueTable(IContainer container, IEnumerable<(string Key, string Value)> rows)
    {
        container.Container()
            .Border(0.5f, Colors.Line)
            .Column(col =>
            {
                var rowList = rows.ToList();

                for (int i = 0; i < rowList.Count; i++)
                {
                    var (key, value) = rowList[i];
                    bool isLast = i == rowList.Count - 1;

                    col.Item().Row(row =>
                    {
                        row.RelativeItem(0.42f)
                            .Container()
                            .BorderBottom(isLast ? 0f : 0.3f)
                            .BorderColor(Colors.Line)
                            .Padding(4)
                            .PaddingHorizontal(9)
                            .Text(key)
                            .FontSize(7)
                            .FontColor(Colors.Lite);

                        row.RelativeItem(0.58f)
                            .Container()
                            .BorderBottom(isLast ? 0f : 0.3f)
                            .BorderColor(Colors.Line)
                            .Padding(4)
                            .PaddingHorizontal(9)
                            .Text(OrDash(value))
                            .FontSize(8);
                    });
                }
            });
    }

    private void CreateFooter(IContainer container, SwiftMT103Data data)
    {
        container.Column(col =>
        {
            col.Item().PaddingTop(16).LineHorizontal(0.5f);

            col.Item().PaddingTop(4).Row(row =>
            {
                row.RelativeItem(0.65f)
                    .Text($"Generated from SWIFT MT103 FIN Message  |  Sender: {OrDash(data.SenderBIC)}")
                    .FontSize(7)
                    .FontColor(Colors.Lite);

                row.RelativeItem(0.35f)
                    .Text($"Ref: {OrDash(data.TransactionRef)}  |  {FormatDate(data.ValueDate)}")
                    .FontSize(7)
                    .FontColor(Colors.Lite)
                    .AlignRight();
            });
        });
    }

    private IEnumerable<(string Key, string Value)> GetIDRows(SwiftMT103Data data)
    {
        yield return (":20: Transaction Ref", data.TransactionRef);
        yield return (":32A: Value/Ccy/Amt", $"{FormatDate(data.ValueDate)} {data.Currency} {data.SettlementAmount:N2}");
        yield return (":33B: Instructed Amt", $"{data.Currency} {data.InstructedAmount:N2}");
        yield return (":71A: Charge Code", string.IsNullOrWhiteSpace(data.ChargeCode)
            ? "-"
            : $"{data.ChargeCode} ({data.ChargeDescription})");
    }

    private IEnumerable<(string Key, string Value)> GetBlockRows(SwiftMT103Data data)
    {
        yield return ("Block 1 - Sender BIC", OrDash(data.SenderBIC));
        yield return ("Block 2 - Receiver BIC", OrDash(data.ReceiverBIC));
        yield return (":52A: Ordering Institution", OrDash(data.OrderingCustomer?.Institution));
        yield return (":56A: Intermediary", OrDash(data.IntermediaryBIC));
        yield return ("Network Service", "FIN / MT103");
    }

    private static string OrDash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value;

    private static string FormatDate(DateTime date) =>
        date == DateTime.MinValue ? "-" : date.ToString("yyyy-MM-dd");
}