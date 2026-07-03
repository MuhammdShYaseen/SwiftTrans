using SwiftTrans.SwiftMT103.Model;
using SwiftTrans.SwiftMT103.Service.Interfaces;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SwiftTrans.SwiftMT103.Service.Impelementation
{
    public class SwiftMt103Parser : ISwiftMt103Parser
    {
        public SwiftMT103Data Parse(string swift)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(swift);

            var fields = ParseFields(swift);

            // 50K, 50A أو 50F — أياً كان الموجود
            var orderingRaw = fields.GetValueOrDefault("50K")
                 ?? fields.GetValueOrDefault("50A")
                 ?? fields.GetValueOrDefault("50F");
            var ordering = ParseParty(orderingRaw);
            ordering.Institution = fields.GetValueOrDefault("52A") ?? fields.GetValueOrDefault("52D") ?? "";

            var beneficiaryRaw = fields.GetValueOrDefault("59A")
                               ?? fields.GetValueOrDefault("59F")
                               ?? fields.GetValueOrDefault("59");
            var beneficiary = ParseParty(beneficiaryRaw);
            beneficiary.Institution = fields.GetValueOrDefault("57A") ?? fields.GetValueOrDefault("57D") ?? "";


            if (!TryParse32A(fields.GetValueOrDefault("32A"),
                    out var valueDate, out var currency, out var settlementAmount, out var error32A))
            {
                throw new FormatException($"fild cannt be loaded 32A: {error32A}");
            }

            decimal instructedAmount = settlementAmount;
            if (TryParseAmount(fields.GetValueOrDefault("33B"), out var amount))
            {
                instructedAmount = amount;
            }

            return new SwiftMT103Data
            {
                TransactionRef = fields.GetValueOrDefault("20") ?? "",
                ValueDate = valueDate,
                Currency = currency,
                SettlementAmount = settlementAmount,
                InstructedAmount = instructedAmount,
                ChargeCode = fields.GetValueOrDefault("71A") ?? "",
                ChargeDescription = GetChargeDescription(fields.GetValueOrDefault("71A")),
                SenderCharges = fields.GetValueOrDefault("71F") ?? "",
                ReceiverCharges = fields.GetValueOrDefault("71G") ?? "",
                OrderingCustomer = ordering,
                Beneficiary = beneficiary,
                RemittanceInfo = fields.GetValueOrDefault("70") ?? "",

                SenderBIC = ParseBlock1(swift),
                ReceiverBIC = ParseBlock2(swift),
                IntermediaryBIC = fields.GetValueOrDefault("56A") ?? "",
                CorrespondentBIC = fields.GetValueOrDefault("54A") ?? "",
                AccountWithInstitutionBIC = fields.GetValueOrDefault("57A") ?? ""
            };
        }

        private static Dictionary<string, string> ParseFields(string text)
        {
            var dict = new Dictionary<string, string>();

            // تطبيع نهايات الأسطر: بعض الأنظمة/عمليات اللصق بتنتج \r فقط بدل \r\n أو \n
            var normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");

            // نلتقط أي محتوى حتى بداية تاج جديد (سواء بعد newline أو مسافة، لأن بعض
            // المصادر بتفقد فواصل الأسطر الحقيقية عند اللصق) أو نهاية البلوك -}
            // IgnoreCase عشان لو التاج اتكتب بحروف صغيرة زي "32a" بدل "32A"
            var matches = Regex.Matches(
                normalized,
                @":(?<tag>\d{2}[A-Za-z]?):(?<value>.*?)(?=[\n ]:\d{2}[A-Za-z]?:|-\}|\z)",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                var tag = match.Groups["tag"].Value.ToUpperInvariant();
                var value = match.Groups["value"].Value.Trim();

                // لو التاج مكرر (نادر لكن وارد)، بناخد أول قيمة ونتجاهل التكرار بدل الكراش
                dict.TryAdd(tag, value);
            }

            return dict;
        }

        private static Party ParseParty(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return new Party();

            var normalized = value.Replace("\r\n", "\n").Replace("\r", "\n").Trim();

            string iban = "";

            // نلقط IBAN كـ Token مستقل (مش السطر كله)، عشان نتحمل الحالة اللي فيها
            // مفيش فواصل أسطر حقيقية بين الحساب والاسم والعنوان (كل حاجة اتلزقت في سطر واحد)
            var ibanMatch = Regex.Match(
                normalized,
                @"^/?(?<iban>[A-Z]{2}\d{2}[A-Z0-9]{10,30})(?=\s|$)");

            if (ibanMatch.Success)
            {
                iban = ibanMatch.Groups["iban"].Value;
                normalized = normalized[ibanMatch.Length..].TrimStart('\n', ' ', '/');
            }

            var lines = normalized
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(i => i.Trim())
                .Where(i => i.Length > 0)
                .ToList();

            var name = lines.FirstOrDefault() ?? "";
            var address = string.Join(Environment.NewLine, lines.Skip(1));

            return new Party
            {
                Name = name,
                Address = address,
                IBAN = iban
            };
        }

        private static bool TryParse32A(
            string? value,
            out DateTime date,
            out string currency,
            out decimal amount,
            out string? error)
        {
            date = DateTime.MinValue;
            currency = "";
            amount = 0;
            error = null;

            if (string.IsNullOrWhiteSpace(value))
            {
                error = "fild is not exest";
                return false;
            }

            if (value.Length < 10)
            {
                error = $"unexaptabl lenth ({value.Length} char)";
                return false;
            }

            var datePart = value[..6];
            currency = value.Substring(6, 3);

            if (!decimal.TryParse(
                    value[9..].Replace(",", "."),
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out amount))
            {
                error = "cannt load the amount";
                return false;
            }

            if (!DateTime.TryParseExact(
                    datePart,
                    "yyMMdd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out date))
            {
                error = "cannt load the date";
                return false;
            }

            return true;
        }

        private static bool TryParseAmount(string? value, out decimal amount)
        {
            return decimal.TryParse(
                value?.Replace(",", "."),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out amount);
        }

        private static string ParseBlock1(string text)
        {
            var m = Regex.Match(text, @"\{1:F01([A-Z0-9]{12})");
            return m.Success ? m.Groups[1].Value : "";
        }

        private static string ParseBlock2(string text)
        {
            var m = Regex.Match(text, @"\{2:[IO]103([A-Z0-9]{12})");
            return m.Success ? m.Groups[1].Value : "";
        }

        private static string GetChargeDescription(string? code)
        {
            return code switch
            {
                "SHA" => "Shared - each party pays own fees",
                "OUR" => "Sender pays all charges",
                "BEN" => "Beneficiary pays all charges",
                _ => ""
            };
        }
    }
}