using CorePay.Domain.Utilities.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CorePay.Application.DTOs.Outbox
{
    public record TransactionCompletedEmailPayload(
        string RecipientEmail,
        string ReceiverName,
        decimal Amount,
        string Currency);

}
