using WizPizza.Api;

namespace WizPizza.Api.Tests;

// Slice 7: the --auto-advance start flag takes a duration such as 500ms, 30s or 2m (ADR-0009).
public class AutoAdvanceIntervalTests
{
    [Theory]
    [InlineData("500ms", 500)]
    [InlineData("30s", 30_000)]
    [InlineData("2m", 120_000)]
    public void A_duration_is_read_in_milliseconds(string text, double milliseconds) =>
        Assert.Equal(milliseconds, AutoAdvanceInterval.Parse(text).TotalMilliseconds);

    [Theory]
    [InlineData("soon")]
    [InlineData("30")]
    [InlineData("0s")]
    [InlineData("-5s")]
    [InlineData("1h")]
    public void Anything_else_is_refused(string text)
    {
        var error = Assert.Throws<FormatException>(() => AutoAdvanceInterval.Parse(text));
        Assert.Contains("Auto-advance must be a duration like 500ms, 30s or 2m.", error.Message);
    }
}
