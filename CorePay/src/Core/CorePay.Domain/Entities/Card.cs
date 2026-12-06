using CorePay.Domain.Entities.Common;
using CorePay.Domain.Utilities.Enums;
using System.Collections.ObjectModel;

namespace CorePay.Domain.Entities
{
    public class Card : BaseEntity
    {
        public string CardNumber { get; protected set; }
        public DateOnly ExpireDate { get; protected set; }
        public string CVN { get; protected set; }
        public string PinHash { get; protected set; }
        public CardStatus Status { get; protected set; } = CardStatus.Active;

        //Relations
        public Account Account { get; protected set; }
        public Guid AccountId { get; protected set; }


        public ICollection<Transaction> Transactions { get; protected set; } = new Collection<Transaction>();


        public Card(string cardNumber, DateOnly expireDate, string CVN, Guid accountId, string pinHash)
        {
            CardNumber = cardNumber;
            ExpireDate = expireDate;
            this.CVN = CVN;
            AccountId = accountId;
            PinHash = pinHash;
        }

        public bool IsExpired(DateOnly today) =>
            ExpireDate < today;
        public void Lock(DateOnly today)
        {
            if(!IsExpired(today) 
                && 
               Status != CardStatus.Expired)
                Status = CardStatus.Locked;
            else
                throw new InvalidOperationException("Card has Expired");
        }
            
        public void Activate(DateOnly today)
        {
            if (Status != CardStatus.Expired
                &&
                !IsExpired(today))
                Status = CardStatus.Active;
            else
                throw new InvalidOperationException("Card has Expired");
        }

        public void Expire(DateOnly today)
        {
            if (Status == CardStatus.Expired)
                return;

            else if (IsExpired(today))            
                Status = CardStatus.Expired;
            
            else 
                throw new InvalidOperationException
                        ("Card has not expired yet.");
              
        }
        
    }
}
