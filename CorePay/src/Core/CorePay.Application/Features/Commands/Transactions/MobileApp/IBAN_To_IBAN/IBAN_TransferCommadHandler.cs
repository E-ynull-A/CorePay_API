using AutoMapper.Configuration.Annotations;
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

namespace CorePay.Application.Features.Commands.Transactions.MobileApp.IBAN
{
    public class IBAN_TransferCommadHandler : IRequestHandler<IBAN_TransferCommand, Result>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly ITransferService _transferService;
        private readonly IServiceScopeFactory _scopeFactory;

        public IBAN_TransferCommadHandler(IUnitOfWork unitOfWork,
                                          ICurrentUserService currentUser,
                                          ITransferService transferService,
                                          IServiceScopeFactory scopeFactory)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _transferService = transferService;
            _scopeFactory = scopeFactory;
        }
        public async Task<Result> Handle(IBAN_TransferCommand request, CancellationToken cancellationToken)
        {
            Guid userId = _currentUser.GetUserId();

            var strategy = _unitOfWork.CreateExecutionStrategy();

            if (request.Amount > 100)
            {
                (bool isSenderExist, Guid? recieverId) transferDatas = await strategy.ExecuteAsync(async () =>
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                    return (await uow.AccountRepository.AnyAsync(a => a.Id == request.SenderAccountId
                                                                && a.AppUserId == userId),
                           await uow.AccountRepository.GetPropertyAsync(a => a.IBAN == request.RecieverAccountIBAN, a => a.Id));
                });

                if (!transferDatas.isSenderExist || transferDatas.recieverId is null)
                    return Result.Failure(AccountError.NotFound);

                PendingTransferContext transferContext =
                               new PendingTransferContext(request.SenderAccountId,
                                                          transferDatas.recieverId.Value,
                                                          request.Amount);


                string sessionId = request.SessionId is null ?
                                   string.Empty : request.SessionId;

                Result result = await _transferService
                                        .HighAmountTransferAsync(userId, sessionId, transferContext);

                if (!result.IsSuccess)
                    return result;

                Result checkResult = await _transferService
                                                 .CheckTransferContextAsync(userId, sessionId, transferContext);

                if (!checkResult.IsSuccess)
                    return checkResult;

            }

            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    var scope = _scopeFactory.CreateAsyncScope();

                    IUnitOfWork unitOfWrk = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                    IDbContextTransaction dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

                    Account? sender = await unitOfWrk.AccountRepository
                                                        .FirstOrDefaultAsync(a => a.Id == request.SenderAccountId
                                                                               && a.AppUserId == userId);
                    if (sender is null)
                        return Result.Failure(AccountError.NotFound);

                    if (sender.Status != AccountStatus.Active)
                        return Result.Failure(TransactionError.InvalidStatus);

                    if (sender.Balance < request.Amount)
                        return Result.Failure(TransactionError.NoEnoughBalance);

                    Account? receiver = await unitOfWrk.AccountRepository
                                                             .FirstOrDefaultAsync(a => a.IBAN == request.RecieverAccountIBAN);

                    if (receiver is null)
                        return Result.Failure(AccountError.NotFound);

                    if (sender.Id == receiver.Id)
                        return Result.Failure(TransactionError.SelfTransfer);

                    if (sender.Currency != receiver.Currency)
                        return Result.Failure(TransactionError.DifferentCurrencyTransfer);

                    if (receiver.Status != AccountStatus.Active)
                        return Result.Failure(TransactionError.InvalidStatus);


                    IdempotencyRequest? idempotencyRqst = await unitOfWrk
                                                                  .IdempotencyRequestRepository
                                                                              .FirstOrDefaultAsync(ir => ir.UserId == userId
                                                                                                      && ir.IdempotencyKey == request.IdempotencyKey);

                    string newHash = TransferRequestHasher.Create(sender.Id,
                                                                  receiver.IBAN,
                                                                  request.Amount);

                    if (idempotencyRqst is not null)
                    {
                        if (idempotencyRqst.RequestHash != newHash)
                            return Result.Failure(TransactionError.IdempotencyKeyReused);

                        return Result.Success();
                    }

                    sender.DecreaseBalance(request.Amount);
                    receiver.IncreaseBalance(request.Amount);

                    unitOfWrk.AccountRepository.Update(receiver);
                    unitOfWrk.AccountRepository.Update(sender);


                    try
                    {

                        Transaction senderTransaction = new Transaction(-request.Amount,
                                                                    TransactionType.Transfer,
                                                                    sender.Id);

                        Transaction receiverTransaction = new Transaction(request.Amount,
                                                                          TransactionType.Transfer,
                                                                          receiver.Id);

                        Transfer transfer = new Transfer(sender.Id,
                                                         receiver.Id,
                                                         request.Amount);

                        transfer.Transactions.Add(senderTransaction);
                        transfer.Transactions.Add(receiverTransaction);

                        senderTransaction.AsignTransfer(transfer);
                        receiverTransaction.AsignTransfer(transfer);

                        senderTransaction.Validate();
                        receiverTransaction.Validate();

                        IdempotencyRequest idempotencyRequest = new IdempotencyRequest(userId,
                                                                                       request.IdempotencyKey,
                                                                                       newHash);

                        unitOfWrk.TransactionRepository.Add(senderTransaction);
                        unitOfWrk.TransactionRepository.Add(receiverTransaction);

                        unitOfWrk.TransferRepository.Add(transfer);

                        unitOfWrk.IdempotencyRequestRepository.Add(idempotencyRequest);

                        await unitOfWrk.SaveChangeAsync(cancellationToken);
                        await dbTransaction.CommitAsync(cancellationToken);

                        return Result.Success();
                    }
                    catch
                    {
                        await dbTransaction.RollbackAsync(cancellationToken);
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
//OTP SİLİNMƏSİNƏ NAZARAT TƏLƏB OLUNUR!!!
//VALIDATE DIGƏR ƏMƏLİYYATLARDA TƏNZİMLƏ!!!