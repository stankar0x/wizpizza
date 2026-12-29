using WizPizza.Application;
using WizPizza.Contracts;
using WizPizza.Domain;

namespace WizPizza.Api;

// Turns the result of an order action into an HTTP response, so every order endpoint refuses in the same way.
public static class OrderResults
{
    public static async Task<IResult> ForOrderAsync(Func<Task<PlacedOrder>> action)
    {
        try
        {
            return Results.Ok(OrderMapping.ToResponse(await action()));
        }
        catch (OrderNotFoundException ex)
        {
            return Results.NotFound(new ErrorResponse([ex.Message]));
        }
        catch (InvalidOrderException ex)
        {
            return Results.BadRequest(new ErrorResponse(ex.Errors));
        }
        catch (OrderStateException ex)
        {
            return Results.Conflict(new ConflictResponse([ex.Message], null));
        }
        catch (OrderChangedException ex)
        {
            return Results.Conflict(new ConflictResponse([ex.Message], null));
        }
        catch (PriceChangedException ex)
        {
            return Results.Conflict(new ConflictResponse(
                ["The price changed. Review the new total and send again."],
                QuoteMapping.ToResponse(ex.Quote)));
        }
    }
}
