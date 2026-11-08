using CorePay.Application.Features.Commands.Transactions.MobileApp.common;
using CorePay.Application.Interfaces.Repositories.Common;
using CorePay.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CorePay.Application.Interfaces.Repositories
{
    public interface IAccountRepository:IRepository<Account>
    {
        Task<TransferAccountIds?> GetTransferAccountIdsAsync(Guid appUserId,
                                                             Guid senderCardId,
                                                             string recieverCardNumber);

        Task LockForDeadlockTestAsync(Guid accountId,
                                      CancellationToken cancellationToken);
    }
}
