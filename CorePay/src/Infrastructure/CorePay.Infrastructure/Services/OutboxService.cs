using CorePay.Application.DTOs.Outbox;
using CorePay.Application.Interfaces.Repositories;
using CorePay.Application.Interfaces.Services;
using CorePay.Domain.Entities;
using CorePay.Domain.Utilities.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CorePay.Infrastructure.Services
{
    public class OutboxService: IOutboxService
    {
        private readonly IOutboxRepository _outboxRepository;

        public OutboxService(IOutboxRepository outboxRepository)
        {
            _outboxRepository = outboxRepository;
        }

        public async Task EnqueueFailureAsync(
            TransactionFailedEmailPayload payload,
             CancellationToken cancellationToken)
        {
            string payloadJson = JsonSerializer.Serialize(payload);

            Outbox outbox = new(
                OutboxMessageType.TransactionFailedEmail,
                payloadJson);

            _outboxRepository.Add(outbox);
            await _outboxRepository.SaveChangesAsync(cancellationToken);
        }
    }
}
