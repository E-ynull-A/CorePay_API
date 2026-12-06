using CorePay.Application.Interfaces.Processors;
using CorePay.Application.Interfaces.Repositories;
using CorePay.Domain.Entities;
using CorePay.Domain.Utilities.Enums;
using Microsoft.EntityFrameworkCore;

namespace CorePay.Application.Features.Processors.Cards
{
    public class CardExpirationProcessor : ICardExpirationProcessor
    {
        private readonly ICardRepository _cardRepository;

        public CardExpirationProcessor(ICardRepository cardRepository)
        {
            _cardRepository = cardRepository;
        }
        public async Task ProcessAsync(CancellationToken cancellationToken)
        {
            DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

            ICollection<Card> cards = await _cardRepository
                                                    .GetAll(c=>c.ExpireDate < today && c.Status 
                                                             != CardStatus.Expired).ToListAsync(cancellationToken);

            foreach (Card expdCard in cards)
            {
                expdCard.Expire(today);
            }

            await _cardRepository.SaveChangesAsync(cancellationToken);
        }
    }
}
