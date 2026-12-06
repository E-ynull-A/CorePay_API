
using CorePay.Application.Interfaces.Processors;

namespace CorePay.API.BackgroundServices
{
    public class CardExpirationWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<CardExpirationWorker> _logger;

        public CardExpirationWorker(IServiceScopeFactory scopeFactory,
                                    ILogger<CardExpirationWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {

            using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromHours(24));

            do
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();

                    ICardExpirationProcessor processor = scope.ServiceProvider
                                                                .GetRequiredService<ICardExpirationProcessor>();

                    await processor.ProcessAsync(stoppingToken);

                    _logger.LogInformation("Card expiration processing completed successfully.");
                }
                catch (OperationCanceledException)  when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch(Exception ex)
                {
                    _logger.LogError(ex, "Card expiration processing failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));

            
          
        }
    }
}
