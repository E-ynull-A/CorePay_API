
using CorePay.Application.Interfaces.Processors;
using CorePay.Application.Interfaces.Services;

namespace CorePay.API.BackgroundServices
{
    public class OutboxWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<OutboxWorker> _logger;

       

        public OutboxWorker(IServiceScopeFactory scopeFactory,
                            ILogger<OutboxWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromSeconds(5));

            do
            {
                try
                {
                    await using var factory = _scopeFactory.CreateAsyncScope();

                    IOutboxProcessor outboxProcessor = factory.ServiceProvider
                                                   .GetRequiredService<IOutboxProcessor>();

                    await outboxProcessor.ProcessAsync(stoppingToken);

                    _logger.LogInformation("Outbox Worker process successfully");
                }
                catch (OperationCanceledException)
                        when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex.Message, "Outbox process failed!");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));          

        }
    }
}
