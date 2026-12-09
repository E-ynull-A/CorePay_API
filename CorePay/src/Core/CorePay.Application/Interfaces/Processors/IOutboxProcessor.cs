using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CorePay.Application.Interfaces.Processors
{
    public interface IOutboxProcessor
    {
        Task ProcessAsync(CancellationToken cancellationToken = default);
    }
}
