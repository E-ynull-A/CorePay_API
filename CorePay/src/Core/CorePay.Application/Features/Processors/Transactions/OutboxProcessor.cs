using CorePay.Application.DTOs.Outbox;
using CorePay.Application.Interfaces.Processors;
using CorePay.Application.Interfaces.Repositories;
using CorePay.Application.Interfaces.Services;
using CorePay.Domain.Entities;
using CorePay.Domain.Utilities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace CorePay.Application.Features.Processors.Transactions
{


    public class OutboxProcessor : IOutboxProcessor
    {
        private readonly IOutboxRepository _outboxRepository;
        private readonly IEmailService _emailService;
        private readonly ILogger<OutboxProcessor> _logger;
        private readonly IEmailExceptionClassifier _classifier;
        private const int MAX_ATTEMPT = 5;

        public OutboxProcessor(IOutboxRepository outboxRepository,
                               IEmailService emailService,
                                ILogger<OutboxProcessor> logger,
                               IEmailExceptionClassifier classifier)
        {
            _outboxRepository = outboxRepository;
            _emailService = emailService;
            _logger = logger;
            _classifier = classifier;
        }
        public async Task ProcessAsync(CancellationToken cancellationToken)
        {
            ICollection<Outbox> outboxes = await _outboxRepository.GetAll(o => o.Status == OutboxStatus.Pending
                                                                           && (o.NextAttemptAt == null ||
                                                                               o.NextAttemptAt < DateTimeOffset.UtcNow))
                                                                  .Take(50).ToListAsync();



            _logger.LogInformation("Outbox batch processing started. MessageCount: {MessageCount}",
                                    outboxes.Count);

            foreach (Outbox outbox in outboxes)
            {

                outbox.ChangeStatus(OutboxStatus.Processing);
                await _outboxRepository.SaveChangesAsync();

                TransactionCompletedEmailPayload? successPayload = default;
                TransactionFailedEmailPayload? failedPayload = default;

                if (outbox.Type is OutboxMessageType.TransactionCompletedEmail)
                    successPayload = JsonSerializer.Deserialize
                                         <TransactionCompletedEmailPayload>(
                                            outbox.Payload);

                else
                    failedPayload = JsonSerializer.Deserialize
                                        <TransactionFailedEmailPayload>(
                                            outbox.Payload);

                if (successPayload == null && failedPayload == null)
                    throw new JsonException("Payload is null");

                try
                {
                    string subject = outbox.Type switch
                    {
                        OutboxMessageType.TransactionCompletedEmail => "CorePay | Your transfer has been completed successfully",
                        OutboxMessageType.TransactionFailedEmail => "CorePay | Your transfer could not be completed"
                    };

                    string body = outbox.Type switch
                    {
                        OutboxMessageType.TransactionCompletedEmail => $"""
                             <!DOCTYPE html>
                             <html>
                             <body>
                                 <h2>Transfer Completed Successfully</h2>

                                 <p>Hello {successPayload.ReceiverName},</p>

                                 <p>
                                     Good news! Your money transfer
                                     has been completed successfully.
                                 </p>

                                 <h3>Transaction Details</h3>

                                 <table>
                                     <tr>
                                         <td>Amount: </td>
                                         <td>{successPayload.Amount:N2} {successPayload.Currency}</td>
                                     </tr>              
                                     <tr>
                                         <td>Status:</td>
                                         <td>Completed</td>
                                     </tr>
                                 </table>

                                 <p>Thank you for choosing <strong>CorePay</strong>.</p>

                                 <p>Best regards,<br/>
                                 <strong>CorePay Team</strong></p>
                             </body>
                             </html>
                             """,
                        OutboxMessageType.TransactionFailedEmail => $"""
                                                
                        <!DOCTYPE html>
                        <html lang="en">
                        <head>
                            <meta charset="UTF-8">
                            <meta name="viewport" content="width=device-width, initial-scale=1.0">
                            <title>Transfer Unsuccessful</title>
                        </head>
                        <body style="margin:0; padding:30px 15px; background-color:#f4f5f7; font-family:Arial, Helvetica, sans-serif; color:#252a34;">

                            <div style="max-width:600px; margin:0 auto; background-color:#ffffff; border-radius:12px; overflow:hidden;">

                                <div style="padding:30px 35px; border-bottom:1px solid #eeeeee;">
                                    <h2 style="margin:0; color:#252a34; font-size:23px;">
                                        CorePay
                                    </h2>
                                </div>

                                <div style="padding:35px;">

                                    <h2 style="margin:0 0 20px; color:#dc3545; font-size:24px;">
                                        Transfer Unsuccessful
                                    </h2>

                                    <p>Hello {failedPayload.ReceiverName},</p>

                                    <p style="line-height:1.7; color:#555555;">
                                        Unfortunately, your money transfer could not be completed.
                                        We apologize for the inconvenience.
                                    </p>

                                    <h3 style="margin-top:30px; font-size:17px;">
                                        Transaction Details
                                    </h3>

                                    <table style="width:100%; border-collapse:collapse; margin-top:15px;">
                                        <tr>
                                            <td style="padding:12px; border-bottom:1px solid #eeeeee; color:#777777;">Amount</td>
                                            <td style="padding:12px; border-bottom:1px solid #eeeeee; text-align:right; font-weight:bold;">
                                                {failedPayload.Amount} {failedPayload.Currency}
                                            </td>
                                        </tr>
                                        <tr>
                                            <td style="padding:12px; border-bottom:1px solid #eeeeee; color:#777777;">Status</td>
                                            <td style="padding:12px; border-bottom:1px solid #eeeeee; text-align:right; color:#dc3545; font-weight:bold;">
                                                Failed
                                            </td>
                                        </tr>
                                        <tr>
                                            <td style="padding:12px; border-bottom:1px solid #eeeeee; color:#777777;">Date</td>
                                            <td style="padding:12px; border-bottom:1px solid #eeeeee; text-align:right;">
                                                {outbox.CreatedAt}
                                            </td>
                                        </tr>
                                    </table>

                                    <div style="margin-top:25px; padding:18px; background-color:#fff5f5; border-left:4px solid #dc3545; border-radius:4px;">
                                        <strong style="color:#b02a37;">Failure Reason</strong>
                                        <p style="margin:10px 0 0; color:#555555; line-height:1.6;">
                                            {failedPayload.FailureReason}
                                        </p>
                                    </div>

                                    <p style="margin-top:25px; line-height:1.7; color:#555555;">
                                        Please review your transaction details and try again later if appropriate.
                                        If your account balance was affected, please contact our support team.
                                    </p>

                                    <p style="margin-top:30px;">
                                        Best regards,<br>
                                        <strong>CorePay Team</strong>
                                    </p>

                                </div>

                                <div style="padding:20px 35px; background-color:#f8f9fa; text-align:center;">
                                    <p style="margin:0; font-size:12px; color:#999999;">
                                        This is an automated notification. Please do not reply to this email.
                                    </p>
                                </div>
                            </div>
                        </body>
                        </html>
                        
                        """
                    };

                    switch (outbox.Type)
                    {
                        case OutboxMessageType.TransactionCompletedEmail:
                            await _emailService
                                        .SendEmailAsync(successPayload.RecipientEmail,
                                                         subject, body);
                            break;
                        case OutboxMessageType.TransactionFailedEmail:
                            await _emailService
                                        .SendEmailAsync(failedPayload.RecipientEmail,
                                                         subject, body);
                            break;
                    }

                    outbox.ChangeStatus(OutboxStatus.Completed);
                    outbox.SetProcessedAt(DateTimeOffset.UtcNow);

                    _outboxRepository.Update(outbox);
                    await _outboxRepository.SaveChangesAsync();

                    await _emailService.SendEmailAsync((successPayload == default)
                                                            ?failedPayload.RecipientEmail
                                                            :successPayload.RecipientEmail,
                                                        subject,body);

                    _logger.LogInformation("Outbox message processed successfully. " +
                                           "MessageId: {MessageId}, Type: {MessageType}",
                                           outbox.Id,
                                           outbox.Type);

                }
                catch(OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }

                catch(Exception ex) when (_classifier.IsTransient(ex))
                {
                    outbox.IncreaseRetryCount();

                    if (outbox.RetryCount <= 5)
                    {
                        _logger.LogWarning("Outbox message processing failed. " +
                                            "MessageId: {MessageId}, Type: {MessageType}, " +
                                            "Attempt: {RetryCount}/{MaxAttempts}, " +
                                            "NextAttemptAt: {NextAttemptAt}",
                                            outbox.Id,
                                            outbox.Type,
                                            outbox.RetryCount,
                                            MAX_ATTEMPT,
                                            outbox.NextAttemptAt);

                        outbox.SetNextAttempt(DateTimeOffset.UtcNow
                                .AddSeconds(30 * (Math.Pow(2, outbox.RetryCount) - 1)));

                        outbox.SetLastError(ex.Message);
                        _outboxRepository.Update(outbox);
                    }
                    else
                    {
                        _logger.LogError("Outbox message reached maximum retry attempts. " +
                                         "MessageId: {MessageId}, Type: {MessageType}, " +
                                         "Attempts: {RetryCount}, Status: {Status}",
                                         outbox.Id,
                                         outbox.Type,
                                         outbox.RetryCount,
                                         outbox.Status);

                        outbox.ChangeStatus(OutboxStatus.Failed);

                        _logger.LogError(ex.Message);
                    }

                    await _outboxRepository.SaveChangesAsync();

                }

                catch (Exception ex)
                {
                    outbox.ChangeStatus(OutboxStatus.Failed);
                    outbox.SetLastError(ex.Message);
                   
                    _logger.LogError(ex,
                                    "Outbox message permanently failed. MessageId: {MessageId}",
                                    outbox.Id);

                    await _outboxRepository.SaveChangesAsync();
                }
            }
        }
    }
}
