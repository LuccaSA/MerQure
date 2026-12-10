using System.Threading.Tasks;
using MerQure.RbMQ.Config;
using Microsoft.Extensions.Options;
using Xunit;

namespace MerQure.RbMQ.Tests;

public class SharedConnectionTests
{
    private const string UnreachableBroker = "amqp://127.0.0.1:1/";

    [Fact]
    public async Task CurrentConnectionRetriesAfterAFailedAttempt()
    {
        var sharedConnection = new SharedConnection(Options.Create(new MerQureConfiguration
        {
            Connection = new MerQureConnection { ConnectionString = UnreachableBroker }
        }));

        var firstAttempt = sharedConnection.CurrentConnection;
        await Assert.ThrowsAnyAsync<System.Exception>(() => firstAttempt);

        var actual = sharedConnection.CurrentConnection;

        Assert.NotSame(firstAttempt, actual);
        await Assert.ThrowsAnyAsync<System.Exception>(() => actual);
    }
}
