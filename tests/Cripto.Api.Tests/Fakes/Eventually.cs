namespace Cripto.Api.Tests.Fakes;

public static class Eventually
{
    public static async Task True(Func<bool> condition, int timeoutMs = 10000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (!condition())
        {
            if (Environment.TickCount64 > deadline)
                Assert.Fail("Condition not met in time.");
            await Task.Delay(10);
        }
    }
}
