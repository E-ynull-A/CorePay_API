using CorePay.Domain.Entities.Common;
using CorePay.Domain.Utilities.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CorePay.Domain.Entities
{
    public class Outbox:BaseEntity
    {
        public OutboxMessageType Type { get;protected set; }
        public OutboxStatus Status { get; protected set; } = OutboxStatus.Pending;
        public string Payload { get;protected set; }
        public int RetryCount { get; protected set; } = 0;
        public DateTimeOffset? NextAttemptAt { get;protected set; }
        public string? LastError { get;protected set; }
        public DateTimeOffset? ProcessedAt { get;protected set; }


        public Outbox(OutboxMessageType type, string payload)
        {
            Type = type;
            Payload = payload;
        }


        public void ChangeStatus(OutboxStatus status) =>
            Status = status;
        public void SetLastError(string error)=>
            LastError = error;
        public void SetNextAttempt(DateTimeOffset nextTime)=>
            NextAttemptAt = nextTime;
        public void SetProcessedAt(DateTimeOffset processedAt) =>
            ProcessedAt = processedAt;
        public void IncreaseRetryCount()=>
            RetryCount++;
     
    }
}
