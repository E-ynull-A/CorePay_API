using CorePay.Application.Features.Commands.Transactions.MobileApp.common;
using CorePay.Application.Interfaces.Repositories;
using CorePay.Domain.Entities;
using CorePay.Persistance.Data_Access_Layer;
using CorePay.Persistance.Implementations.Repositories.Common;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CorePay.Persistance.Implementations.Repositories
{
    public class AccountRepository : Repository<Account>, IAccountRepository
    {
        private readonly AppDbContext _context;

        public AccountRepository(AppDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task<TransferAccountIds?> GetTransferAccountIdsAsync(Guid appUserId,
                                                             Guid senderCardId,
                                                             string recieverCardNumber) =>

            await _context.Accounts.Where(a => a.AppUserId == appUserId && a.Cards.Any(c => c.Id == senderCardId))
                                  .Select(a => new TransferAccountIds(a.Id,
                                _context.Accounts.Where(a => a.Cards.Any(c => c.CardNumber == recieverCardNumber))
                                  .Select(a => a.Id).FirstOrDefault()))
                                  .FirstOrDefaultAsync();


        public async Task LockForDeadlockTestAsync(Guid accountId,
                                                   CancellationToken cancellationToken)
        {
            await _context.Accounts
                .FromSqlInterpolated(
                    $"SELECT * FROM dbo.Accounts WITH (XLOCK, ROWLOCK) WHERE Id = {accountId}")
                .AsNoTracking()
                .SingleAsync(cancellationToken);
        }



    }
}
