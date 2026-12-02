using Cripto.Api.Domain;

namespace Cripto.Api.Tests.Domain;

public class IntervalCatalogTests
{
    [Fact]
    public void All_lists_ten_intervals_in_order_with_labels()
    {
        Assert.Equal(
            new[] { "30s", "1m", "2m", "3m", "5m", "10m", "15m", "30m", "45m", "1h" },
            IntervalCatalog.All.Select(i => i.Label));
        Assert.Equal(Enum.GetValues<CandleInterval>(), IntervalCatalog.All.Select(i => i.Id));
    }
}
