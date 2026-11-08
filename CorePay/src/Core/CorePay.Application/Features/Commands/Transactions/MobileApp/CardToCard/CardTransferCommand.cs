using CorePay.Application.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CorePay.Application.Features.Commands.Transactions.MobileApp.CardToCard
{
    public record CardTransferCommand(Guid SenderCardId,
                                      string ReceiverCardNumber,
                                      decimal Amount,
                                      string? SessionId = null) : IRequest<Result>

    {
        [JsonIgnore]
        public string IdempotencyKey { get; init; } = string.Empty;
    }

}
