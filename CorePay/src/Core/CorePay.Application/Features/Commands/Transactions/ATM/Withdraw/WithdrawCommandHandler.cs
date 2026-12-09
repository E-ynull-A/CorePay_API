using CorePay.Application.Common;
using CorePay.Application.DTOs.Outbox;
using CorePay.Application.Interfaces.Repositories;
using CorePay.Application.Interfaces.Services;
using CorePay.Domain.Entities;
using CorePay.Domain.Exceptions;
using CorePay.Domain.Utilities.Enums;
using CorePay.Domain.Utilities.Errors;
using CorePay.Domain.Utilities.Errors.Common;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CorePay.Application.Features.Commands.Transactions.ATM.Withdraw
{
    public class WithdrawCommandHandler : IRequestHandler<WithdrawCommand, Result>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IRedisCasheService _casheService;

        public WithdrawCommandHandler(IUnitOfWork unitOfWork,
                                      IRedisCasheService casheService)
                                     
        {
            _unitOfWork = unitOfWork;
            _casheService = casheService;
        }
        public async Task<Result> Handle(WithdrawCommand request, CancellationToken cancellationToken)
        {

            var strategy = _unitOfWork.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(0,async (dbContext, _, ct) =>
            {

                Guid cardId = await _casheService.GetAsync<Guid>
                                        ($"atm-sessionId:{request.SessionId}");

                if (cardId == default)
                    return Result.Failure(new Error("ATM.ExpiredSessionId",
                                                    "ATM Session was Expired!",
                                                    ErrorType.Unauthorized));

                Account? account = await _unitOfWork.AccountRepository
                                                .FirstOrDefaultAsync(a => a.Cards
                                                                .Any(c => c.Id == cardId));

                if (account is null)
                    return Result.Failure(AccountError.NotFound);

                string? email = await _unitOfWork.AccountRepository.GetPropertyAsync(a => a.Id == account.Id,
                                                                                     a => a.AppUser.Email);

                if (string.IsNullOrEmpty(email))
                    return Result.Failure(AuthError.NotFound);

                string? name = await _unitOfWork.AccountRepository.GetPropertyAsync(a => a.Id == account.Id,
                                                                                    a => a.AppUser.Name);

                if (string.IsNullOrEmpty(name))
                    return Result.Failure(AuthError.NotFound);

                if (account.Balance < request.Amount)
                {
                    var failurePayload = new TransactionFailedEmailPayload
                                                            (email, name, request.Amount
                                                             ,account.Currency.ToString()
                                                             ,TransactionError.NoEnoughBalance.Desctription);


                    string failureJsonPyload = JsonSerializer.Serialize(failurePayload);

                    Outbox outbox = new Outbox(OutboxMessageType.TransactionFailedEmail
                                                    , failureJsonPyload);

                    _unitOfWork.OutboxRepository.Add(outbox);
                    await _unitOfWork.SaveChangeAsync(cancellationToken);

                    return Result.Failure(TransactionError.NoEnoughBalance);
                }

                using var transactionDb = await _unitOfWork.BeginTransactionAsync(ct);

                try
                {
                    account.DecreaseBalance(request.Amount);
                    _unitOfWork.AccountRepository.Update(account);

                    Transaction withdraw = new Transaction(request.Amount,
                                                           TransactionType.Withdraw,
                                                           account.Id,
                                                           cardId);

                    withdraw.Validate();

                    TransactionCompletedEmailPayload payload = new(email, name, request.Amount,
                                                                   account.Currency.ToString());

                    string payloadJson = JsonSerializer.Serialize(payload);

                    Outbox wtdrwOutbox = new Outbox(OutboxMessageType.TransactionCompletedEmail,
                                                                payloadJson);

                    _unitOfWork.TransactionRepository.Add(withdraw);
                    _unitOfWork.OutboxRepository.Add(wtdrwOutbox);

                    await _unitOfWork.SaveChangeAsync();

                    await transactionDb.CommitAsync(ct);
                    return Result.Success();
                }
                catch (Exception ex)
                {
                    await transactionDb.RollbackAsync(ct);

                    throw new TransactionException("Unexpexted error was occured!", ex);
                }

            },
            null,
            cancellationToken);


        }

    }
}
