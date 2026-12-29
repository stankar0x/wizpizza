using System.Globalization;
using System.Text.RegularExpressions;
using WizPizza.Application;

namespace WizPizza.Api;

// How often the optional timer moves orders on (ADR-0009). Off unless the start flag is given.
public sealed record AutoAdvanceOptions(TimeSpan Interval);

// Reads the --auto-advance value: a whole number and a unit of ms, s or m, such as 500ms, 30s or 2m.
public static class AutoAdvanceInterval
{
    private static readonly Regex Pattern = new(@"^(\d+)(ms|s|m)$", RegexOptions.CultureInvariant);

    public static TimeSpan Parse(string text)
    {
        var match = Pattern.Match(text.Trim().ToLowerInvariant());
        if (!match.Success || !long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            throw new FormatException("Auto-advance must be a duration like 500ms, 30s or 2m.");
        }

        return match.Groups[2].Value switch
        {
            "ms" => TimeSpan.FromMilliseconds(amount),
            "s" => TimeSpan.FromSeconds(amount),
            _ => TimeSpan.FromMinutes(amount),
        };
    }
}

// The timer (ADR-0009). Each tick moves every open order one step, through the same rules as the kitchen endpoint.
public sealed class AutoAdvanceService(ManageOrder manage, IOrderRepository orders, AutoAdvanceOptions options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await AdvanceOpenOrdersOnceAsync(stoppingToken);
        }
    }

    public async Task AdvanceOpenOrdersOnceAsync(CancellationToken cancellationToken)
    {
        foreach (var order in await orders.FindOpenAsync(cancellationToken))
        {
            try
            {
                await manage.AdvanceAsync(order.Id, cancellationToken);
            }
            catch (OrderStateException)
            {
                // No longer advanceable (for example, cancelled since it was read). Nothing to do.
            }
            catch (OrderChangedException)
            {
                // Changed by someone else during this tick. The next tick reads it again.
            }
        }
    }
}
