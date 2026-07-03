

namespace SwiftTrans.SwiftMT103.Model
{
    public class SwiftMT103Data
    {
        public string TransactionRef { get; init; } = string.Empty;
        public DateTime ValueDate { get; init; }
        public string Currency { get; init; } = string.Empty;
        public decimal SettlementAmount { get; init; }
        public decimal InstructedAmount { get; init; }
        public string ChargeCode { get; init; } = string.Empty;
        public string ChargeDescription { get; init; } = string.Empty;

        public Party OrderingCustomer { get; init; } = new();

        public Party Beneficiary { get; init; } = new();
       
        public string RemittanceInfo { get; init; } = string.Empty;
        public string SenderBIC { get; init; }  = string.Empty;
        public string ReceiverBIC { get; init; } = string.Empty;
        public string IntermediaryBIC { get; init; } = string.Empty;
        public string SenderCharges { get;  set; } = string.Empty;
        public string ReceiverCharges { get;  set; } = string.Empty;
        public string CorrespondentBIC { get;  set; } = string.Empty;
        public string AccountWithInstitutionBIC { get;  set; } = string.Empty;
    }

    public class Party
    {
        public string Name { get; init; } = string.Empty;
        public string Address { get; init; } = string.Empty;
        public string IBAN { get; init; } = string.Empty;
        public string Institution { get; set; } = string.Empty;
        public bool IsIntermediary { get; init; }
    }
}
