using CorePay.Application.Common;
using CorePay.Application.Features.Commands.Transactions.MobileApp.common;
using CorePay.Application.Interfaces.Repositories;
using CorePay.Application.Interfaces.Services;
using CorePay.Domain.Entities;
using CorePay.Domain.Exceptions;
using CorePay.Domain.Utilities.Enums;
using CorePay.Domain.Utilities.Errors;
using CorePay.Domain.Utilities.Extentions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Reflection;


namespace CorePay.Application.Features.Commands.Transactions.MobileApp.CardToCard
{
    public class CardTransferCommandHandler : IRequestHandler<CardTransferCommand, Result>
    {
        private readonly IOtpService _otpService;
        private readonly ITransferService _transferService;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IServiceScopeFactory _scopeFactory;

        public CardTransferCommandHandler(IOtpService otpService,
                                          ITransferService transferService,
                                          ICurrentUserService currentUser,
                                          IUnitOfWork unitOfWork,
                                          IServiceScopeFactory scopeFactory)
        {
            _otpService = otpService;
            _transferService = transferService;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _scopeFactory = scopeFactory;
        }
        public async Task<Result> Handle(CardTransferCommand request, CancellationToken cancellationToken)
        {
            Guid userId = _currentUser.GetUserId();

            int attemptCount = 0;

            var strategy = _unitOfWork.CreateExecutionStrategy();

            var accountIds = await strategy.ExecuteAsync(async () =>
            {
                await using var scope = _scopeFactory.CreateAsyncScope();

                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                return await uow.AccountRepository.GetTransferAccountIdsAsync(userId, request.SenderCardId,
                                                                        request.ReceiverCardNumber);
            });

            if (accountIds is null
                ||
                accountIds.SenderAccountId is null
                ||
                accountIds.ReceiverAccountId is null)
                return Result.Failure(AccountError.NotFound);

            if (request.Amount > 100)
            {

                PendingTransferContext transferContext =
                                        new(accountIds.SenderAccountId.Value,
                                            accountIds.ReceiverAccountId.Value,
                                            request.Amount);

                Result result = await _transferService
                                             .HighAmountTransferAsync(userId, request.SessionId,
                                                                         transferContext);

                if (!result.IsSuccess)
                    return result;

                Result checkResult = await _transferService
                                                .CheckTransferContextAsync(userId, request.SessionId,
                                                                            transferContext);

                if (!checkResult.IsSuccess)
                    return checkResult;

            }

            try
            {

                return await strategy.ExecuteAsync(async () =>
                {

                    await using var scope = _scopeFactory.CreateAsyncScope();

                    var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                    IDbContextTransaction transactionDb = await uow
                                           .BeginTransactionAsync(cancellationToken);

                    try
                    {                                          

                        Card? sender = await uow.CardRepository
                                        .FirstOrDefaultAsync(c => c.Id == request.SenderCardId
                                                               && c.Account.AppUserId == userId,
                                                                        [nameof(Card.Account)]);

                        if (sender is null)
                            return Result.Failure(CardError.NotFound);

                        Card? receiver = await uow.CardRepository
                                            .FirstOrDefaultAsync(c => c.CardNumber == request.ReceiverCardNumber,
                                                                 [nameof(Card.Account)]);

                        if (receiver is null)
                            return Result.Failure(CardError.NotFound);

                        if (sender.Id == receiver.Id)
                            return Result.Failure(TransactionError.SelfTransfer);

                        if (sender.AccountId != accountIds.SenderAccountId.Value ||
                            receiver.AccountId != accountIds.ReceiverAccountId.Value)
                        {
                            return Result.Failure(AccountError.NotFound);
                        }

                        if (sender.Account.Status != AccountStatus.Active
                          || receiver.Account.Status != AccountStatus.Active)
                            return Result.Failure(TransactionError.InvalidStatus);

                        if (sender.Status != CardStatus.Active
                          || receiver.Status != CardStatus.Active)
                            return Result.Failure(TransactionError.InvalidStatus);



                        if (sender.Account.Currency != receiver.Account.Currency)
                            return Result.Failure(TransactionError.DifferentCurrencyTransfer);

                        if (sender.Account.Balance < request.Amount)
                            return Result.Failure(TransactionError.NoEnoughBalance);



                        IdempotencyRequest? idempotencyRequest = await uow.IdempotencyRequestRepository
                                                                        .FirstOrDefaultAsync(ir => ir.IdempotencyKey == request.IdempotencyKey);

                        string hash = TransferRequestHasher.Create(sender.Account.Id,
                                                                   receiver.Account.IBAN,
                                                                   request.Amount);

                        if (idempotencyRequest is not null)
                        {
                            if (idempotencyRequest.RequestHash != hash)
                                return Result.Failure(TransactionError.IdempotencyKeyReused);

                            return Result.Success();
                        }


                        sender.Account.DecreaseBalance(request.Amount);
                        receiver.Account.IncreaseBalance(request.Amount);

                        uow.AccountRepository.Update(sender.Account);
                        uow.AccountRepository.Update(receiver.Account);

                        Transaction send = new Transaction(request.Amount,
                                                           TransactionType.Transfer,
                                                           sender.AccountId,
                                                           sender.Id);

                        Transaction receive = new Transaction(request.Amount,
                                                              TransactionType.Transfer,
                                                              receiver.Account.Id,
                                                              receiver.Id);

                        Transfer cardTransfer = new Transfer(sender.AccountId, receiver.AccountId,
                                                             request.Amount,
                                                             sender.Id, receiver.Id);


                        IdempotencyRequest idempotencyReqst = new IdempotencyRequest(userId, request.IdempotencyKey
                                                                                                  , hash);



                        cardTransfer.Transactions.Add(send);
                        cardTransfer.Transactions.Add(receive);

                        send.AsignTransfer(cardTransfer);
                        receive.AsignTransfer(cardTransfer);

                        send.Validate();
                        receive.Validate();

                        uow.TransferRepository.Add(cardTransfer);

                        uow.TransactionRepository.Add(send);
                        uow.TransactionRepository.Add(receive);

                        uow.IdempotencyRequestRepository.Add(idempotencyReqst);

                        await uow.SaveChangeAsync();
                        await transactionDb.CommitAsync(cancellationToken);

                        return Result.Success();
                    }
                    catch
                    {
                        await transactionDb.RollbackAsync(cancellationToken);

                        throw;
                    }
                });
            }

            catch (DbUpdateConcurrencyException ex)
            {
                throw new ConcurrencyException("Account was modified by another operation", ex);
            }
            catch (Exception ex)
            {
                throw new TransactionException("Transfer process was Failed!", ex);
            }

        }
    }
}
