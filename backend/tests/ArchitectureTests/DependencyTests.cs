using SmartRetailAI.Modules.Orders.Domain;
using Xunit;

public class DependencyTests
{
    [Fact]
    public void DomainAndApplicationBuildWithoutWebOrPersistenceLibraries()
    {
        var core = typeof(OrderDraft).Assembly;
        var forbidden = new[] { "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql", "Dapper", "SmartRetailAI.Infrastructure", "SmartRetailAI.API" };
        Assert.DoesNotContain(core.GetReferencedAssemblies(), assembly =>
            forbidden.Any(prefix => assembly.Name!.StartsWith(prefix, StringComparison.Ordinal)));
        Assert.DoesNotContain(core.GetTypes(), type =>
            type.Namespace?.EndsWith(".Infrastructure", StringComparison.Ordinal) == true);
    }
}
