namespace CorePay.Application.DTOs.Outbox
{
    public record TransactionFailedEmailPayload(string RecipientEmail,
                                                string ReceiverName,
                                                decimal Amount,
                                                string Currency,
                                                string FailureReason);
    
}
