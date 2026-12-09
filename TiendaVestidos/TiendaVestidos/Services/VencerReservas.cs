namespace TiendaVestidos.Services;

// Cada hora cancela las reservas por internet que no pagaron el anticipo a tiempo (AlquilerService.VencerReservasWebAsync).
public sealed class VencerReservas(IServiceScopeFactory scopes, ILogger<VencerReservas> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        using var reloj = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var n = await scope.ServiceProvider.GetRequiredService<AlquilerService>().VencerReservasWebAsync();
                if (n > 0) log.LogInformation("Se cancelaron {N} reservas por internet sin anticipo.", n);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogWarning(e, "No se pudieron revisar las reservas por internet vencidas.");
            }
        } while (await reloj.WaitForNextTickAsync(parar));
    }
}
