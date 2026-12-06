using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CorePay.Domain.Utilities.Enums
{
    public enum OutboxMessageType
    {
        TransactionCompletedEmail = 1,
        TransactionFailedEmail = 2
    }
}
